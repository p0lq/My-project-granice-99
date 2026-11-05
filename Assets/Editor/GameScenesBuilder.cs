using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using static SceneBuildKit;

// Собирает сцены игры: главное меню, посёлок Сарыкудук и бункер «Подземка».
// Сюжет: в посёлке найти ключ от люка, спуститься в бункер, включить питание,
// забрать из лаборатории антидот «ПФ-2» и выбраться наверх.
public static class GameScenesBuilder
{
    const string MenuPath = "Assets/Scenes/MainMenu.unity";
    const string VillagePath = "Assets/Scenes/Village.unity";
    const string BunkerPath = "Assets/Scenes/Bunker.unity";
    const string TestPath = "Assets/Scenes/Test.unity";

    [MenuItem("Граница-99/Собрать все сцены игры", priority = 0)]
    static void BuildAll()
    {
        if (!EditorUtility.DisplayDialog("Сборка сцен", "Пересобрать MainMenu, Village и Bunker? Ручные правки в них пропадут.", "Пересобрать", "Отмена"))
            return;
        if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
            return;
        PropImport.Setup();
        IconKit.RenderAll();
        BuildMenu();
        BuildBunker();
        BuildVillage();
        UpdateBuildSettings();
        Debug.Log("Сцены собраны. Открыт посёлок; для полной игры открой MainMenu и нажми Play.");
    }

    [MenuItem("Граница-99/Собрать отдельно/Главное меню", priority = 40)]
    static void MenuOnly()
    {
        if (ConfirmOverwrite(MenuPath)) { BuildMenu(); UpdateBuildSettings(); }
    }

    [MenuItem("Граница-99/Собрать отдельно/Посёлок", priority = 41)]
    static void VillageOnly()
    {
        if (ConfirmOverwrite(VillagePath)) { PropImport.Setup(); BuildVillage(); UpdateBuildSettings(); }
    }

    [MenuItem("Граница-99/Собрать отдельно/Бункер", priority = 42)]
    static void BunkerOnly()
    {
        if (ConfirmOverwrite(BunkerPath)) { PropImport.Setup(); BuildBunker(); UpdateBuildSettings(); }
    }

    // Меню первым: Unity запускает в сборке сцену с индексом 0.
    public static void UpdateBuildSettings()
    {
        AddToBuildSettings((MenuPath, true), (VillagePath, true), (BunkerPath, true), (TestPath, false));
    }

    // ---------------------------------------------------------------- главное меню

    static void BuildMenu()
    {
        var scene = NewScene();
        var ground = GetMaterial("Ground", new Color(0.72f, 0.63f, 0.45f));
        var wall = GetMaterial("Wall", new Color(0.85f, 0.82f, 0.74f));

        // Небольшой вид степного посёлка на фоне меню.
        Sun(1.1f, new Color(0.6f, 0.55f, 0.5f));
        GraphicsSetup.Apply(GraphicsSetup.Look.Menu);
        Ground(80f, ground);
        Block("Дом", new Vector3(-6f, 1.5f, 10f), new Vector3(6f, 3f, 8f), wall);
        Block("Дом", new Vector3(5f, 1.5f, 16f), new Vector3(8f, 3f, 6f), wall);
        Block("Столб", new Vector3(1f, 3f, 6f), new Vector3(0.2f, 6f, 0.2f), wall);

        var camera = new GameObject("Main Camera");
        camera.tag = "MainCamera";
        var cam = camera.AddComponent<Camera>();
        cam.clearFlags = CameraClearFlags.SolidColor;
        cam.backgroundColor = new Color(0.82f, 0.7f, 0.52f);
        cam.fieldOfView = 40f;
        GraphicsSetup.SetupCamera(cam);
        camera.AddComponent<AudioListener>();
        camera.transform.position = new Vector3(0f, 4f, -8f);
        camera.transform.rotation = Quaternion.Euler(12f, 0f, 0f);

        new GameObject("Меню").AddComponent<MainMenuUI>();
        EditorSceneManager.SaveScene(scene, MenuPath);
    }

    // ---------------------------------------------------------------- посёлок

    // Район Сарыкудук целиком строит VillageBuilder.
    static void BuildVillage() => VillageBuilder.Build(VillagePath);

