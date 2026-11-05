using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using Object = UnityEngine.Object;

// Общие детали для сборщиков сцен: материалы, блоки, стены, персонажи, камера, системы уровня.
// Пока нет моделей, всё строится из примитивов в реальных размерах из плана арта,
// так что потом кубы можно заменить моделями один к одному.
public static class SceneBuildKit
{
    const string MaterialFolder = "Assets/Materials/Test";
    const string ModelFolder = "Assets/Art/Models";

    public static bool ConfirmOverwrite(string scenePath)
    {
        if (File.Exists(scenePath) &&
            !EditorUtility.DisplayDialog("Сборка сцены", $"Сцена {Path.GetFileNameWithoutExtension(scenePath)} уже есть. Пересобрать её заново?", "Пересобрать", "Отмена"))
            return false;
        return EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo();
    }

    public static UnityEngine.SceneManagement.Scene NewScene() =>
        EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

    // Светящиеся материалы: с постобработкой (bloom) они дают ореол — угли, лампы, предметы.
    static readonly System.Collections.Generic.Dictionary<string, float> Emissive = new()
    {
        { "Fire", 4f }, { "Lamp", 3f }, { "Item", 0.8f }, { "Antidote", 1.5f },
    };

    // Текстуры ambientCG (CC0) под материалы: id набора, оттенок поверх текстуры и сколько
    // метров на один повтор. Цвет материала из палитры остаётся оттенком: белая штукатурка
    // становится голубой у «WallBlue», доски — темнее у «DarkWood».
    static readonly System.Collections.Generic.Dictionary<string, (string tex, float tile)> Surfaces = new()
    {
        { "Ground", ("Ground109", 4f) },
        { "Wall", ("Plaster001", 2.5f) },
        { "WallBlue", ("Plaster001", 2.5f) },
        { "Frame", ("Plaster001", 1.5f) },
        { "Brick", ("Bricks097", 1.5f) },
        { "Roof", ("CorrugatedSteel007A", 2f) },
        { "Slate", ("RoofingTiles013A", 2f) },
        { "Box", ("Planks037A", 1.5f) },
        { "DarkWood", ("Planks037A", 1.5f) },
        { "Metal", ("Metal055B", 1.5f) },
        { "Rust", ("Metal053C", 1.5f) },
        { "Concrete", ("Concrete034", 2.5f) },
        { "BunkerWall", ("Concrete034", 2.5f) },
        { "Road", ("Road007", 6f) },
        { "CarGreen", ("PaintedMetal004", 2f) },
        { "CarBlue", ("PaintedMetal004", 2f) },
        { "TractorRed", ("PaintedMetal004", 2f) },
        { "Felt", ("Fabric034", 1.5f) },
        { "FeltDark", ("Fabric034", 1.5f) },
        { "AwningRed", ("Fabric034", 1.5f) },
        { "Grass", ("Ground109", 4f) },
        { "FloorWood", ("WoodFloor043", 2f) },
        { "FloorWoodLight", ("WoodFloor040", 2f) },
        { "FloorTiles", ("Tiles036", 1.2f) },
        { "WallTiles", ("Tiles074", 0.9f) },
        { "Linoleum", ("Tiles036", 1.8f) },
        { "Wallpaper", ("Wallpaper001A", 1.5f) },
        { "WallpaperBlue", ("Wallpaper001A", 1.5f) },
        { "WallpaperGreen", ("Wallpaper001A", 1.5f) },
        { "WallpaperRose", ("Wallpaper001A", 1.5f) },
        { "WallpaperYellow", ("Wallpaper001A", 1.5f) },
        { "WallpaperOld", ("Wallpaper002B", 2f) },
        { "Whitewash", ("Wallpaper002B", 2.5f) },
        { "Dirt", ("Ground062S", 3f) },
        { "Sand", ("Ground054", 4f) },
        { "Salt", ("Ground033", 5f) },
        { "Gravel", ("Gravel023", 2f) },
        { "RustShip", ("Rust009", 3f) },
        { "OldPlanks", ("Planks023A", 1.5f) },
        { "Curtain", ("Fabric034", 0.8f) },
        { "Mattress", ("Fabric034", 0.6f) },
        { "Blanket", ("Fabric034", 0.8f) },
        { "Enamel", ("PaintedMetal004", 1.5f) },
        { "Locker", ("PaintedMetal004", 1.5f) },
        { "PaintedWood", ("Planks037A", 1.2f) },
        { "Sandbag", ("Fabric034", 0.6f) },
        { "Rail", ("Metal053C", 1f) },
        { "Sleeper", ("Planks023A", 1f) },
    };