    public static void BuildWell(Vector3 position, Material stone, Material wood)
    {
        // Колодец-сруб из генератора: бревенчатый сруб, стойки, ворот (объект crank), крыша.
        var root = new GameObject("Колодец");
        root.transform.position = position;
        var model = PropKit.Model(root.transform, "Сруб", "well_log", Vector3.zero, 2.75f);
        if (model != null)
        {
            Transform modelCrank = null;
            foreach (var t in model.GetComponentsInChildren<Transform>())
                if (t.name == "crank") modelCrank = t;
            PropKit.Model(root.transform, "Ведро", "wooden_bucket_01", new Vector3(0.95f, 0f, -0.55f), 0.4f, 30f);
            var w = root.AddComponent<Well>();
            if (modelCrank != null)
                SetObject(w, "crank", modelCrank);
            return;
        }

        var ring = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
        ring.name = "Кольцо";
        ring.transform.SetParent(root.transform, false);
        // Цилиндр Unity высотой 2 м, поэтому по Y масштаб 0,4.
        ring.transform.localPosition = new Vector3(0f, 0.4f, 0f);
        ring.transform.localScale = new Vector3(1.2f, 0.4f, 1.2f);
        ring.GetComponent<Renderer>().sharedMaterial = stone;

        Block("Стойка", position + new Vector3(-0.7f, 1f, 0f), new Vector3(0.1f, 2f, 0.1f), wood, root.transform);
        Block("Стойка", position + new Vector3(0.7f, 1f, 0f), new Vector3(0.1f, 2f, 0.1f), wood, root.transform);

        // Ворот: пустой объект без поворота, внутри него лежачий цилиндр.
        // Крутится пустой объект вокруг своей оси X, то есть вдоль цилиндра.
        var crank = new GameObject("Ворот").transform;
        crank.SetParent(root.transform, false);
        crank.localPosition = new Vector3(0f, 1.8f, 0f);
        var log = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
        Object.DestroyImmediate(log.GetComponent<Collider>());
        log.transform.SetParent(crank, false);
        log.transform.localRotation = Quaternion.Euler(0f, 0f, 90f);
        log.transform.localScale = new Vector3(0.12f, 0.7f, 0.12f);
        log.GetComponent<Renderer>().sharedMaterial = wood;

        PropKit.Part(crank, "Ручка", PrimitiveType.Cube, new Vector3(0.8f, 0f, 0.15f), new Vector3(0.05f, 0.05f, 0.35f), "Metal", collider: false);
        // Двускатный навес над колодцем и ведро на цепи.
        PropKit.Part(root.transform, "Навес", PrimitiveType.Cube, new Vector3(-0.4f, 2.25f, 0f), new Vector3(1f, 0.05f, 1.3f), "Roof", new Vector3(0f, 0f, 35f), false);
        PropKit.Part(root.transform, "Навес", PrimitiveType.Cube, new Vector3(0.4f, 2.25f, 0f), new Vector3(1f, 0.05f, 1.3f), "Roof", new Vector3(0f, 0f, -35f), false);
        PropKit.Part(root.transform, "Цепь", PrimitiveType.Cube, new Vector3(0f, 1.45f, 0f), new Vector3(0.02f, 0.6f, 0.02f), "Metal", collider: false);
        PropKit.Part(root.transform, "Ведро", PrimitiveType.Cylinder, new Vector3(0f, 1.05f, 0f), new Vector3(0.28f, 0.14f, 0.28f), "Metal", collider: false);
        PropKit.Part(root.transform, "Желоб", PrimitiveType.Cube, new Vector3(0f, 0.75f, -0.8f), new Vector3(0.3f, 0.08f, 0.6f), "Box", collider: false);

        var well = root.AddComponent<Well>();
        SetObject(well, "crank", crank);
    }

    // ---------------------------------------------------------------- бункер