    // Насколько оттенок палитры перекрывает цвет текстуры: обои и ткань красятся почти
    // полностью, штукатурка и земля лишь слегка.
    static float TintStrength(string name) => name switch
    {
        "Wall" or "Frame" or "Ground" or "Whitewash" => 0.35f,
        "Grass" => 0.85f,
        _ when name.StartsWith("Wallpaper") && name != "WallpaperOld" => 0.8f,
        "Sandbag" or "Sleeper" => 0.7f,
        "Curtain" or "Mattress" or "Blanket" or "Enamel" or "Locker" or "PaintedWood" => 0.85f,
        "FloorTiles" or "WallTiles" or "Linoleum" or "Dirt" or "Sand" or "Salt" or "Gravel" or "RustShip" => 0.25f,
        _ => 0.6f,
    };

    public static float TileOf(Material m) =>
        m != null && Surfaces.TryGetValue(m.name, out var s) && m.GetTexture("_BaseMap") != null ? s.tile : 0f;

    // Текстурированной детали — развёртку по реальному размеру (WorldUV).
    public static void TextureScale(GameObject go, Material m)
    {
        float tile = TileOf(m);
        if (tile <= 0f || go.GetComponent<MeshFilter>() == null || go.GetComponent<WorldUV>() != null)
            return;
        go.AddComponent<WorldUV>().SetTile(tile);
    }

    static void ApplyTexture(Material material, string name)
    {
        if (!Surfaces.TryGetValue(name, out var s))
            return;
        string folder = $"Assets/Art/Surfaces/{s.tex}";
        var color = AssetDatabase.LoadAssetAtPath<Texture2D>($"{folder}/{s.tex}_1K-JPG_Color.jpg");
        var normal = AssetDatabase.LoadAssetAtPath<Texture2D>($"{folder}/{s.tex}_1K-JPG_NormalGL.jpg");
        if (color == null)
            return;
        material.SetTexture("_BaseMap", color);
        if (normal != null)
        {
            material.SetTexture("_BumpMap", normal);
            material.EnableKeyword("_NORMALMAP");
        }
        // Текстура уже несёт цвет: оттенок палитры слабее, иначе всё станет грязным.
        var tint = material.color;
        material.color = Color.Lerp(Color.white, tint, TintStrength(name));
        EditorUtility.SetDirty(material);
    }

    public static Material GetMaterial(string name, Color color)
    {
        string path = $"{MaterialFolder}/{name}.mat";
        var existing = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (existing != null)
        {
            existing.color = color;
            ApplySurface(existing, name, color);
            ApplyTexture(existing, name);
            return existing;
        }

        if (!AssetDatabase.IsValidFolder("Assets/Materials"))
            AssetDatabase.CreateFolder("Assets", "Materials");
        if (!AssetDatabase.IsValidFolder(MaterialFolder))
            AssetDatabase.CreateFolder("Assets/Materials", "Test");

        var material = new Material(Shader.Find("Universal Render Pipeline/Lit")) { color = color };
        ApplySurface(material, name, color);
        ApplyTexture(material, name);
        AssetDatabase.CreateAsset(material, path);
        return material;
    }

    static void ApplySurface(Material material, string name, Color color)
    {
        // Немного блеска на металле и стекле, остальное матовое, как дерево и штукатурка.
        material.SetFloat("_Smoothness", name is "Metal" or "Glass" or "Tire" or "Chrome" ? 0.6f : name is "Rust" or "Enamel" or "WallTiles" or "FloorTiles" ? 0.35f : 0.15f);
        material.SetFloat("_Metallic", name is "Metal" or "Chrome" ? 0.7f : 0f);
        if (name == "Glass")
        {
            // Полупрозрачное стекло с бликом: сквозь окна видно комнату.
            material.SetFloat("_Surface", 1f);
            material.SetFloat("_Blend", 0f);
            material.SetFloat("_SrcBlend", (float)UnityEngine.Rendering.BlendMode.SrcAlpha);
            material.SetFloat("_DstBlend", (float)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
            material.SetFloat("_ZWrite", 0f);
            material.SetFloat("_Smoothness", 0.92f);
            material.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            material.renderQueue = (int)UnityEngine.Rendering.RenderQueue.Transparent;
            material.color = new Color(color.r, color.g, color.b, 0.35f);
        }
        if (name == "Water")
        {
            material.SetFloat("_Smoothness", 0.95f);
            material.SetFloat("_Metallic", 0.1f);
        }
        EditorUtility.SetDirty(material);
        if (!Emissive.TryGetValue(name, out float power))
            return;
        material.EnableKeyword("_EMISSION");
        material.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeEmissive;
        material.SetColor("_EmissionColor", color * power);
        EditorUtility.SetDirty(material);
    }

    // ---------------------------------------------------------------- геометрия

    public static GameObject Block(string name, Vector3 position, Vector3 size, Material material, Transform parent = null)
    {
        var cube = GameObject.CreatePrimitive(PrimitiveType.Cube);
        cube.name = name;
        if (parent != null)
            cube.transform.SetParent(parent, false);
        cube.transform.position = position;
        cube.transform.localScale = size;
        cube.GetComponent<Renderer>().sharedMaterial = material;
        TextureScale(cube, material);
        return cube;
    }

    // Стена по прямой от точки до точки на земле: (x1,z1) → (x2,z2). Только вдоль осей X или Z.
    public static GameObject Wall(Transform parent, float x1, float z1, float x2, float z2, float height, Material material, float thickness = 0.3f)
    {
        var center = new Vector3((x1 + x2) / 2f, height / 2f, (z1 + z2) / 2f);
        bool alongX = Mathf.Abs(x2 - x1) > Mathf.Abs(z2 - z1);
        // Удлиняем на толщину, чтобы углы смыкались без щелей.
        float length = Mathf.Abs(alongX ? x2 - x1 : z2 - z1) + thickness;
        var size = alongX ? new Vector3(length, height, thickness) : new Vector3(thickness, height, length);
        return Block("Стена", center, size, material, parent);
    }

    public static GameObject Ground(float size, Material material)
    {
        var floor = GameObject.CreatePrimitive(PrimitiveType.Plane);
        floor.name = "Земля";
        // Plane 10×10 м.
        floor.transform.localScale = new Vector3(size / 10f, 1f, size / 10f);
        floor.GetComponent<Renderer>().sharedMaterial = material;
        TextureScale(floor, material);
        return floor;
    }

    public static Light Sun(float intensity, Color ambient)
    {
        var sun = new GameObject("Солнце").AddComponent<Light>();
        sun.type = LightType.Directional;
        sun.intensity = intensity;
        sun.shadows = LightShadows.Soft;
        sun.transform.rotation = Quaternion.Euler(50f, -30f, 0f);
        RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Flat;
        RenderSettings.ambientLight = ambient;
        return sun;
    }

    public static Light PointLight(string name, Vector3 position, Color color, float intensity, float range)
    {
        var light = new GameObject(name).AddComponent<Light>();
        light.type = LightType.Point;
        light.color = color;
        light.intensity = intensity;
        light.range = range;
        light.transform.position = position;
        return light;
    }

    // Пятно «Пыльного фронта»: плоская жёлтая площадка, которая отнимает здоровье.
    public static GameObject DustZone(Vector3 center, float size, Material material)
    {
        var zone = Block("Пыль (урон)", center + Vector3.up * 0.05f, new Vector3(size, 0.1f, size), material);
        var collider = zone.GetComponent<BoxCollider>();
        collider.isTrigger = true;
        // Высокий триггер, чтобы персонаж гарантированно в нём оказался: 20 × 0,1 = 2 м.
        collider.size = new Vector3(1f, 20f, 1f);
        zone.AddComponent<DamageZone>();
        return zone;
    }

    // ---------------------------------------------------------------- персонажи

    public static GameObject Player(Vector3 position, Material material, bool fullKit)
    {
        var root = new GameObject("Игрок");
        root.tag = "Player";
        root.transform.position = position + Vector3.up * 0.1f;

        // Рост 1,75 м, как у будущей модели.
        var controller = root.AddComponent<CharacterController>();
        controller.height = 1.75f;
        controller.radius = 0.3f;
        controller.center = new Vector3(0f, 0.875f, 0f);

        root.AddComponent<Health>();
        root.AddComponent<PlayerNeeds>();
        root.AddComponent<PlayerMovement>();
        root.AddComponent<PlayerCombat>();
        var animator = root.AddComponent<CharacterAnimator>();
        SetObject(animator, "fallbackBody", Body(root.transform, "SK_Player", material, 1.75f));
        root.AddComponent<WeaponHolder>();
        root.AddComponent<Footsteps>();
        root.AddComponent<CharacterSounds>();

        if (fullKit)
        {
            root.AddComponent<PlayerInteractor>();
            root.AddComponent<PlayerSupplies>();
            root.AddComponent<PlayerAction>();
            var pose = root.AddComponent<WeaponPose>();
            SetObject(pose, "flashMaterial", TextureKit.Particle("MuzzleFlash", new Color(1f, 0.7f, 0.3f, 1f), true));
            root.AddComponent<Barricader>();

            // Фонарик на груди, чуть вниз, чтобы освещал пол перед игроком.
            var lamp = new GameObject("Фонарик").AddComponent<Light>();
            lamp.type = LightType.Spot;
            lamp.transform.SetParent(root.transform, false);
            lamp.transform.localPosition = new Vector3(0f, 1.4f, 0.3f);
            lamp.transform.localRotation = Quaternion.Euler(20f, 0f, 0f);
            lamp.range = 16f;
            lamp.spotAngle = 65f;
            lamp.innerSpotAngle = 35f;
            lamp.intensity = 6f;
            lamp.color = new Color(1f, 0.95f, 0.8f);
            lamp.shadows = LightShadows.Hard;
            var flashlight = root.AddComponent<Flashlight>();
            SetObject(flashlight, "lamp", lamp);
        }
        return root;
    }

    public static GameObject Grey(Vector3 position, Material material, int number, string model = "SK_Grey")
    {
        var root = new GameObject($"Серый {number}");
        root.transform.position = position;
        // Повороты не случайные, чтобы пересборка давала одну и ту же сцену.
        root.transform.rotation = Quaternion.Euler(0f, number * 137f % 360f, 0f);

        // Коллайдер нужен, чтобы по «Серому» попадал удар и игрок в него упирался.
        var collider = root.AddComponent<CapsuleCollider>();
        collider.height = 1.8f;
        collider.radius = 0.35f;
        collider.center = new Vector3(0f, 0.9f, 0f);

        // Виды из старой игры: «Бродяга» обычный, «Кашляющий» слабее и выдаёт себя кашлем,
        // «Громила» крупнее, вдвое живучее, бьёт и ломает двери сильнее, но медленнее.
        bool brute = number % 5 == 0, cougher = !brute && number % 2 == 1;
        if (brute)
        {
            root.name = $"Громила {number}";
            root.transform.localScale = Vector3.one * 1.18f;
        }
        else if (cougher)
            root.name = $"Кашляющий {number}";
        var health = root.AddComponent<Health>();
        SetFloat(health, "maxHealth", brute ? 130f : cougher ? 45f : 60f);
        var ai = root.AddComponent<EnemyAI>();
        if (brute)
        {
            SetFloat(ai, "attackDamage", 24f);
            SetFloat(ai, "chaseSpeed", 2.9f);
            SetString(ai, "corpseName", "тело «Громилы»");
        }
        if (cougher)
        {
            SetBool(ai, "coughs", true);
            SetFloat(ai, "chaseSpeed", 3.1f);
            SetFloat(ai, "attackDamage", 11f);
            SetString(ai, "corpseName", "тело «Кашляющего»");
        }
        var animator = root.AddComponent<CharacterAnimator>();
        SetObject(animator, "fallbackBody", Body(root.transform, model, material, 1.8f));
        var steps = root.AddComponent<Footsteps>();
        Set(steps, "stepLength", p => p.floatValue = 0.6f);
        Set(steps, "volume", p => p.floatValue = 0.18f);
        root.AddComponent<CharacterSounds>();
        return root;
    }

    // Бандит «Волков степи»: человек с ПМ. Видит дальше «Серых», стреляет издалека,
    // тело можно обыскать (таблица bandit: патроны, «Астра», доллары, иногда ПМ).
    public static GameObject Bandit(Vector3 position, Material material, int number)
    {
        // Несколько обликов бандитов, если их модели есть: SK_Bandit, SK_Bandit2, SK_Bandit3.
        string model = "SK_Bandit";
        int look = number % 3;
        if (look > 0 && HasModel("SK_Bandit" + (look + 1)))
            model = "SK_Bandit" + (look + 1);
        var root = Grey(position, material, number, model);
        root.name = $"Бандит {number}";
        SetFloat(root.GetComponent<Health>(), "maxHealth", 70f);
        var ai = root.GetComponent<EnemyAI>();
        SetBool(ai, "human", true);
        SetBool(ai, "ranged", true);
        SetFloat(ai, "sightRange", 13f);
        SetFloat(ai, "sightAngle", 140f);
        SetFloat(ai, "wanderSpeed", 1.4f);
        SetFloat(ai, "chaseSpeed", 3f);
        SetFloat(ai, "attackDamage", 10f);
        SetFloat(ai, "screamTime", 0f);
        SetFloat(ai, "wanderRadius", 4f);
        SetString(ai, "corpseLoot", "bandit");
        SetString(ai, "corpseName", "тело бандита");
        // Каждый третий с карабином: стреляет дальше и больнее, но реже.
        bool rifle = number % 3 == 0;
        if (rifle)
        {
            SetFloat(ai, "shootRange", 16f);
            SetFloat(ai, "shotDamage", 18f);
            SetFloat(ai, "shootCooldown", 2.4f);
            SetFloat(ai, "accuracy", 0.7f);
        }
        var pose = root.AddComponent<WeaponPose>();
        SetObject(pose, "flashMaterial", TextureKit.Particle("MuzzleFlash", new Color(1f, 0.7f, 0.3f, 1f), true));
        var weapon = root.AddComponent<EnemyWeapon>();
        SetString(weapon, "itemId", rifle ? "rifle" : "pm");
        return root;
    }

    // Видимая часть персонажа. Если модель уже лежит в Assets/Art/Models, ставим её
    // с Animator Controller, иначе капсулу с «носом», чтобы было видно, куда смотрит.
    public static bool HasModel(string modelName) => AssetDatabase.LoadAssetAtPath<GameObject>($"{ModelFolder}/{modelName}.fbx") != null;

    public static Transform Body(Transform root, string modelName, Material material, float height)
    {
        string modelPath = $"{ModelFolder}/{modelName}.fbx";
        var model = AssetDatabase.LoadAssetAtPath<GameObject>(modelPath);
        // Контроллер пересобираем при каждой сборке сцены: могли добавиться новые клипы.
        // У объектов Unity оператор ?? не видит «уничтоженный» null, поэтому проверки явные.
        var controller = model != null ? ControllerFor(modelPath) : null;
        if (controller != null)
        {
            var instance = (GameObject)PrefabUtility.InstantiatePrefab(model, root);
            var animator = instance.GetComponent<Animator>();
            if (animator == null)
                animator = instance.AddComponent<Animator>();
            animator.runtimeAnimatorController = controller;
            return instance.transform;
        }
        // Модель есть, а анимаций ещё нет: капсула лучше, чем персонаж, скользящий в T-позе.

        var body = new GameObject("Тело (временное)").transform;
        body.SetParent(root, false);

        var capsule = GameObject.CreatePrimitive(PrimitiveType.Capsule);
        Object.DestroyImmediate(capsule.GetComponent<Collider>());
        capsule.transform.SetParent(body, false);
        capsule.transform.localPosition = new Vector3(0f, height / 2f, 0f);
        capsule.transform.localScale = new Vector3(0.6f, height / 2f, 0.6f);
        capsule.GetComponent<Renderer>().sharedMaterial = material;

        var nose = GameObject.CreatePrimitive(PrimitiveType.Cube);
        nose.name = "Направление";
        Object.DestroyImmediate(nose.GetComponent<Collider>());
        nose.transform.SetParent(body, false);
        nose.transform.localPosition = new Vector3(0f, height - 0.3f, 0.3f);
        nose.transform.localScale = new Vector3(0.15f, 0.15f, 0.25f);
        nose.GetComponent<Renderer>().sharedMaterial = material;

        return body;
    }

    // На сцене шесть «Серых», а пересобрать контроллер достаточно один раз за команду меню.
    static readonly Dictionary<string, RuntimeAnimatorController> controllers = new();

    static RuntimeAnimatorController ControllerFor(string modelPath)
    {
        if (controllers.TryGetValue(modelPath, out var cached))
            return cached;
        if (controllers.Count == 0)
            EditorApplication.delayCall += controllers.Clear;
        var controller = AnimatorControllerBuilder.Build(modelPath);
        controllers[modelPath] = controller;
        return controller;
    }

    // ---------------------------------------------------------------- системы

    public static IsoCamera Camera(GameObject target, Color background)
    {
        var cameraObject = new GameObject("Main Camera");
        cameraObject.tag = "MainCamera";
        var camera = cameraObject.AddComponent<Camera>();
        camera.fieldOfView = 35f;
        camera.clearFlags = CameraClearFlags.SolidColor;
        camera.backgroundColor = background;
        GraphicsSetup.SetupCamera(camera);
        cameraObject.AddComponent<AudioListener>();
        var iso = cameraObject.AddComponent<IsoCamera>();
        if (target != null)
        {
            SetObject(iso, "target", target.transform);
            iso.Snap();
        }
        return iso;
    }

    public static void Navigation(Vector3 center, Vector3 size)
    {
        var nav = new GameObject("Навигация").AddComponent<PathGrid>();
        nav.transform.position = center;
        Set(nav, "size", p => p.vector3Value = size);
    }

    public static GameManager GameSystems(ItemId objectiveItem, string before, string after)
    {
        var go = new GameObject("Игра");
        var manager = go.AddComponent<GameManager>();
        Set(manager, "objectiveItem", p => p.enumValueIndex = (int)objectiveItem);
        Set(manager, "objectiveBefore", p => p.stringValue = before);
        Set(manager, "objectiveAfter", p => p.stringValue = after);
        go.AddComponent<GameHUD>();
        go.AddComponent<GameMenus>();
        go.AddComponent<GameWindows>();
        go.AddComponent<DialogueUI>();
        go.AddComponent<MusicPlayer>();
        return manager;
    }

    // Часы мира. С солнцем — улица (день и ночь), без солнца — помещение (бункер).
    public static void Clock(Light sun)
    {
        var clock = new GameObject("Часы мира").AddComponent<WorldClock>();
        if (sun != null)
            SetObject(clock, "sun", sun);
    }

    // ---------------------------------------------------------------- объекты уровня

    public static Collectible Pickup(ItemId item, Vector3 position, Material material, int amount = 1) =>
        Pickup(Items.Key(item), position, material, amount);

    public static Collectible Pickup(string item, Vector3 position, Material material, int amount = 1)
    {
        var root = new GameObject($"Предмет: {Items.Name(item)}");
        root.transform.position = position;
        var trigger = root.AddComponent<SphereCollider>();
        trigger.isTrigger = true;
        trigger.radius = 0.6f;
        trigger.center = new Vector3(0f, 0.5f, 0f);

        // Модель предмета (Poly Haven) или фигурка ItemShapes, чуть крупнее настоящей,
        // чтобы её было видно с высоты камеры.
        var visual = PropModels.ForItem(item, root.transform);
        if (visual == null)
        {
            visual = ItemShapes.Build(item, root.transform);
            visual.transform.localScale = Vector3.one * 1.6f;
        }
        else
            visual.transform.localScale = Vector3.one * 1.3f;
        visual.transform.localPosition = new Vector3(0f, 0.35f, 0f);

        // Мягкий свет под предметом: так его видно и с высоты камеры, и в темноте.
        var glow = PointLight("Подсветка", position + Vector3.up * 0.4f, new Color(1f, 0.85f, 0.5f), 1.5f, 2f);
        glow.transform.SetParent(root.transform, true);

        var collectible = root.AddComponent<Collectible>();
        Set(collectible, "itemId", p => p.stringValue = item);
        Set(collectible, "amount", p => p.intValue = amount);
        SetObject(collectible, "visual", visual.transform);
        return collectible;
    }

    // Дверь: корень на петле в точке hinge, полотно уходит от петли в сторону direction.
    public static Door Door(Transform parent, Vector3 hinge, Vector3 direction, float width, float height, float openAngle, Material material)
    {
        var root = new GameObject("Дверь");
        root.transform.SetParent(parent, false);
        root.transform.position = hinge;

        direction.Normalize();
        var panel = Block("Полотно", hinge + direction * (width / 2f) + Vector3.up * (height / 2f), Vector3.one, material, root.transform);
        panel.transform.localScale = Mathf.Abs(direction.x) > 0.5f ? new Vector3(width, height, 0.08f) : new Vector3(0.08f, height, width);

        var door = root.AddComponent<Door>();
        Set(door, "openAngle", p => p.floatValue = openAngle);
        return door;
    }

    public static SearchContainer Crate(string name, Vector3 position, Material material, params (ItemId item, int amount)[] loot)
    {
        var list = new (string, int)[loot.Length];
        for (int i = 0; i < loot.Length; i++)
            list[i] = (Items.Key(loot[i].item), loot[i].amount);
        return Crate(name, position, material, "", list);
    }

    // Какой моделью изображать хранилище с этой таблицей добычи, и её наибольший размер, м.
    static (string model, float size) CrateModel(string lootTable) => lootTable switch
    {
        "medical" => ("medical_box", 0.5f),
        "books" => ("wooden_bookshelf_worn", 2f),
        "kitchen" => ("painted_wooden_cabinet", 1.2f),
        "locker" or "trunk" => ("metal_toolbox", 0.5f),
        "bandit" or "lab" => ("old_military_crate", 0.9f),
        _ => ("wooden_crate_01", 0.85f),
    };

    // Ящик с таблицей добычи из loot.json (home, kitchen, medical…) и обязательным содержимым.
    public static SearchContainer Crate(string name, Vector3 position, Material material, string lootTable, params (string item, int amount)[] loot)
    {
        var root = new GameObject(name);
        root.transform.position = position;
        var (model, size) = CrateModel(lootTable);
        var holder = PropKit.Model(root.transform, "Корпус", model, Vector3.zero, size);
        if (holder != null)
            CrateLid(root.transform, holder);
        else
            PrimitiveCrate(root.transform, position, material);
        return FillCrate(root, lootTable, loot);
    }

    // Крышку модели (часть с именем «…_lid») вешаем на ось у заднего верхнего ребра,
    // и SearchContainer откидывает её при обыске.
    static void CrateLid(Transform root, GameObject holder)
    {
        Transform lid = null;
        foreach (var t in holder.GetComponentsInChildren<Transform>())
            if (t.name.EndsWith("_lid") || t.name.EndsWith("_lid_a"))
                lid = t;
        if (lid == null)
            return;
        // Части экземпляра модели переставлять нельзя: распаковываем его в обычные объекты.
        var prefabRoot = UnityEditor.PrefabUtility.GetOutermostPrefabInstanceRoot(lid.gameObject);
        if (prefabRoot != null)
            UnityEditor.PrefabUtility.UnpackPrefabInstance(prefabRoot, UnityEditor.PrefabUnpackMode.Completely, UnityEditor.InteractionMode.AutomatedAction);
        var b = PropModels.LocalBounds(root, lid);
        var hinge = new GameObject("Ось крышки").transform;
        hinge.SetParent(root, false);
        hinge.localPosition = new Vector3(b.center.x, b.max.y, b.min.z);
        lid.SetParent(hinge, true);
    }

    static void PrimitiveCrate(Transform rootT, Vector3 position, Material material)
    {
        // Ящик 0,8×0,5×0,5 м, крышка отдельно, ось на заднем ребре.
        var root = rootT.gameObject;
        var box = Block("Корпус", position + new Vector3(0f, 0.22f, 0f), new Vector3(0.8f, 0.44f, 0.5f), material, root.transform);
        box.name = "Корпус";
        // Доски и уголки, чтобы ящик читался как ящик, а не как кирпич.
        foreach (float y in new[] { 0.1f, 0.34f })
            foreach (float z in new[] { -0.26f, 0.26f })
                PropKit.Part(root.transform, "Доска", PrimitiveType.Cube, new Vector3(0f, y, z), new Vector3(0.82f, 0.06f, 0.02f), "DarkWood", collider: false);
        foreach (float x in new[] { -0.39f, 0.39f })
            PropKit.Part(root.transform, "Уголок", PrimitiveType.Cube, new Vector3(x, 0.22f, 0f), new Vector3(0.04f, 0.46f, 0.52f), "Metal", collider: false);

        // Ось сзади (−Z), крышка лежит вперёд: поворот на −110° поднимает её вверх.
        var hinge = new GameObject("Ось крышки").transform;
        hinge.SetParent(root.transform, false);
        hinge.localPosition = new Vector3(0f, 0.44f, -0.25f);
        var lid = Block("Крышка", Vector3.zero, new Vector3(0.82f, 0.06f, 0.52f), material, hinge);
        lid.transform.localPosition = new Vector3(0f, 0.03f, 0.26f);
        Object.DestroyImmediate(lid.GetComponent<Collider>());
    }

    static SearchContainer FillCrate(GameObject root, string lootTable, (string item, int amount)[] loot)
    {
        var container = root.AddComponent<SearchContainer>();
        var hinge = root.transform.Find("Ось крышки");
        if (hinge != null)
            Set(container, "lid", p => p.objectReferenceValue = hinge);
        Set(container, "contents", p =>
        {
            p.arraySize = loot.Length;
            for (int i = 0; i < loot.Length; i++)
            {
                var element = p.GetArrayElementAtIndex(i);
                element.FindPropertyRelative("item").stringValue = loot[i].item;
                element.FindPropertyRelative("amount").intValue = loot[i].amount;
            }
        });
        SetString(container, "lootTable", lootTable);
        return container;
    }

    public static void AddToBuildSettings(params (string path, bool enabled)[] scenes)
    {
        var list = new List<EditorBuildSettingsScene>();
        foreach (var (path, enabled) in scenes)
            if (File.Exists(path))
                list.Add(new EditorBuildSettingsScene(path, enabled));
        EditorBuildSettings.scenes = list.ToArray();
    }

    // ---------------------------------------------------------------- поля скриптов

    // Поля скриптов закрытые ([SerializeField]), поэтому задаём их так же, как инспектор.
    public static void Set(Object component, string field, Action<SerializedProperty> assign)
    {
        var serialized = new SerializedObject(component);
        var property = serialized.FindProperty(field);
        if (property == null)
            throw new ArgumentException($"У {component.GetType().Name} нет поля {field}");
        assign(property);
        serialized.ApplyModifiedPropertiesWithoutUndo();
    }

    public static void SetObject(Object component, string field, Object value) => Set(component, field, p => p.objectReferenceValue = value);

    public static void SetFloat(Object component, string field, float value) => Set(component, field, p => p.floatValue = value);

    public static void SetString(Object component, string field, string value) => Set(component, field, p => p.stringValue = value);

    public static void SetBool(Object component, string field, bool value) => Set(component, field, p => p.boolValue = value);
}