    static void BuildBunker()
    {
        var scene = NewScene();
        var metal = GetMaterial("Metal", new Color(0.3f, 0.32f, 0.33f));
        var player = GetMaterial("Player", new Color(0.25f, 0.4f, 0.6f));
        var grey = GetMaterial("Grey", new Color(0.45f, 0.5f, 0.45f));
        var antidote = GetMaterial("Antidote", new Color(0.3f, 0.9f, 0.4f));
        var item = GetMaterial("Item", new Color(0.3f, 0.7f, 0.9f));

        // Солнца нет, рассеянный свет почти чёрный: без фонарика видно только аварийные лампы.
        RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Flat;
        Clock(null);
        GraphicsSetup.Apply(GraphicsSetup.Look.Bunker);
        RenderSettings.ambientLight = new Color(0.03f, 0.03f, 0.04f);
        PropImport.Setup();

        // План Plans.Bunker: 36 × 18 м, клетка 1,2 м. Стены бетонные с обеих сторон,
        // крыши нет (сверху камера), двери — гермодвери.
        var style = new HouseKit.Style
        {
            outer = "BunkerWall", plinth = "BunkerWall", plinthH = 0.05f, floor = "Concrete", kitchenFloor = "Concrete",
            wallpapers = new[] { "BunkerWall", "Concrete" }, kitchenWall = "BunkerWall", noRoof = true, curtains = false,
            trim = "Metal", nalichnik = "Metal", door = "Metal", seed = 99,
        };
        style.contents['S'] = new[] { ("lab_journal", 1), ("antidote", 2), ("ammo_9", 6) };
        style.contents['m'] = new[] { ("antidote", 1), ("bandage", 2), ("gas_filter", 1) };
        style.names['S'] = "сейф лаборатории";
        var bunker = HouseKit.Build("Бункер «Подземка»", Plans.Bunker, Vector3.zero, 0f, style);
        Vector3 Mark(char ch) => bunker.marks.TryGetValue(ch, out var l) && l.Count > 0 ? l[0] : Vector3.zero;
        Vector3 Cell(int i, int j) => bunker.root.TransformPoint(new Vector3((i - (Plans.Bunker[0].Length - 1) / 2f) * HouseKit.Cell, 0f, ((Plans.Bunker.Length - 1) / 2f - j) * HouseKit.Cell));

        var floor = Ground(60f, GetMaterial("Concrete", new Color(0.55f, 0.55f, 0.52f)));
        floor.transform.position = new Vector3(0f, -0.02f, 0f);

        // Гермодверь лаборатории заперта, пока нет питания.
        var labDoor = bunker.doorAt[new Vector2Int(21, 3)];
        labDoor.name = "Гермодверь лаборатории";
        SetBool(labDoor, "locked", true);
        SetString(labDoor, "lockedMessage", "Гермодверь не открывается. Нет питания");

        // Свет: аварийные красные лампы горят всегда, белые в столовой и лаборатории — от рубильника.
        var red = new Color(1f, 0.25f, 0.2f);
        PointLight("Аварийная лампа", Cell(2, 2) + Vector3.up * 2.6f, new Color(1f, 0.9f, 0.7f), 1.2f, 6f);
        foreach (var (i, j) in new[] { (8, 3), (6, 10), (16, 12), (25, 10) })
            PointLight("Аварийная лампа", Cell(i, j) + Vector3.up * 2.6f, red, 1.5f, 7f);
        var lamps = new List<Light>();
        foreach (var (i, j) in new[] { (14, 3), (18, 6), (24, 2), (25, 5) })
        {
            lamps.Add(PointLight("Лампа", Cell(i, j) + Vector3.up * 2.7f, Color.white, 3f, 9f));
            PropKit.Model(PropKit.Root("Светильник", Cell(i, j) + Vector3.up * 2.95f), "Светильник", "mounted_fluorescent_lights", Vector3.zero, 1.2f, 0f, false);
        }
        foreach (var l in lamps) l.enabled = false;

        // Рубильник на стене генераторной, генератор с выхлопом, канистра, щиток, трубы под потолком.
        Vector3 leverAt = Mark('V') + Vector3.right * (HouseKit.Cell / 2f - HouseKit.T / 2f - 0.12f);
        BuildLever(leverAt, metal, labDoor, lamps.ToArray());
        Vector3 gen = Mark('G');
        var genRoot = PropKit.Root("Генератор", gen);
        if (PropKit.Model(genRoot, "Генератор", "portable_generator", Vector3.zero, 1.6f, 180f) == null)
            PropKit.Part(genRoot, "Генератор", PrimitiveType.Cube, new Vector3(0f, 0.7f, 0f), new Vector3(2.4f, 1.4f, 1.2f), "TractorRed");
        PropKit.Part(genRoot, "Выхлоп", PrimitiveType.Cylinder, new Vector3(0.4f, 1.9f, 0.3f), new Vector3(0.18f, 0.8f, 0.18f), "Rust", collider: false);
        PropKit.Model(genRoot, "Канистра", "metal_jerrycan", new Vector3(1.6f, 0f, -0.5f), 0.46f, 15f);
        PropKit.Model(PropKit.Root("Щиток", Cell(12, 10) + new Vector3(-0.45f, 1.1f, 0f)), "Щиток", "utility_box_01", Vector3.zero, 0.6f, 90f, false);
        var pipes = new GameObject("Трубы").transform;
        foreach (var (a, b) in new[] { (Cell(12, 7), Cell(20, 7)), (Cell(1, 7), Cell(10, 7)), (Cell(22, 7), Cell(28, 7)) })
        {
            var mid = (a + b) / 2f + Vector3.up * 2.75f;
            PropKit.Part(pipes, "Труба", PrimitiveType.Cylinder, mid, new Vector3(0.16f, Vector3.Distance(a, b) / 2f, 0.16f), "Rust", new Vector3(0f, 0f, 90f), false);
            PropKit.Part(pipes, "Кабель", PrimitiveType.Cube, mid + Vector3.back * 0.3f - Vector3.up * 0.2f, new Vector3(Vector3.Distance(a, b), 0.05f, 0.05f), "Tire", collider: false);
        }

        // Лестница наверх: выход с уровня, но только с антидотом.
        Vector3 up = Mark('A');
        var ladderRoot = PropKit.Root("Лестница наверх", up + new Vector3(-0.2f, 0f, 0.3f), 0f);
        var ladderModel = PropKit.Model(ladderRoot, "Лестница", "ladder_sectioned_01", Vector3.zero, 3f, 0f);
        if (ladderModel == null)
            ladderModel = Block("Лестница", up + new Vector3(0f, 1.5f, 0.4f), new Vector3(0.8f, 3f, 0.1f), metal, ladderRoot);
        var exit = ladderModel.AddComponent<LevelExit>();
        SetString(exit, "prompt", "Подняться по лестнице наверх");
        SetBool(exit, "needsItem", true);
        Set(exit, "requiredItem", p => p.enumValueIndex = (int)ItemId.Antidote);
        SetString(exit, "missingMessage", "Без антидота наверх возвращаться незачем");
        SetString(exit, "nextScene", "");

        Pickup(ItemId.Antidote, Cell(23, 4) + Vector3.up * 0.8f, antidote);
        Pickup(ItemId.Batteries, Cell(15, 12), item);
        Pickup(ItemId.Water, Cell(14, 6), item);

        Navigation(Vector3.zero, new Vector3(50f, 10f, 30f));
        var info = new GameObject("Карта бункера").AddComponent<MapInfo>();
        SetString(info, "mapName", "Bunker");
        Set(info, "center", p => p.vector2Value = Vector2.zero);
        Set(info, "size", p => p.vector2Value = new Vector2(40f, 40f));
        SetBool(info, "fullyKnown", true);

        var playerObject = Player(up + new Vector3(1.4f, 0f, -1.4f), player, true);
        playerObject.transform.rotation = Quaternion.Euler(0f, 90f, 0f);
        int n = 1;
        foreach (var (i, j) in new[] { (15, 4), (8, 2), (5, 10), (17, 12), (24, 9), (26, 12), (14, 7), (3, 12), (18, 2) })
            Grey(Cell(i, j), grey, n++);

        Camera(playerObject, Color.black);
        GameSystems(ItemId.Antidote,
            "Найди антидот «ПФ-2» в лаборатории. Гермодвери нужно питание",
            "Вернись к лестнице и выберись наверх");

        EditorSceneManager.SaveScene(scene, BunkerPath);
        MapSnapshot.Render("Bunker", Vector2.zero, 40f);
    }

    static void BuildLever(Vector3 position, Material metal, Door door, params Light[] lamps)
    {
        var root = new GameObject("Рубильник");
        root.transform.position = position;
        Block("Щиток", position + new Vector3(0f, 1.2f, 0f), new Vector3(0.2f, 0.6f, 0.4f), metal, root.transform);

        var handle = new GameObject("Ручка").transform;
        handle.SetParent(root.transform, false);
        handle.localPosition = new Vector3(0.15f, 1.3f, 0f);
        var stick = Block("Рычаг", Vector3.zero, new Vector3(0.06f, 0.4f, 0.06f), metal, handle);
        Object.DestroyImmediate(stick.GetComponent<Collider>());
        stick.transform.localPosition = new Vector3(0f, 0.2f, 0f);

        var lever = root.AddComponent<Lever>();
        SetObject(lever, "door", door);
        SetObject(lever, "handle", handle);
        Set(lever, "lamps", p =>
        {
            p.arraySize = lamps.Length;
            for (int i = 0; i < lamps.Length; i++)
                p.GetArrayElementAtIndex(i).objectReferenceValue = lamps[i];
        });
    }
}
