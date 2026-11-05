using System.Collections.Generic;
using UnityEditor;
using UnityEngine;
using static SceneBuildKit;

// Район Сарыкудук, 240 × 240 м (x, z от −120 до 120), по карте старой игры:
//   трасса с запада на восток (z = −12), к северу посёлок: улица Ленина (x = −45) и поперёк
//   Садовая (z = 20) и Мира (z = 70), участки с домами фасадом на улицу, площадь с магазином,
//   клубом и колодцем, «двухэтажка» с юртой;
//   за арыком (x = 22) колхоз «Заря» с жителями и хлопковым полем;
//   на востоке железная дорога (x = 106) и станция; на юге насосная, люк «Подземки»,
//   высохшее русло, солончак с ржавым сейнером; на юго-западе лагерь «Волков степи»,
//   на западе их блокпост на трассе.
// Всё, что занимает место, записывается в Occupancy: столбы, деревья и кусты не встают
// на дороги и в дома.
public static class VillageBuilder
{
    const float Half = 120f;
    const float HighwayZ = -12f;
    const float LeninX = -45f;
    const float SadovayaZ = 20f;
    const float MiraZ = 70f;
    const float ArykX = 22f;
    const float RailX = 106f;

    // ---------------------------------------------------------------- занятые места

    class Occupancy
    {
        readonly List<(Vector2 c, Vector2 half, float cos, float sin)> rects = new();

        public void Add(Vector3 center, Vector2 size, float yaw = 0f)
        {
            float r = yaw * Mathf.Deg2Rad;
            rects.Add((new Vector2(center.x, center.z), size / 2f, Mathf.Cos(r), Mathf.Sin(r)));
        }

        public void Road(Vector3 a, Vector3 b, float width)
        {
            Vector3 d = b - a;
            Add((a + b) / 2f, new Vector2(width, d.magnitude), Mathf.Atan2(d.x, d.z) * Mathf.Rad2Deg);
        }

        public bool Free(Vector3 p, float radius)
        {
            if (Mathf.Abs(p.x) > Half - 3f || Mathf.Abs(p.z) > Half - 3f)
                return false;
            foreach (var (c, half, cos, sin) in rects)
            {
                Vector2 d = new Vector2(p.x, p.z) - c;
                // В осях прямоугольника.
                float lx = d.x * cos - d.y * sin, lz = d.x * sin + d.y * cos;
                if (Mathf.Abs(lx) < half.x + radius && Mathf.Abs(lz) < half.y + radius)
                    return false;
            }
            return true;
        }
    }

    static Occupancy occ;
    static VillageTerrain land;
    static System.Random rnd;
    static readonly List<Vector3> greySpots = new();

    static Material M(string name) => PropKit.M(name);

    // ---------------------------------------------------------------- сцена

    public static void Build(string scenePath)
    {
        var scene = NewScene();
        occ = new Occupancy();
        rnd = new System.Random(1999);
        greySpots.Clear();
        PropImport.Setup();

        var sun = Sun(1.2f, new Color(0.55f, 0.53f, 0.55f));
        Clock(sun);
        GraphicsSetup.Apply(GraphicsSetup.Look.Steppe);
        land = new VillageTerrain(Half * 2f + 30f);
        Terrain();

        var border = new GameObject("Граница района").transform;
        ChainFence(border, new Vector3(-Half, 0f, -Half), new Vector3(Half, 0f, -Half), 2.4f);
        ChainFence(border, new Vector3(-Half, 0f, Half), new Vector3(Half, 0f, Half), 2.4f);
        ChainFence(border, new Vector3(-Half, 0f, -Half), new Vector3(-Half, 0f, Half), 2.4f);
        ChainFence(border, new Vector3(Half, 0f, -Half), new Vector3(Half, 0f, Half), 2.4f);

        Roads();
        River();
        var start = Village();
        Square();
        Zarya();
        Railway();
        PumpStation();
        Hatch();
        BanditCamp();
        Checkpoint();
        Ship();
        SteppeWells();
        Utilities();
        Wrecks();
        Nature();

        DustZone(new Vector3(-30f, 0f, -42f), 10f, M("Danger"));
        DustZone(new Vector3(40f, 0f, -92f), 8f, M("Danger"));

        land.Build(rnd);
        Navigation(Vector3.zero, new Vector3(Half * 2f, 24f, Half * 2f));
        Enemies();

        var player = Player(start, M("Player"), true);
        Camera(player, new Color(0.78f, 0.72f, 0.6f));
        var manager = GameSystems(ItemId.BunkerKey, "Найди ключ от люка «Подземки»", "Спустись в люк «Подземки» на юге района");
        SetBool(manager, "storyObjective", true);

        var info = new GameObject("Карта района").AddComponent<MapInfo>();
        SetString(info, "mapName", "Village");
        Set(info, "center", p => p.vector2Value = Vector2.zero);
        Set(info, "size", p => p.vector2Value = new Vector2(Half * 2f, Half * 2f));

        UnityEditor.SceneManagement.EditorSceneManager.SaveScene(scene, scenePath);
        MapSnapshot.Render("Village", Vector2.zero, Half * 2f);
    }

    // ---------------------------------------------------------------- земля

    static void Terrain()
    {
        // Высохшее русло: неглубокая песчаная ложбина по синусоиде через весь юг.
        System.Func<float, Vector2> bed = t => { float x = -Half - 10f + t * (Half * 2f + 20f); return new Vector2(x, -80f + 5f * Mathf.Sin(x / 16f)); };
        land.Carve(bed, 120, 0.55f, 1.5f, 4f);
        land.PaintAlong(bed, 120, 6f, VillageTerrain.Layer.Sand, 3f);
        // Солончак на юго-западе, пятна песка в степи.
        land.PaintEllipse(new Vector3(-78f, 0f, -104f), new Vector2(84f, 34f), 0f, VillageTerrain.Layer.Salt, 6f);
        for (int i = 0; i < 26; i++)
        {
            var p = new Vector3(Rand(-Half, Half), 0f, Rand(-Half, Half));
            land.PaintEllipse(p, new Vector2(Rand(8f, 20f), Rand(6f, 15f)), Rand(0f, 180f), VillageTerrain.Layer.Sand, 4f);
        }
    }

    // Пятно земли нужного вида на Terrain (раньше были плоские плашки).
    static void Patch(Transform root, string name, Vector3 pos, Vector2 size, float yaw, string mat, bool round = false)
    {
        var layer = mat switch
        {
            "Sand" => VillageTerrain.Layer.Sand,
            "Salt" => VillageTerrain.Layer.Salt,
            "Gravel" => VillageTerrain.Layer.Gravel,
            _ => VillageTerrain.Layer.Dirt,
        };
        if (round) land.PaintEllipse(pos, size, yaw, layer, 3f);
        else land.PaintRect(pos, size, yaw, layer, 1.5f);
    }

    static float Rand(float a, float b) => a + (float)rnd.NextDouble() * (b - a);

    // ---------------------------------------------------------------- дороги

    static void Roads()
    {
        var root = new GameObject("Дороги").transform;
        // Трасса: асфальт 8 м, обочины, прерывистая осевая.
        Strip(root, "Трасса", new Vector3(-Half, 0f, HighwayZ), new Vector3(Half, 0f, HighwayZ), 8f, "Road", 0.03f);
        land.PaintRoad(new Vector3(-Half - 10f, 0f, HighwayZ), new Vector3(Half + 10f, 0f, HighwayZ), 11.5f, VillageTerrain.Layer.Gravel);
        for (float x = -Half + 2f; x < Half; x += 8f)
            Strip(root, "Разметка", new Vector3(x, 0f, HighwayZ), new Vector3(x + 3f, 0f, HighwayZ), 0.14f, "Frame", 0.036f, false);
        occ.Road(new Vector3(-Half, 0f, HighwayZ), new Vector3(Half, 0f, HighwayZ), 12f);

        // Грунтовые улицы посёлка.
        Dirt(root, "Улица Ленина", new Vector3(LeninX, 0f, HighwayZ + 4f), new Vector3(LeninX, 0f, 104f), 6f);
        Dirt(root, "Садовая улица", new Vector3(-106f, 0f, SadovayaZ), new Vector3(10f, 0f, SadovayaZ), 6f);
        Dirt(root, "Улица Мира", new Vector3(-106f, 0f, MiraZ), new Vector3(10f, 0f, MiraZ), 6f);
        // Дороги к «Заре», насосной, люку, лагерю и станции.
        Dirt(root, "Дорога на «Зарю»", new Vector3(60f, 0f, HighwayZ + 4f), new Vector3(60f, 0f, 31f), 5f);
        Dirt(root, "Дорога к насосной", new Vector3(60f, 0f, HighwayZ - 4f), new Vector3(66f, 0f, -51f), 4f);
        Dirt(root, "Дорога к люку", new Vector3(0f, 0f, HighwayZ - 4f), new Vector3(0f, 0f, -88f), 3.5f);
        Dirt(root, "Колея к лагерю", new Vector3(-58f, 0f, HighwayZ - 4f), new Vector3(-64f, 0f, -58f), 3.5f);
        Dirt(root, "Тропа к «Заре»", new Vector3(10f, 0f, MiraZ), new Vector3(40f, 0f, 60f), 2.5f);
    }

    static GameObject Strip(Transform root, string name, Vector3 a, Vector3 b, float width, string mat, float y, bool texture = true)
    {
        Vector3 d = b - a;
        var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
        go.name = name;
        Object.DestroyImmediate(go.GetComponent<Collider>());
        go.transform.SetParent(root, false);
        go.transform.position = (a + b) / 2f + Vector3.up * y;
        go.transform.rotation = Quaternion.LookRotation(new Vector3(d.x, 0f, d.z));
        go.transform.localScale = new Vector3(width, 0.02f, d.magnitude);
        go.GetComponent<Renderer>().sharedMaterial = M(mat);
        if (texture)
            TextureScale(go, M(mat));
        return go;
    }

    static void Dirt(Transform root, string name, Vector3 a, Vector3 b, float width)
    {
        land.PaintRoad(a, b, width, VillageTerrain.Layer.Dirt);
        occ.Road(a, b, width + 2f);
    }

    // ---------------------------------------------------------------- арык

    // ---------------------------------------------------------------- посёлок

    // Участки вдоль Садовой и Мира. Возвращает точку, где герой приходит в себя.
    static Vector3 Village()
    {
        var root = new GameObject("Сарыкудук").transform;
        Vector3 start = Vector3.zero;
        int n = 0;
        // (z улицы, сторона: −1 юг, +1 север, участки по x)
        var rows = new List<(float street, int side, float[] xs)>
        {
            (SadovayaZ, -1, new[] { -104f, -86f, -68f, -40f, -22f }),
            (SadovayaZ, 1, new[] { -104f, -86f, -68f }),
            (MiraZ, -1, new[] { -104f, -86f, -68f }),
            (MiraZ, 1, new[] { -104f, -86f, -68f, -40f }),
        };
        foreach (var (street, side, xs) in rows)
            foreach (float x0 in xs)
            {
                bool isStart = n == 0;
                var door = Plot(root, x0, 18f, street, side, n++, isStart);
                if (isStart) start = door;
            }
        Marker("Сарыкудук", new Vector3(-60f, 0f, 46f), MapMarker.Kind.Place, true);
        return start;
    }

    // Участок 18 × 20 м: штакетник с калиткой, дом фасадом на улицу, сарай, огород, туалет.
    static Vector3 Plot(Transform root, float x0, float width, float street, int side, int index, bool start)
    {
        float front = street + side * (3f + 1.5f);
        float depth = 19f;
        float back = front + side * depth;
        float cx = x0 + width / 2f;
        var plot = PropKit.Root(start ? "Участок Толика" : $"Участок {index + 1}", new Vector3(cx, 0f, (front + back) / 2f), 0f, root);
        occ.Add(plot.position, new Vector2(width, depth));

        // Дом: фасад (последняя строка плана) к улице.
        string[][] plans = { Plans.HouseSmall, Plans.HouseSmallB, Plans.HouseBig, Plans.HouseOld };
        string[] plan = start ? Plans.HouseSmall : plans[(index * 7 + 3) % plans.Length];
        float yaw = side > 0 ? 0f : 180f;
        float houseDepth = (plan.Length - 1) * HouseKit.Cell + HouseKit.T;
        float houseWidth = (plan[0].Length - 1) * HouseKit.Cell + HouseKit.T;
        float hx = cx + (index % 2 == 0 ? -1f : 1f) * Mathf.Max(0f, (width - houseWidth) / 2f - 1.2f);
        var style = HouseStyle(index);
        if (start)
        {
            style.contents['x'] = new[] { ("hammer", 1), ("planks", 3), ("nails", 4) };
            style.contents['K'] = new[] { ("matches", 1), ("bottle_empty", 1), ("suhari", 1) };
            style.names['x'] = "ящик с инструментом";
        }
        var house = HouseKit.Build(start ? "Дом Толика" : "Дом", plan, new Vector3(hx, 0f, front + side * (3f + houseDepth / 2f)), yaw, style, plot);
        occ.Add(house.root.position, house.size + Vector2.one, yaw);
        // Двор утоптан: грунт вокруг дома, на участке травы нет.
        land.PaintRect(house.root.position, house.size + Vector2.one * 3f, yaw, VillageTerrain.Layer.Dirt, 2.5f);
        land.NoGrass(plot.position, 11f);

        // Штакетник по периметру, калитка напротив двери дома.
        var fence = PropKit.Root("Забор", Vector3.zero, 0f, plot);
        float gate = house.frontDoor.x;
        Picket(fence, new Vector3(x0, 0f, front), new Vector3(x0 + width, 0f, front), (gate - x0 - 0.8f, gate - x0 + 0.8f));
        Picket(fence, new Vector3(x0, 0f, back), new Vector3(x0 + width, 0f, back));
        Picket(fence, new Vector3(x0, 0f, front), new Vector3(x0, 0f, back));
        Picket(fence, new Vector3(x0 + width, 0f, front), new Vector3(x0 + width, 0f, back));
        // Тропинка от калитки к крыльцу.
        land.PaintRoad(new Vector3(gate, 0f, front), new Vector3(gate, 0f, house.frontDoor.z), 1.2f, VillageTerrain.Layer.Dirt);

        // Двор: сарай в дальнем углу, огород, туалет, поленница, бочка, скамейка у калитки.
        float sx = index % 2 == 0 ? x0 + width - 3.5f : x0 + 3.5f;
        var shed = HouseKit.Build("Сарай", Plans.Shed, new Vector3(sx, 0f, back - side * 3f), yaw, new HouseKit.Style
        {
            outer = "OldPlanks", plinth = "OldPlanks", plinthH = 0.1f, floor = "Dirt", kitchenFloor = "Dirt", roof = "Roof",
            wallpapers = new[] { "OldPlanks" }, curtains = false, chimney = false, nalichnik = "OldPlanks", trim = "OldPlanks", seed = index,
        }, plot);
        float gx = index % 2 == 0 ? x0 + 4f : x0 + width - 4f;
        for (int k = 0; k < 4; k++)
            Strip(plot, "Грядка", new Vector3(gx - 2.5f, 0f, back - side * (2f + k * 1.4f)), new Vector3(gx + 2.5f, 0f, back - side * (2f + k * 1.4f)), 0.8f, "Dirt", 0.03f);
        for (int k = 0; k < 6; k++)
            PropKit.NoShadows(PropKit.Model(plot, "Ботва", "weed_plant_02", plot.InverseTransformPoint(new Vector3(gx - 2f + k * 0.8f, 0f, back - side * (2f + (k % 4) * 1.4f))), 0.45f, k * 50f, false));
        var outhouse = PropKit.Root("Туалет", new Vector3(index % 2 == 0 ? x0 + 1.5f : x0 + width - 1.5f, 0f, back - side * 1.5f), yaw + 180f, plot);
        PropKit.Part(outhouse, "Будка", PrimitiveType.Cube, new Vector3(0f, 1.1f, 0f), new Vector3(1.1f, 2.2f, 1.1f), "OldPlanks");
        PropKit.Part(outhouse, "Крыша", PrimitiveType.Cube, new Vector3(0f, 2.3f, 0f), new Vector3(1.3f, 0.06f, 1.4f), "Roof", new Vector3(10f, 0f, 0f), false);
        PropKit.Part(outhouse, "Дверь", PrimitiveType.Cube, new Vector3(0f, 1f, -0.56f), new Vector3(0.7f, 1.8f, 0.04f), "DarkWood", collider: false);
        var bench = PropKit.Bench(new Vector3(gate + 1.8f, 0f, front - side * 0.75f), yaw);
        bench.SetParent(plot, true);
        PropKit.Model(plot, "Поленница", "dry_branches_medium_01", plot.InverseTransformPoint(new Vector3(sx + (index % 2 == 0 ? -2.5f : 2.5f), 0f, back - side * 2f)), 1.2f, 20f);
        if (index % 3 == 0)
            PropKit.Barrel(new Vector3(hx + houseWidth / 2f + 0.8f, 0f, house.root.position.z)).SetParent(plot, true);
        if (index % 4 == 1)
            PropKit.Tree(new Vector3(cx, 0f, back - side * 6f), 1.1f, rnd).SetParent(plot, true);
        if (index % 3 == 1)
            Crate("Ящик во дворе", new Vector3(sx, 0f, back - side * 6.5f), M("Box"), "crate");

        // «Серые» бродят по дворам и в домах.
        if (!start)
        {
            greySpots.Add(new Vector3(gate + 2f, 0f, front - side * 0.8f));
            if (index % 2 == 0) greySpots.Add(Inside(house));
        }
        return Inside(house) + Vector3.up * HouseKit.FloorY;
    }

    // Точка в доме: полтора метра от входной двери внутрь (центр дома может прийтись на стену).
    static Vector3 Inside(HouseKit.Result r) => Vector3.MoveTowards(r.frontDoor, r.root.position, 1.6f);

    static HouseKit.Style HouseStyle(int index)
    {
        string[] outers = { "Wall", "WallBlue", "Whitewash", "Brick", "Wall" };
        string[] roofs = { "Roof", "Slate", "Roof", "Slate" };
        string[] nal = { "PaintedWood", "Frame", "PaintedWood", "DarkWood" };
        var style = new HouseKit.Style
        {
            outer = outers[index % outers.Length],
            roof = roofs[index % roofs.Length],
            nalichnik = nal[index % nal.Length],
            gable = index % 2 == 0 ? "OldPlanks" : outers[index % outers.Length],
            seed = index * 17,
        };
        if (index % 5 == 2)
            style.wallpapers = new[] { "WallpaperOld", "WallpaperBlue", "WallpaperOld" };
        return style;
    }

    // ---------------------------------------------------------------- площадь

    static void Square()
    {
        var root = new GameObject("Площадь").transform;
        Patch(root, "Площадь", new Vector3(-16f, 0.015f, 45f), new Vector2(46f, 38f), 0f, "Dirt");
        occ.Add(new Vector3(-16f, 0f, 45f), new Vector2(46f, 40f));

        var shop = HouseKit.Build("Магазин «Продукты»", Plans.Shop, new Vector3(-30f, 0f, 30.2f), 0f, new HouseKit.Style
        {
            outer = "Brick", roof = "Slate", gable = "Brick", floor = "Linoleum", kitchenFloor = "Linoleum", nalichnik = "Frame",
            wallpapers = new[] { "Whitewash" }, curtains = false, seed = 5,
        }, root);
        Sign(root, "Вывеска «Продукты»", shop.root.TransformPoint(new Vector3(0f, 3.25f, -shop.size.y / 2f - 0.05f)), shop.root.eulerAngles.y, 3.6f, "AwningRed");
        var club = HouseKit.Build("Клуб", Plans.Club, new Vector3(-5f, 0f, 58.5f), 0f, new HouseKit.Style
        {
            outer = "Wall", roof = "Roof", gable = "Wall", floor = "FloorWoodLight", nalichnik = "Frame",
            wallpapers = new[] { "WallpaperBlue" }, curtains = true, seed = 9,
        }, root);
        Sign(root, "Вывеска «Клуб»", club.root.TransformPoint(new Vector3(0f, 3.25f, -club.size.y / 2f - 0.05f)), club.root.eulerAngles.y, 3f, "Danger");

        // Колодец, памятник, лавочки, фонари и тополя по краям площади.
        GameScenesBuilder.BuildWell(new Vector3(-14f, 0f, 42f), M("Concrete"), M("Box"));
        // Памятник павшим: ступени, постамент, стела со звездой, бронзовая доска, вечный огонь
        // (давно погасший), цепи на столбиках. Лицом на юг, к магазину.
        var monument = PropKit.Root("Памятник", new Vector3(-30f, 0f, 46f), 180f, root);
        PropKit.Model(monument, "Памятник", "monument", Vector3.zero, 6.2f);
        foreach (var (x, z, yaw) in new[] { (-34f, 42f, 90f), (-26f, 42f, -90f), (-18f, 48f, 180f), (-10f, 48f, 180f) })
            PropKit.Bench(new Vector3(x, 0f, z), yaw).SetParent(root, true);
        foreach (var (x, z) in new[] { (-38f, 36f), (-38f, 54f), (4f, 36f), (6f, 50f), (-22f, 52f) })
            PropKit.Tree(new Vector3(x, 0f, z), 1.2f, rnd).SetParent(root, true);
        Marker("Магазин «Продукты»", shop.root.position, MapMarker.Kind.Place);
        Marker("Клуб", club.root.position, MapMarker.Kind.Place);
        Marker("Колодец", new Vector3(-14f, 0f, 42f), MapMarker.Kind.Water);
        greySpots.Add(new Vector3(-20f, 0f, 40f));
        greySpots.Add(new Vector3(-8f, 0f, 46f));
        greySpots.Add(Inside(club));
        greySpots.Add(Inside(shop));

        // «Двухэтажка» на Мира и юрта рядом с ней.
        var panel = HouseKit.Build("Двухэтажка", Plans.Panel, new Vector3(-12f, 0f, MiraZ + 4.5f + 3.8f), 0f, new HouseKit.Style
        {
            outer = "Concrete", plinth = "Concrete", roof = "Slate", flatRoof = true, floors = 2, nalichnik = "Concrete", trim = "Frame",
            floor = "Linoleum", seed = 21,
        }, root);
        occ.Add(panel.root.position, panel.size + Vector2.one * 2f);
        PropKit.Yurt("Юрта у двухэтажки", new Vector3(6f, 0f, MiraZ + 9f), 200f).SetParent(root, true);
        occ.Add(new Vector3(6f, 0f, MiraZ + 9f), new Vector2(7f, 7f));
        Crate("Сундук в юрте", new Vector3(6.5f, 0f, MiraZ + 10f), M("DarkWood"), "yurt");
        Marker("Двухэтажка", panel.root.position, MapMarker.Kind.Place);
        greySpots.Add(panel.root.position + new Vector3(4f, 0f, -6f));

        // Остановка автобуса у трассы.
        var stop = PropKit.Root("Остановка", new Vector3(LeninX + 6f, 0f, HighwayZ + 7.5f), 180f, root);
        PropKit.Part(stop, "Задняя стенка", PrimitiveType.Cube, new Vector3(0f, 1.2f, 0.8f), new Vector3(4f, 2.4f, 0.12f), "Concrete");
        PropKit.Part(stop, "Боковина", PrimitiveType.Cube, new Vector3(-2f, 1.2f, 0.2f), new Vector3(0.12f, 2.4f, 1.3f), "Concrete");
        PropKit.Part(stop, "Боковина", PrimitiveType.Cube, new Vector3(2f, 1.2f, 0.2f), new Vector3(0.12f, 2.4f, 1.3f), "Concrete");
        PropKit.Part(stop, "Навес", PrimitiveType.Cube, new Vector3(0f, 2.45f, 0.1f), new Vector3(4.4f, 0.12f, 1.7f), "Concrete", collider: false);
        PropKit.Part(stop, "Скамья", PrimitiveType.Cube, new Vector3(0f, 0.45f, 0.5f), new Vector3(3.4f, 0.08f, 0.4f), "OldPlanks");
        PropKit.Part(stop, "Мозаика", PrimitiveType.Cube, new Vector3(0f, 1.6f, 0.73f), new Vector3(3f, 1f, 0.02f), "WallTiles", collider: false);
        occ.Add(stop.position, new Vector2(5f, 3f));
    }

    static void Sign(Transform root, string name, Vector3 pos, float yaw, float width, string mat)
    {
        var s = PropKit.Root(name, pos, yaw, root);
        PropKit.Part(s, "Щит", PrimitiveType.Cube, Vector3.zero, new Vector3(width, 0.6f, 0.06f), mat, collider: false);
        PropKit.Part(s, "Рамка", PrimitiveType.Cube, new Vector3(0f, 0f, 0.02f), new Vector3(width + 0.12f, 0.72f, 0.04f), "Metal", collider: false);
    }

    // ---------------------------------------------------------------- «Заря»

    static void Zarya()
    {
        var zarya = new GameObject("Колхоз «Заря»").transform;
        const float x0 = 40f, x1 = 95f, z0 = 31f, z1 = 92f;
        Patch(zarya, "Двор колхоза", new Vector3((x0 + x1) / 2f, 0.014f, (z0 + z1) / 2f), new Vector2(x1 - x0, z1 - z0), 0f, "Dirt");
        Picket(zarya, new Vector3(x0, 0f, z0), new Vector3(x1, 0f, z0), (60f - x0 - 3f, 60f - x0 + 3f));
        Picket(zarya, new Vector3(x0, 0f, z1), new Vector3(x1, 0f, z1));
        Picket(zarya, new Vector3(x0, 0f, z0), new Vector3(x0, 0f, z1), (60f - z0 - 1.5f, 60f - z0 + 1.5f));
        Picket(zarya, new Vector3(x1, 0f, z0), new Vector3(x1, 0f, z1));
        occ.Add(new Vector3((x0 + x1) / 2f, 0f, (z0 + z1) / 2f), new Vector2(x1 - x0 + 2f, z1 - z0 + 2f));
        var gate = PropKit.Root("Ворота", new Vector3(60f, 0f, z0), 0f, zarya);
        PropKit.Part(gate, "Столб ворот", PrimitiveType.Cube, new Vector3(-3f, 1.4f, 0f), new Vector3(0.3f, 2.8f, 0.3f), "Brick");
        PropKit.Part(gate, "Столб ворот", PrimitiveType.Cube, new Vector3(3f, 1.4f, 0f), new Vector3(0.3f, 2.8f, 0.3f), "Brick");
        PropKit.Part(gate, "Вывеска «Заря»", PrimitiveType.Cube, new Vector3(0f, 3f, 0f), new Vector3(6.4f, 0.6f, 0.1f), "AwningRed", collider: false);
        PropKit.Part(gate, "Звезда", PrimitiveType.Cube, new Vector3(0f, 3.55f, 0f), new Vector3(0.4f, 0.4f, 0.06f), "Danger", new Vector3(0f, 0f, 45f), false);

        var office = HouseKit.Build("Контора колхоза", Plans.Office, new Vector3(54f, 0f, 84f), 0f, new HouseKit.Style
        {
            outer = "Brick", roof = "Slate", gable = "Brick", floor = "FloorWood", nalichnik = "Frame", wallpapers = new[] { "WallpaperGreen" }, seed = 31,
        }, zarya);
        var workshop = HouseKit.Build("Мастерская Кима", Plans.Workshop, new Vector3(80f, 0f, 84f), 0f, new HouseKit.Style
        {
            outer = "Brick", roof = "Roof", gable = "OldPlanks", floor = "Concrete", kitchenFloor = "Concrete", wallpapers = new[] { "Whitewash" }, curtains = false, seed = 33,
        }, zarya);
        var galya = HouseKit.Build("Дом тёти Гали", Plans.Galya, new Vector3(50f, 0f, 44f), 180f, new HouseKit.Style
        {
            outer = "WallBlue", roof = "Roof", nalichnik = "PaintedWood", wallpapers = new[] { "WallpaperRose" }, seed = 35,
        }, zarya);
        PropKit.Yurt("Юрта Бахтияра", new Vector3(84f, 0f, 52f), 270f).SetParent(zarya, true);
        Crate("Сундук в юрте Бахтияра", new Vector3(85f, 0f, 53.5f), M("DarkWood"), "yurt");
        PropKit.WaterTower("Водонапорная башня", new Vector3(91f, 0f, 88f)).SetParent(zarya, true);
        PropKit.Tractor("Трактор «Беларусь»", new Vector3(86f, 0f, 38f), 30f).SetParent(zarya, true);
        PropKit.CarWreck("УАЗ колхоза", new Vector3(73f, 0f, 37f), 100f, "CarGreen").SetParent(zarya, true);
        Crate("Багажник УАЗа", new Vector3(73f, 0f, 39.5f), M("Box"), "trunk");
        PropKit.Stall("Прилавок тёти Гали", new Vector3(58f, 0f, 49f), 180f).SetParent(zarya, true);
        PropKit.Campfire(new Vector3(68f, 0f, 60f)).SetParent(zarya, true);
        PropKit.Bench(new Vector3(68f, 0f, 62.2f), 180f).SetParent(zarya, true);
        PropKit.Bench(new Vector3(70.4f, 0f, 60f), -90f).SetParent(zarya, true);
        PropKit.Haystack(new Vector3(92f, 0f, 70f)).SetParent(zarya, true);
        PropKit.Haystack(new Vector3(89f, 0f, 75f)).SetParent(zarya, true);
        foreach (var (x, z) in new[] { (44f, 60f), (44f, 72f), (74f, 70f), (62f, 76f) })
            PropKit.Tree(new Vector3(x, 0f, z), 1.2f, rnd).SetParent(zarya, true);

        // Отравленный колодец «Зари»: заколочен.
        var bad = PropKit.Root("Отравленный колодец", new Vector3(64f, 0f, 70f), 0f, zarya);
        PropKit.Model(bad, "Сруб", "well_log", Vector3.zero, 2.75f);
        // Заколочен крест-накрест, на стойке табличка «Не пить!».
        PropKit.Part(bad, "Доска", PrimitiveType.Cube, new Vector3(0f, 1.25f, 0f), new Vector3(1.7f, 0.05f, 0.18f), "OldPlanks", new Vector3(0f, 45f, 0f), false);
        PropKit.Part(bad, "Доска", PrimitiveType.Cube, new Vector3(0f, 1.27f, 0f), new Vector3(1.7f, 0.05f, 0.18f), "OldPlanks", new Vector3(0f, -45f, 0f), false);
        PropKit.Part(bad, "Табличка", PrimitiveType.Cube, new Vector3(1.05f, 1.5f, 0f), new Vector3(0.04f, 0.4f, 0.6f), "Danger", collider: false);

        Vector3 Mark(HouseKit.Result r, char ch, Vector3 fallback) => r.marks.TryGetValue(ch, out var l) && l.Count > 0 ? l[0] : fallback;
        var erlan = PropKit.Resident("Ерлан-ага", "председатель", "erlan", Mark(office, '1', office.root.position), 180f,
            Rgb(92, 70, 120), Rgb(50, 45, 40), Rgb(190, 140, 100), PropKit.Hat.Kalpak, "SK_Erlan");
        var galyaNpc = PropKit.Resident("Тётя Галя", "торговка", "galya", Mark(galya, '3', galya.root.position), 0f,
            Rgb(150, 60, 60), Rgb(60, 50, 60), Rgb(225, 180, 150), PropKit.Hat.Scarf, "SK_Galya");
        var kim = PropKit.Resident("Виктор Ким", "механик", "kim", Mark(workshop, '5', workshop.root.position), 180f,
            Rgb(60, 80, 110), Rgb(60, 80, 110), Rgb(215, 175, 130), PropKit.Hat.Cap, "SK_Kim");
        var bakhtiyar = PropKit.Resident("Бахтияр", "переводчик", "bakhtiyar", new Vector3(80.5f, 0f, 52f), -90f,
            Rgb(210, 205, 190), Rgb(70, 60, 50), Rgb(185, 135, 95), PropKit.Hat.Doppi, "SK_Bakhtiyar");

        Marker("Колхоз «Заря»", new Vector3(67f, 0f, 62f), MapMarker.Kind.People, true);
        foreach (var (id, npc) in new[] { ("erlan", erlan), ("galya", galyaNpc), ("kim", kim), ("bakhtiyar", bakhtiyar) })
            if (npc != null)
                Portraits.Render(id, npc.transform);
        // Расписание: днём — первая метка, ночью — вторая (у Бахтияра днём у костра, ночью в юрте).
        Schedule(erlan, Mark(office, '1', office.root.position), Mark(office, '2', office.root.position));
        Schedule(galyaNpc, Mark(galya, '3', galya.root.position), Mark(galya, '4', galya.root.position));
        Schedule(kim, Mark(workshop, '5', workshop.root.position), Mark(workshop, '6', workshop.root.position));
        Schedule(bakhtiyar, new Vector3(66.5f, 0f, 58.5f), new Vector3(80.5f, 0f, 52f));

        // Хлопковое поле к югу от «Зари», по обе стороны дороги.
        var field = new GameObject("Хлопковое поле").transform;
        foreach (var (fx0, fx1) in new[] { (40f, 55f), (65.5f, 95f) })
        {
            Patch(field, "Пашня", new Vector3((fx0 + fx1) / 2f, 0.016f, 13f), new Vector2(fx1 - fx0, 24f), 0f, "Dirt");
            for (float z = 2f; z < 25f; z += 1.6f)
            {
                Strip(field, "Борозда", new Vector3(fx0, 0f, z), new Vector3(fx1, 0f, z), 0.5f, "Dirt", 0.028f);
                // Кусты через ряд и редко: модель тяжёлая, а сверху поле и так читается по бороздам.
                if (Mathf.RoundToInt(z / 1.6f) % 2 == 0)
                    for (float x = fx0 + 0.6f; x < fx1; x += Rand(2.6f, 4f))
                        Cotton(field, new Vector3(x, 0f, z));
            }
            occ.Add(new Vector3((fx0 + fx1) / 2f, 0f, 13f), new Vector2(fx1 - fx0, 25f));
        }
        Marker("Хлопковое поле", new Vector3(76f, 0f, 13f), MapMarker.Kind.Place);
    }

    static void Schedule(Npc npc, Vector3 day, Vector3 night)
    {
        if (npc == null) return;
        SetBool(npc, "scheduled", true);
        Set(npc, "dayPoint", p => p.vector3Value = day);
        Set(npc, "nightPoint", p => p.vector3Value = night);
    }

    // Куст хлопчатника: стебель и коробочки с ватой.
    static void Cotton(Transform root, Vector3 p)
    {
        var bush = PropKit.NoShadows(PropKit.Model(root, "Хлопчатник", "shrub_sorrel_01", p, Rand(0.5f, 0.75f), Rand(0f, 360f), false));
        if (bush == null) return;
        for (int k = 0; k < 3; k++)
            PropKit.Part(bush.transform, "Коробочка", PrimitiveType.Sphere, new Vector3(Rand(-0.2f, 0.2f), Rand(0.35f, 0.6f), Rand(-0.2f, 0.2f)), Vector3.one * 0.08f, "Cotton", collider: false);
    }

    static Color Rgb(int r, int g, int b) => new Color(r / 255f, g / 255f, b / 255f);

    // ---------------------------------------------------------------- железная дорога

    static void Railway()
    {
        var root = new GameObject("Железная дорога").transform;
        // Насыпь из щебня, шпалы через 0,8 м, два рельса. Переезд на трассе.
        Strip(root, "Насыпь", new Vector3(RailX, 0f, -Half), new Vector3(RailX, 0f, Half), 4.2f, "Gravel", 0.04f);
        Strip(root, "Насыпь", new Vector3(RailX + 5f, 0f, -20f), new Vector3(RailX + 5f, 0f, 60f), 4.2f, "Gravel", 0.04f);
        foreach (float x in new[] { RailX, RailX + 5f })
        {
            float from = x == RailX ? -Half : -20f, to = x == RailX ? Half : 60f;
            for (float z = from; z < to; z += 0.8f)
                PropKit.NoShadows(PropKit.Part(root, "Шпала", PrimitiveType.Cube, new Vector3(x, 0.08f, z), new Vector3(2.4f, 0.1f, 0.22f), "Sleeper", collider: false));
            foreach (float side in new[] { -0.76f, 0.76f })
                PropKit.Part(root, "Рельс", PrimitiveType.Cube, new Vector3(x + side, 0.18f, (from + to) / 2f), new Vector3(0.07f, 0.12f, to - from), "Rail", collider: false);
        }
        occ.Add(new Vector3(RailX + 2.5f, 0f, 0f), new Vector2(10f, Half * 2f));

        // Станция: зал ожидания фасадом к путям (на восток), перрон, водокачка, вагоны.
        var station = HouseKit.Build("Станция «Сарыкудук»", Plans.Station, new Vector3(RailX - 11f, 0f, 14f), -90f, new HouseKit.Style
        {
            outer = "Brick", roof = "Slate", gable = "Brick", floor = "FloorTiles", kitchenFloor = "FloorTiles", nalichnik = "Frame",
            wallpapers = new[] { "WallpaperYellow" }, curtains = false, seed = 41,
        }, root);
        occ.Add(station.root.position, new Vector2(10f, 18f));
        PropKit.Part(root, "Перрон", PrimitiveType.Cube, new Vector3(RailX - 3.2f, 0.35f, 14f), new Vector3(3.2f, 0.7f, 36f), "Concrete");
        Sign(root, "Табличка «Сарыкудук»", new Vector3(RailX - 2f, 2.6f, 14f), -90f, 3f, "WallBlue");
        PropKit.Part(root, "Столбы таблички", PrimitiveType.Cube, new Vector3(RailX - 2f, 1.3f, 14f), new Vector3(0.1f, 2.6f, 2.6f), "Metal", collider: false);
        PropKit.WaterTower("Водокачка", new Vector3(RailX - 14f, 0f, 36f)).SetParent(root, true);
        occ.Add(new Vector3(RailX - 14f, 0f, 36f), new Vector2(5f, 5f));
        for (int k = 0; k < 3; k++)
            Wagon(root, new Vector3(RailX + 5f, 0f, -6f + k * 15f), k);
        Crossing(root);
        Marker("Станция «Сарыкудук»", station.root.position, MapMarker.Kind.Place);
        foreach (var p in new[] { new Vector3(RailX - 5f, 0f, 4f), new Vector3(RailX - 5f, 0f, 24f), Inside(station), new Vector3(RailX + 2f, 0f, 30f) })
            greySpots.Add(p);
    }

    // Товарный вагон: кузов, двери, тележки. Внутри можно пошарить.
    static void Wagon(Transform root, Vector3 pos, int k)
    {
        var w = PropKit.Root($"Вагон {k + 1}", pos, 0f, root);
        PropKit.Part(w, "Кузов", PrimitiveType.Cube, new Vector3(0f, 2.3f, 0f), new Vector3(2.9f, 2.6f, 13f), k == 1 ? "RustShip" : "TractorRed");
        PropKit.Part(w, "Крыша", PrimitiveType.Cube, new Vector3(0f, 3.65f, 0f), new Vector3(3f, 0.12f, 13.1f), "Metal", collider: false);
        PropKit.Part(w, "Рама", PrimitiveType.Cube, new Vector3(0f, 0.85f, 0f), new Vector3(2.6f, 0.3f, 13.2f), "Tire");
        foreach (float side in new[] { -1.47f, 1.47f })
        {
            PropKit.Part(w, "Дверь", PrimitiveType.Cube, new Vector3(side, 2.2f, 0f), new Vector3(0.05f, 2.3f, 2.6f), "Rust", collider: false);
            for (float z = -6f; z <= 6f; z += 1.5f)
                PropKit.Part(w, "Ребро", PrimitiveType.Cube, new Vector3(side * 1.01f, 2.3f, z), new Vector3(0.04f, 2.6f, 0.08f), "Metal", collider: false);
        }
        foreach (float z in new[] { -4.5f, 4.5f })
            foreach (float x in new[] { -0.76f, 0.76f })
                foreach (float dz in new[] { -0.9f, 0.9f })
                    PropKit.Part(w, "Колесо", PrimitiveType.Cylinder, new Vector3(x, 0.45f, z + dz), new Vector3(0.9f, 0.06f, 0.9f), "Rail", new Vector3(0f, 0f, 90f), false);
        Crate($"Груз вагона {k + 1}", pos + new Vector3(-2.2f, 0f, 1.5f), M("Box"), k == 2 ? "locker" : "crate");
    }

    static void Crossing(Transform root)
    {
        foreach (var (z, yaw) in new[] { (HighwayZ - 6f, 0f), (HighwayZ + 6f, 180f) })
        {
            var b = PropKit.Root("Шлагбаум переезда", new Vector3(RailX - 4f, 0f, z), yaw, root);
            PropKit.Part(b, "Тумба", PrimitiveType.Cube, new Vector3(0f, 0.6f, 0f), new Vector3(0.4f, 1.2f, 0.4f), "Frame");
            PropKit.Part(b, "Стрела", PrimitiveType.Cube, new Vector3(0f, 1.1f, 2.5f), new Vector3(0.1f, 0.1f, 5f), "AwningRed", new Vector3(-70f, 0f, 0f), false);
            PropKit.Part(b, "Знак", PrimitiveType.Cube, new Vector3(-0.8f, 2.2f, 0f), new Vector3(0.8f, 0.8f, 0.04f), "Frame", new Vector3(0f, 0f, 45f), false);
        }
    }

    // ---------------------------------------------------------------- юг

    static void PumpStation()
    {
        var root = PropKit.Root("Насосная станция", new Vector3(66f, 0f, -60f));
        ChainFenceRect(root, new Vector3(66f, 0f, -60f), new Vector2(18f, 16f), 2.2f, gapNorth: true);
        var style = new HouseKit.Style
        {
            outer = "Concrete", roof = "Slate", flatRoof = true, floor = "Concrete", kitchenFloor = "Concrete", wallpapers = new[] { "Whitewash" },
            curtains = false, chimney = false, nalichnik = "Concrete", seed = 51,
        };
        style.contents['p'] = new[] { ("note_uz", 1), ("mask", 1) };
        var house = HouseKit.Build("Насосная", Plans.Pump, new Vector3(68f, 0f, -61f), 0f, style, root);
        foreach (var c in house.containers)
            if (c.name.Contains("насос") || c.gameObject.name.Contains("насос"))
                Set(c, "storyEffects", p =>
                {
                    p.arraySize = 2;
                    p.GetArrayElementAtIndex(0).stringValue = "quest:well=2";
                    p.GetArrayElementAtIndex(1).stringValue = "objective:Показать записку Бахтияру в «Заре»";
                });
        PropKit.Part(root, "Бак", PrimitiveType.Cylinder, new Vector3(5.5f, 1.5f, 3f), new Vector3(2.6f, 1.5f, 2.6f), "Rust");
        PropKit.Part(root, "Труба", PrimitiveType.Cylinder, new Vector3(3.8f, 0.6f, 3f), new Vector3(0.35f, 1f, 0.35f), "Rust", new Vector3(0f, 0f, 90f));
        PropKit.Part(root, "Вентиль", PrimitiveType.Cylinder, new Vector3(3.2f, 0.9f, 3f), new Vector3(0.5f, 0.04f, 0.5f), "AwningRed", new Vector3(0f, 0f, 90f), false);
        foreach (var (x, z, paint) in new[] { (-5f, -4f, "Rust"), (-4.2f, -4.6f, "Rust"), (-4.6f, -3.3f, "Danger"), (5f, -5f, "Metal") })
            PropKit.Barrel(root.TransformPoint(new Vector3(x, 0f, z)), paint).SetParent(root, true);
        Marker("Насосная станция", root.position, MapMarker.Kind.Place);
        foreach (var p in new[] { new Vector3(60f, 0f, -55f), new Vector3(72f, 0f, -66f), Inside(house) })
            greySpots.Add(p);
        occ.Add(root.position, new Vector2(20f, 18f));
    }

    static void Hatch()
    {
        // Люк «Подземки»: бетонное кольцо, крышка со штурвалом, вентиляция, сетка с табличками.
        var root = PropKit.Root("Люк «Подземки»", new Vector3(0f, 0f, -94f));
        PropKit.Part(root, "Бетонное кольцо", PrimitiveType.Cylinder, new Vector3(0f, 0.1f, 0f), new Vector3(2.4f, 0.1f, 2.4f), "Concrete");
        var lid = PropKit.Model(root, "Крышка люка", "water_manhole_cover", new Vector3(0f, 0.2f, 0f), 1.3f, 0f, true)
                  ?? PropKit.Part(root, "Крышка люка", PrimitiveType.Cylinder, new Vector3(0f, 0.22f, 0f), new Vector3(1.3f, 0.05f, 1.3f), "Metal");
        PropKit.Part(root, "Штурвал", PrimitiveType.Cylinder, new Vector3(0f, 0.38f, 0f), new Vector3(0.7f, 0.02f, 0.7f), "AwningRed", collider: false);
        PropKit.Part(root, "Вентиляция", PrimitiveType.Cylinder, new Vector3(2.4f, 1f, 0.5f), new Vector3(0.4f, 1f, 0.4f), "Metal");
        PropKit.Part(root, "Колпак", PrimitiveType.Cylinder, new Vector3(2.4f, 2.05f, 0.5f), new Vector3(0.6f, 0.05f, 0.6f), "Metal", collider: false);
        ChainFenceRect(root, root.position, new Vector2(10f, 10f), 2.2f, gapNorth: true);
        foreach (float x in new[] { -3f, 3f })
        {
            PropKit.Part(root, "Табличка", PrimitiveType.Cube, new Vector3(x, 1.5f, 5.1f), new Vector3(0.8f, 0.5f, 0.04f), "Danger", collider: false);
            PropKit.Part(root, "Стойка таблички", PrimitiveType.Cube, new Vector3(x, 0.7f, 5.1f), new Vector3(0.06f, 1.4f, 0.06f), "Metal");
        }
        var exit = lid.AddComponent<LevelExit>();
        SetString(exit, "prompt", "Спуститься в «Подземку»");
        SetBool(exit, "needsItem", true);
        Set(exit, "requiredItem", p => p.enumValueIndex = (int)ItemId.BunkerKey);
        SetString(exit, "missingMessage", "Люк заперт на замок. Ключ, говорят, у Ерлана в «Заре»");
        SetString(exit, "nextScene", SceneNames.Bunker);
        Marker("Люк «Подземки»", root.position, MapMarker.Kind.Exit);
        greySpots.Add(new Vector3(-4f, 0f, -86f));
        greySpots.Add(new Vector3(5f, 0f, -88f));
        occ.Add(root.position, new Vector2(12f, 12f));
    }

    // ---------------------------------------------------------------- бандиты

    // Лагерь «Волков степи»: кольцо из мешков с песком, шин и бетонных блоков, вышка,
    // палатки, костёр с казаном, стол, генератор, машины. Пятеро бандитов.
    static void BanditCamp()
    {
        Vector3 c = new Vector3(-80f, 0f, -60f);
        var root = PropKit.Root("Лагерь «Волков степи»", c);
        Patch(root, "Вытоптанная земля", c + Vector3.up * 0.014f, new Vector2(34f, 28f), 0f, "Dirt");
        occ.Add(c, new Vector2(36f, 30f));
        // Ограда с проходом на востоке (к колее).
        for (float a = 0f; a < 360f; a += 9f)
        {
            if (a > 70f && a < 110f) continue;
            float r = a * Mathf.Deg2Rad;
            Vector3 p = c + new Vector3(Mathf.Sin(r) * 15f, 0f, Mathf.Cos(r) * 12f);
            float yaw = -a + 90f;
            int kind = ((int)(a / 9f)) % 5;
            if (kind == 4)
                PropKit.Model(root, "Бетонный блок", "concrete_road_barrier_02", root.InverseTransformPoint(p), 1.8f, yaw);
            else if (kind == 3)
                Tyres(root, p);
            else
                Sandbags(root, p, yaw);
        }
        // Вышка из досок.
        var tower = PropKit.Root("Вышка", c + new Vector3(-10f, 0f, 7f), 30f, root);
        foreach (var (x, z) in new[] { (-1f, -1f), (1f, -1f), (-1f, 1f), (1f, 1f) })
            PropKit.Part(tower, "Опора", PrimitiveType.Cube, new Vector3(x, 2.2f, z), new Vector3(0.18f, 4.4f, 0.18f), "OldPlanks");
        PropKit.Part(tower, "Площадка", PrimitiveType.Cube, new Vector3(0f, 4.4f, 0f), new Vector3(2.8f, 0.12f, 2.8f), "OldPlanks", collider: false);
        foreach (var (x, z, yaw) in new[] { (0f, 1.4f, 0f), (0f, -1.4f, 0f), (1.4f, 0f, 90f), (-1.4f, 0f, 90f) })
            PropKit.Part(tower, "Борт", PrimitiveType.Cube, new Vector3(x, 4.9f, z), new Vector3(2.8f, 0.9f, 0.06f), "OldPlanks", new Vector3(0f, yaw, 0f), false);
        PropKit.Part(tower, "Навес", PrimitiveType.Cube, new Vector3(0f, 6.2f, 0f), new Vector3(3.2f, 0.06f, 3.2f), "Roof", new Vector3(8f, 0f, 0f), false);
        PropKit.Model(tower, "Прожектор", "industrial_wall_lamp", new Vector3(0f, 5.4f, -1.3f), 0.4f, 180f, false);
        PropKit.Part(tower, "Флаг", PrimitiveType.Cube, new Vector3(1.3f, 7.4f, 1.3f), new Vector3(0.05f, 2.6f, 0.05f), "Metal", collider: false);
        PropKit.Part(tower, "Полотнище", PrimitiveType.Cube, new Vector3(1.3f, 8.3f, 1.8f), new Vector3(0.02f, 0.6f, 0.9f), "Tire", collider: false);

        foreach (var (x, z, yaw) in new[] { (-7f, -4f, 20f), (2f, 6f, -15f), (8f, -6f, 60f) })
            Tent(root, c + new Vector3(x, 0f, z), yaw);
        var fire = PropKit.Campfire(c + new Vector3(0f, 0f, -1f));
        fire.SetParent(root, true);
        PropKit.Model(root, "Казан", "pot_enamel_01", new Vector3(0.8f, 0f, -0.4f), 0.35f, 40f, false);
        var table = PropKit.Model(root, "Стол", "WoodenTable_02", new Vector3(-3f, 0f, 3f), 1.5f, 10f);
        if (table != null)
        {
            float top = PropModels.LocalBounds(table.transform).max.y;
            PropKit.Model(table.transform, "Бутыль", "plastic_bottle_gallon", new Vector3(0.4f, top, 0f), 0.3f, 0f, false);
            PropKit.Model(table.transform, "Банки", "food_can_flat", new Vector3(-0.2f, top, 0.1f), 0.12f, 20f, false);
            PropKit.Model(table.transform, "Патроны", "ammo_box", new Vector3(-0.4f, top, -0.1f), 0.25f, 70f, false);
        }
        PropKit.Model(root, "Табурет", "folding_wooden_stool", new Vector3(-3f, 0f, 4.3f), 0.5f, 0f);
        PropKit.Model(root, "Табурет", "folding_wooden_stool", new Vector3(-4.4f, 0f, 2.5f), 0.5f, 90f);
        PropKit.Model(root, "Генератор", "portable_generator", new Vector3(9f, 0f, 4f), 0.9f, 200f);
        PropKit.Model(root, "Канистра", "metal_jerrycan_green", new Vector3(10f, 0f, 5f), 0.45f, 30f);
        PropKit.Model(root, "Канистра", "plastic_jerrycan", new Vector3(10.5f, 0f, 3.6f), 0.42f, -40f);
        PropKit.CoveredCar("Машина под брезентом", c + new Vector3(-9f, 0f, -8f), 70f).SetParent(root, true);
        PropKit.CarWreck("Разбитый «Газик»", c + new Vector3(10f, 0f, 9f), 140f, "CarGreen").SetParent(root, true);
        PropKit.Barrel(c + new Vector3(4f, 0f, -9f)).SetParent(root, true);
        PropKit.Barrel(c + new Vector3(4.7f, 0f, -9.5f), "Metal").SetParent(root, true);
        PropKit.Model(root, "Мусор", "trashbag", new Vector3(-12f, 0f, -3f), 0.6f, 10f);
        PropKit.Model(root, "Мусор", "trashbag", new Vector3(-11.4f, 0f, -2.2f), 0.5f, 70f);
        Crate("Ящик бандитов", c + new Vector3(0f, 0f, 9f), M("Box"), "bandit", ("ammo_9", 6));
        Crate("Оружейный ящик", c + new Vector3(-4f, 0f, 9.5f), M("Box"), "bandit", ("ammo_762", 5));

        var bandit = GetMaterial("Bandit", new Color(0.3f, 0.28f, 0.25f));
        int n = 1;
        foreach (var p in new[] { new Vector3(2f, 0f, -3f), new Vector3(-5f, 0f, 1f), new Vector3(6f, 0f, 2f), new Vector3(-10f, 0f, 7f), new Vector3(13f, 0f, -1f) })
            Bandit(c + p, bandit, n++);
        Marker("Лагерь «Волков степи»", c, MapMarker.Kind.Bandits);
    }

    static void Sandbags(Transform root, Vector3 p, float yaw)
    {
        var s = PropKit.Root("Мешки с песком", p, yaw, root);
        for (int row = 0; row < 3; row++)
            for (int k = -1; k <= 1; k++)
                PropKit.Part(s, "Мешок", PrimitiveType.Capsule, new Vector3(k * 0.62f + (row % 2) * 0.3f - 0.15f, 0.17f + row * 0.27f, 0f), new Vector3(0.34f, 0.32f, 0.5f), "Sandbag",
                    new Vector3(0f, 0f, 90f), row == 0);
    }

    static void Tyres(Transform root, Vector3 p)
    {
        for (int k = 0; k < 3; k++)
            PropKit.Model(root, "Покрышка", "old_tyre", root.InverseTransformPoint(p + Vector3.up * (k * 0.25f)), 0.75f, k * 40f, k == 0);
    }

    // Армейская палатка: два ската брезента, фронтоны, растяжки.
    static void Tent(Transform root, Vector3 p, float yaw)
    {
        var t = PropKit.Root("Палатка", p, yaw, root);
        MeshKit.PrismObject("Палатка", t, Vector3.zero, new Vector3(3f, 2f, 4f), M("CarGreen"), default, true);
        PropKit.Part(t, "Вход", PrimitiveType.Cube, new Vector3(0f, 0.7f, -2.01f), new Vector3(1f, 1.4f, 0.02f), "Tire", collider: false);
        foreach (var (x, z) in new[] { (-2.2f, -2.4f), (2.2f, -2.4f), (-2.2f, 2.4f), (2.2f, 2.4f) })
        {
            Vector3 a = new Vector3(Mathf.Sign(x) * 1.2f, 0.9f, Mathf.Sign(z) * 1.9f), b = new Vector3(x, 0.05f, z);
            var rope = PropKit.Part(t, "Растяжка", PrimitiveType.Cube, (a + b) / 2f, new Vector3(0.015f, 0.015f, Vector3.Distance(a, b)), "Mattress", collider: false);
            rope.transform.localRotation = Quaternion.LookRotation(b - a);
        }
        PropKit.Model(t, "Мешок", "vintage_suitcase", new Vector3(0.7f, 0f, 2.5f), 0.6f, 20f, false);
        Crate("Вещи в палатке", p + Quaternion.Euler(0f, yaw, 0f) * new Vector3(-0.6f, 0f, 0.6f), M("Box"), "bandit");
    }

    // Блокпост на трассе: шлагбаум, бетонные блоки змейкой, гнездо из мешков, будка.
    static void Checkpoint()
    {
        Vector3 c = new Vector3(-104f, 0f, HighwayZ);
        var root = PropKit.Root("Блокпост «Волков степи»", c);
        var b = PropKit.Root("Шлагбаум", c + new Vector3(0f, 0f, -4.6f), 0f, root);
        PropKit.Part(b, "Стойка", PrimitiveType.Cube, new Vector3(0f, 0.55f, 0f), new Vector3(0.3f, 1.1f, 0.3f), "Frame");
        PropKit.Part(b, "Стрела", PrimitiveType.Cube, new Vector3(0f, 1.05f, 4.5f), new Vector3(0.1f, 0.1f, 9f), "AwningRed", collider: false);
        PropKit.Part(b, "Противовес", PrimitiveType.Cube, new Vector3(0f, 1.05f, -0.5f), new Vector3(0.25f, 0.25f, 0.6f), "Concrete", collider: false);
        foreach (var (x, z) in new[] { (5f, -2.5f), (8f, 2.5f), (11f, -2.5f) })
            PropKit.Model(root, "Бетонный блок", "concrete_road_barrier_02", new Vector3(x, 0f, z), 2f, 90f);
        for (int k = 0; k < 5; k++)
        {
            float a = (k - 2) * 25f;
            Sandbags(root, c + Quaternion.Euler(0f, a, 0f) * new Vector3(-3f, 0f, 7.5f), a);
        }
        HouseKit.Build("Будка блокпоста", Plans.Booth, c + new Vector3(-2f, 0f, 9.5f), 180f, new HouseKit.Style
        {
            outer = "OldPlanks", plinth = "OldPlanks", plinthH = 0.1f, floor = "OldPlanks", wallpapers = new[] { "OldPlanks" }, roof = "Roof",
            curtains = false, chimney = false, nalichnik = "OldPlanks", trim = "OldPlanks", seed = 61, loot = new Dictionary<char, string> { { 'L', "bandit" } },
        }, root);
        occ.Add(c + new Vector3(0f, 0f, 4f), new Vector2(16f, 16f));
        var bandit = GetMaterial("Bandit", new Color(0.3f, 0.28f, 0.25f));
        Bandit(c + new Vector3(2f, 0f, 6f), bandit, 6);
        Bandit(c + new Vector3(-3f, 0f, -7f), bandit, 7);
        Marker("Блокпост бандитов", c, MapMarker.Kind.Bandits);
    }

    // ---------------------------------------------------------------- сейнер

    // Ржавый сейнер «Арал» в солончаке: корпус с носом, рубка, мачта, трюм (план Ship).
    static void Ship()
    {
        Vector3 c = new Vector3(-78f, 0f, -104f);
        var root = PropKit.Root("Сейнер «Арал»", c, 15f);
        var hull = HouseKit.Build("Трюм", Plans.Ship, c, 15f, new HouseKit.Style
        {
            outer = "RustShip", plinth = "RustShip", plinthH = 1.1f, floor = "RustShip", kitchenFloor = "RustShip", wallpapers = new[] { "RustShip" },
            roof = "RustShip", flatRoof = true, curtains = false, chimney = false, nalichnik = "RustShip", trim = "Rust", seed = 71,
        }, root);
        float L = hull.size.x, W = hull.size.y;
        // Корпус чуть шире трюма, нос — призма, борт наклонён: судно завалилось в соль.
        PropKit.Part(root, "Борт", PrimitiveType.Cube, new Vector3(0f, 0.7f, W / 2f + 0.4f), new Vector3(L + 0.4f, 1.6f, 0.2f), "RustShip");
        PropKit.Part(root, "Борт", PrimitiveType.Cube, new Vector3(0f, 0.7f, -W / 2f - 0.4f), new Vector3(L + 0.4f, 1.6f, 0.2f), "RustShip");
        MeshKit.PrismObject("Нос", root, new Vector3(L / 2f + 0.2f, 0.8f, 0f), new Vector3(W + 1f, 5f, 1.6f), M("RustShip"), Quaternion.LookRotation(Vector3.up, Vector3.right).eulerAngles, true);
        PropKit.Part(root, "Корма", PrimitiveType.Cube, new Vector3(-L / 2f - 0.4f, 0.8f, 0f), new Vector3(0.3f, 1.8f, W + 1f), "RustShip");
        PropKit.Part(root, "Рубка", PrimitiveType.Cube, new Vector3(-L / 2f + 2f, 4.3f, 0f), new Vector3(3f, 2.2f, 3.4f), "RustShip", collider: false);
        for (int k = 0; k < 3; k++)
            PropKit.Part(root, "Иллюминатор", PrimitiveType.Cylinder, new Vector3(-L / 2f + 3.52f, 4.4f, -1f + k), new Vector3(0.35f, 0.02f, 0.35f), "Glass", new Vector3(0f, 0f, 90f), false);
        PropKit.Part(root, "Мачта", PrimitiveType.Cylinder, new Vector3(L / 4f, 5f, 0f), new Vector3(0.25f, 3f, 0.25f), "Rust", collider: false);
        PropKit.Part(root, "Рея", PrimitiveType.Cube, new Vector3(L / 4f, 7f, 0f), new Vector3(0.12f, 0.12f, 3.4f), "Rust", collider: false);
        PropKit.Part(root, "Надпись «Арал»", PrimitiveType.Cube, new Vector3(L / 2f - 1f, 1.1f, -W / 2f - 0.52f), new Vector3(2.4f, 0.4f, 0.02f), "Frame", collider: false);
        root.rotation = Quaternion.Euler(0f, 15f, 4f);
        occ.Add(c, new Vector2(L + 8f, W + 4f), 15f);
        Marker("Сейнер «Арал»", c, MapMarker.Kind.Place);
        greySpots.Add(c + new Vector3(6f, 0f, -5f));
    }

    // ---------------------------------------------------------------- степь

    static void SteppeWells()
    {
        foreach (var p in new[] { new Vector3(-108f, 0f, 58f), new Vector3(78f, 0f, -100f), new Vector3(-26f, 0f, -52f) })
        {
            GameScenesBuilder.BuildWell(p, M("Concrete"), M("Box"));
            PropKit.Model(PropKit.Root("Корыто", p + new Vector3(1.6f, 0f, 0f)), "Корыто", "concrete_road_barrier_02", Vector3.zero, 1.4f, 90f);
            occ.Add(p, new Vector2(5f, 5f));
            Marker("Кудук", p, MapMarker.Kind.Water);
        }
    }

    // ЛЭП вдоль трассы с южной стороны (за обочиной) и ответвление к «Заре» вдоль дороги,
    // фонари по улице Ленина. Столбы не встают на дороги: Occupancy.
    static void Utilities()
    {
        var root = new GameObject("ЛЭП и фонари").transform;
        PowerLine(root, new Vector3(-Half + 4f, 0f, HighwayZ - 8f), new Vector3(Half - 4f, 0f, HighwayZ - 8f), 28f);
        PowerLine(root, new Vector3(64.2f, 0f, HighwayZ - 8f), new Vector3(64.2f, 0f, 26f), 26f);
        for (float z = HighwayZ + 10f; z < 102f; z += 20f)
            foreach (float side in new[] { -4.6f, 4.6f })
            {
                var p = new Vector3(LeninX + side, 0f, z);
                if (Mathf.Abs(z - SadovayaZ) < 6f || Mathf.Abs(z - MiraZ) < 6f)
                    continue;
                StreetLamp(root, p, side > 0f ? -90f : 90f);
                occ.Add(p, new Vector2(0.6f, 0.6f));
                // Тополя аллеей между фонарями, как на улицах южных посёлков.
                var tp = new Vector3(LeninX + side * 1.15f, 0f, z + 10f);
                if (Mathf.Abs(tp.z - SadovayaZ) > 6f && Mathf.Abs(tp.z - MiraZ) > 6f && tp.z < 100f)
                    PropKit.Tree(new Vector3(LeninX + side * 5.2f, 0f, z + 10f), Rand(0.85f, 1.05f), rnd, "tree_topol").SetParent(root, true);
            }
    }

    // Уличный фонарь: бетонная опора, кронштейн над улицей, плафон («кобра»).
    static void StreetLamp(Transform root, Vector3 p, float yaw)
    {
        var lamp = PropKit.Root("Фонарь", p, yaw, root);
        PropKit.Part(lamp, "Опора", PrimitiveType.Cube, new Vector3(0f, 3f, 0f), new Vector3(0.2f, 6f, 0.2f), "Concrete");
        PropKit.Part(lamp, "Кронштейн", PrimitiveType.Cylinder, new Vector3(0f, 6.05f, 0.7f), new Vector3(0.06f, 0.75f, 0.06f), "Metal", new Vector3(80f, 0f, 0f), false);
        PropKit.Part(lamp, "Плафон", PrimitiveType.Cube, new Vector3(0f, 6.15f, 1.45f), new Vector3(0.28f, 0.14f, 0.55f), "Metal", new Vector3(-8f, 0f, 0f), false);
        PropKit.Part(lamp, "Стекло плафона", PrimitiveType.Cube, new Vector3(0f, 6.07f, 1.48f), new Vector3(0.22f, 0.03f, 0.42f), "Lamp", new Vector3(-8f, 0f, 0f), false);
    }

    static void PowerLine(Transform root, Vector3 from, Vector3 to, float spacing)
    {
        var line = PropKit.Root("ЛЭП", Vector3.zero, 0f, root);
        float length = Vector3.Distance(from, to);
        Vector3 dir = (to - from).normalized;
        Vector3 right = Vector3.Cross(Vector3.up, dir);
        var poles = new List<Vector3>();
        for (float t = 0f; t <= length; t += spacing)
        {
            Vector3 p = from + dir * t;
            // Сдвигаем столб, пока не найдём свободное место у дороги.
            for (int k = 0; k < 6 && !occ.Free(p, 0.6f); k++)
                p += dir * 2.5f;
            if (!occ.Free(p, 0.6f))
                continue;
            poles.Add(p);
        }
        Vector3 prev = default;
        for (int i = 0; i < poles.Count; i++)
        {
            Vector3 p = poles[i];
            var pole = PropKit.Root("Столб", p, Quaternion.LookRotation(dir).eulerAngles.y, line);
            PropKit.Part(pole, "Столб", PrimitiveType.Cylinder, new Vector3(0f, 3.8f, 0f), new Vector3(0.24f, 3.8f, 0.24f), "Sleeper");
            PropKit.Part(pole, "Приставка", PrimitiveType.Cube, new Vector3(0.2f, 0.9f, 0f), new Vector3(0.2f, 1.8f, 0.2f), "Concrete", collider: false);
            PropKit.Part(pole, "Траверса", PrimitiveType.Cube, new Vector3(0f, 7f, 0f), new Vector3(1.8f, 0.1f, 0.1f), "Sleeper", collider: false);
            foreach (float x in new[] { -0.8f, 0f, 0.8f })
                PropKit.Part(pole, "Изолятор", PrimitiveType.Cylinder, new Vector3(x, 7.12f, 0f), new Vector3(0.07f, 0.06f, 0.07f), "Glass", collider: false);
            occ.Add(p, new Vector2(0.8f, 0.8f));
            if (i > 0)
                foreach (float x in new[] { -0.8f, 0f, 0.8f })
                    Wire(line, prev + right * x + Vector3.up * 7.15f, p + right * x + Vector3.up * 7.15f);
            prev = p;
        }
    }

    // Провод с провисом: три отрезка.
    static void Wire(Transform root, Vector3 a, Vector3 b)
    {
        Vector3 mid = (a + b) / 2f - Vector3.up * 0.6f;
        foreach (var (p, q) in new[] { (a, Vector3.Lerp(a, mid, 0.5f) - Vector3.up * 0.15f), (Vector3.Lerp(a, mid, 0.5f) - Vector3.up * 0.15f, Vector3.Lerp(mid, b, 0.5f) - Vector3.up * 0.15f), (Vector3.Lerp(mid, b, 0.5f) - Vector3.up * 0.15f, b) })
        {
            var w = GameObject.CreatePrimitive(PrimitiveType.Cube);
            w.name = "Провод";
            Object.DestroyImmediate(w.GetComponent<Collider>());
            w.transform.SetParent(root, false);
            w.transform.position = (p + q) / 2f;
            w.transform.rotation = Quaternion.LookRotation(q - p);
            w.transform.localScale = new Vector3(0.025f, 0.025f, Vector3.Distance(p, q));
            w.GetComponent<Renderer>().sharedMaterial = M("Tire");
            PropKit.NoShadows(w);
        }
    }

    static void Wrecks()
    {
        // Брошенные машины на трассе (у обочины, а не поперёк полос) и на улицах.
        PropKit.CarWreck("Москвич", new Vector3(-30f, 0f, HighwayZ + 2.2f), 88f, "CarBlue");
        Crate("Багажник «Москвича»", new Vector3(-32.6f, 0f, HighwayZ + 2.2f), M("Box"), "trunk", ("scrap", 1));
        PropKit.CarWreck("УАЗ", new Vector3(30f, 0f, HighwayZ - 2.4f), 95f, "CarGreen");
        Crate("Ящик у УАЗа", new Vector3(32.8f, 0f, HighwayZ - 3.5f), M("Box"), "trunk", ("water_clean", 1));
        PropKit.CoveredCar("Жигули под брезентом", new Vector3(-60f, 0f, MiraZ - 2f), 92f);
        PropKit.CarWreck("Перевёрнутый «Москвич»", new Vector3(85f, 0f, HighwayZ + 2f), 200f, "CarBlue").rotation = Quaternion.Euler(0f, 200f, 175f);
        foreach (var p in new[] { new Vector3(-30f, 0f, HighwayZ + 2.2f), new Vector3(30f, 0f, HighwayZ - 2.4f), new Vector3(-60f, 0f, MiraZ - 2f), new Vector3(85f, 0f, HighwayZ + 2f) })
            occ.Add(p, new Vector2(4f, 6f));
        Pickup(ItemId.Scrap, new Vector3(86f, 0f, HighwayZ + 5f), M("Metal"));
    }

    static void Nature()
    {
        var root = new GameObject("Степь").transform;
        int placed = 0;
        int stumps = 0;
        for (int i = 0; i < 2600 && placed < 190; i++)
        {
            var p = new Vector3(Rand(-Half + 4f, Half - 4f), 0f, Rand(-Half + 4f, Half - 4f));
            if (!occ.Free(p, 1.2f))
                continue;
            p = land.OnGround(p);
            placed++;
            double r = rnd.NextDouble();
            if (r < 0.32) PropKit.Saxaul(p, rnd).SetParent(root, true);
            else if (r < 0.42) PropKit.Tree(p, Rand(0.8f, 1.2f), rnd).SetParent(root, true);
            else if (r < 0.62) PropKit.Model(root, "Камень", "stone", p, Rand(0.3f, 0.9f), Rand(0f, 360f), r < 0.5);
            else if (r < 0.72) PropKit.Model(root, "Сухие ветки", "dead_quiver_branch_01", p, Rand(1f, 2f), Rand(0f, 360f), false);
            else if (r < 0.8 && stumps++ < 8) PropKit.Model(root, "Пень", "tree_stump_02", p, Rand(0.6f, 1f), Rand(0f, 360f));
            else if (r < 0.8) PropKit.Model(root, "Камень", "stone", p, Rand(0.3f, 0.7f), Rand(0f, 360f), false);
            else PropKit.Model(root, "Куст", "shrub_03", p, Rand(0.8f, 1.6f), Rand(0f, 360f), false);
            occ.Add(p, new Vector2(1f, 1f));
        }
        // Основная трава — детали Terrain; здесь только кочки покрупнее, редко.
        for (int i = 0; i < 40; i++)
        {
            var p = new Vector3(Rand(-Half + 4f, Half - 4f), 0f, Rand(-Half + 4f, Half - 4f));
            if (occ.Free(p, 0.5f))
                PropKit.GrassPatch(land.OnGround(p), rnd);
        }
    }

    // ---------------------------------------------------------------- враги и метки

    static void Enemies()
    {
        var grey = M("Grey");
        // Ещё несколько бродят по степи между объектами.
        for (int k = 0; k < 6; k++)
        {
            var p = new Vector3(Rand(-100f, 100f), 0f, Rand(-110f, -20f));
            if (occ.Free(p, 1f)) greySpots.Add(p);
        }
        int n = 1;
        foreach (var p in greySpots)
            Grey(p, grey, n++);
    }

    static MapMarker Marker(string label, Vector3 pos, MapMarker.Kind kind, bool known = false)
    {
        var m = new GameObject("Метка: " + label).AddComponent<MapMarker>();
        m.transform.position = pos;
        SetString(m, "label", label);
        Set(m, "kind", p => p.enumValueIndex = (int)kind);
        SetBool(m, "known", known);
        return m;
    }

    // ---------------------------------------------------------------- заборы

    // Штакетник: столбики через 2 м, две жерди и плоскость реек с вырезом по альфе.
    static void Picket(Transform parent, Vector3 from, Vector3 to, params (float from, float to)[] gaps)
    {
        float length = Vector3.Distance(from, to);
        Vector3 dir = (to - from).normalized;
        var mat = TextureKit.Picket(new Color(0.62f, 0.52f, 0.4f));
        int sections = Mathf.CeilToInt(length / 2f);
        for (int i = 0; i < sections; i++)
        {
            float t0 = i * 2f, t1 = Mathf.Min(length, t0 + 2f);
            bool inGap = false;
            foreach (var g in gaps)
                if (t1 > g.from && t0 < g.to) inGap = true;
            if (inGap || t1 - t0 < 0.05f) continue;
            Vector3 a = from + dir * t0, b = from + dir * t1;
            var seg = PropKit.Root("Штакетник", (a + b) / 2f, Quaternion.LookRotation(dir).eulerAngles.y, parent);
            PropKit.Part(seg, "Столбик", PrimitiveType.Cube, new Vector3(0f, 0.7f, -(t1 - t0) / 2f), new Vector3(0.1f, 1.4f, 0.1f), "Sleeper");
            PropKit.Part(seg, "Жердь", PrimitiveType.Cube, new Vector3(0.05f, 1.05f, 0f), new Vector3(0.04f, 0.08f, t1 - t0), "OldPlanks", collider: false);
            PropKit.Part(seg, "Жердь", PrimitiveType.Cube, new Vector3(0.05f, 0.35f, 0f), new Vector3(0.04f, 0.08f, t1 - t0), "OldPlanks", collider: false);
            var slats = GameObject.CreatePrimitive(PrimitiveType.Quad);
            slats.name = "Рейки";
            Object.DestroyImmediate(slats.GetComponent<Collider>());
            slats.transform.SetParent(seg, false);
            slats.transform.localPosition = new Vector3(0.08f, 0.65f, 0f);
            slats.transform.localRotation = Quaternion.Euler(0f, 90f, 0f);
            slats.transform.localScale = new Vector3(t1 - t0, 1.3f, 1f);
            slats.GetComponent<Renderer>().sharedMaterial = mat;
            // Одна коробка-коллайдер на секцию: забор не перелезть.
            var box = seg.gameObject.AddComponent<BoxCollider>();
            box.center = new Vector3(0.05f, 0.65f, 0f);
            box.size = new Vector3(0.12f, 1.3f, t1 - t0);
        }
    }

    static void ChainFence(Transform parent, Vector3 from, Vector3 to, float height)
    {
        float length = Vector3.Distance(from, to);
        Vector3 dir = (to - from).normalized;
        var mat = TextureKit.Chainlink();
        int sections = Mathf.CeilToInt(length / 3f);
        for (int i = 0; i < sections; i++)
        {
            float t0 = i * 3f, t1 = Mathf.Min(length, t0 + 3f);
            Vector3 a = from + dir * t0, b = from + dir * t1;
            var seg = PropKit.Root("Сетка", (a + b) / 2f, Quaternion.LookRotation(dir).eulerAngles.y, parent);
            PropKit.Part(seg, "Столб", PrimitiveType.Cylinder, new Vector3(0f, height / 2f, -(t1 - t0) / 2f), new Vector3(0.08f, height / 2f, 0.08f), "Metal");
            var mesh = GameObject.CreatePrimitive(PrimitiveType.Quad);
            mesh.name = "Рабица";
            Object.DestroyImmediate(mesh.GetComponent<Collider>());
            mesh.transform.SetParent(seg, false);
            mesh.transform.localPosition = new Vector3(0f, height / 2f, 0f);
            mesh.transform.localRotation = Quaternion.Euler(0f, 90f, 0f);
            mesh.transform.localScale = new Vector3(t1 - t0, height, 1f);
            mesh.GetComponent<Renderer>().sharedMaterial = mat;
            var box = seg.gameObject.AddComponent<BoxCollider>();
            box.center = new Vector3(0f, height / 2f, 0f);
            box.size = new Vector3(0.1f, height, t1 - t0);
        }
    }

    static void ChainFenceRect(Transform parent, Vector3 center, Vector2 size, float height, bool gapWest = false, bool gapNorth = false)
    {
        float hx = size.x / 2f, hz = size.y / 2f;
        Vector3 c = center;
        ChainFence(parent, c + new Vector3(-hx, 0f, -hz), c + new Vector3(hx, 0f, -hz), height);
        if (gapNorth)
        {
            ChainFence(parent, c + new Vector3(-hx, 0f, hz), c + new Vector3(-1.5f, 0f, hz), height);
            ChainFence(parent, c + new Vector3(1.5f, 0f, hz), c + new Vector3(hx, 0f, hz), height);
        }
        else
            ChainFence(parent, c + new Vector3(-hx, 0f, hz), c + new Vector3(hx, 0f, hz), height);
        if (gapWest)
        {
            ChainFence(parent, c + new Vector3(-hx, 0f, -hz), c + new Vector3(-hx, 0f, -1.5f), height);
            ChainFence(parent, c + new Vector3(-hx, 0f, 1.5f), c + new Vector3(-hx, 0f, hz), height);
        }
        else
            ChainFence(parent, c + new Vector3(-hx, 0f, -hz), c + new Vector3(-hx, 0f, hz), height);
        ChainFence(parent, c + new Vector3(hx, 0f, -hz), c + new Vector3(hx, 0f, hz), height);
    }

    // Центр реки: с севера на юг, слегка петляет.
    static float RiverX(float z) => ArykX + 5f * Mathf.Sin(z / 25f);

    // Река вместо бетонного арыка: русло с пологими берегами (глубина 1,1 м, вода по колено
    // и выше, перейти можно вброд, вдвое медленнее), вода с течением, камыш по урезу, тополя
    // по берегам, деревянный мост у «Зари» и бетонный мост на трассе.
    static void River()
    {
        var root = new GameObject("Река").transform;
        System.Func<float, Vector2> path = t => { float z = -Half - 15f + t * (Half * 2f + 30f); return new Vector2(RiverX(z), z); };
        land.Carve(path, 160, 1.1f, 3f, 4f);
        land.PaintAlong(path, 160, 9f, VillageTerrain.Layer.Sand, 3f);
        for (float z = -Half; z < Half; z += 6f)
        {
            var a = new Vector3(RiverX(z), 0f, z);
            var b = new Vector3(RiverX(z + 6f), 0f, z + 6f);
            occ.Road(a, b, 14f);
            land.NoGrass(a, 5f);
        }

        // Вода: лента вдоль русла на высоте −0,35 м, края уходят под берег.
        var water = new GameObject("Вода");
        water.transform.SetParent(root, false);
        var mesh = new Mesh { name = "Река" };
        var verts = new List<Vector3>();
        var uvs = new List<Vector2>();
        var tris = new List<int>();
        const float halfWidth = 5.8f, level = -0.35f;
        int n = 0;
        for (float z = -Half - 15f; z <= Half + 15f; z += 2f, n++)
        {
            float dx = (RiverX(z + 0.5f) - RiverX(z - 0.5f));
            var side = new Vector3(1f, 0f, -dx).normalized * halfWidth;
            var c = new Vector3(RiverX(z), level, z);
            verts.Add(c - side); verts.Add(c + side);
            uvs.Add(new Vector2(0f, z / 12f)); uvs.Add(new Vector2(1f, z / 12f));
            if (n > 0)
            {
                int i = verts.Count - 4;
                tris.AddRange(new[] { i, i + 2, i + 1, i + 1, i + 2, i + 3 });
            }
        }
        mesh.SetVertices(verts);
        mesh.SetUVs(0, uvs);
        mesh.SetTriangles(tris, 0);
        mesh.RecalculateNormals();
        mesh.RecalculateTangents();
        mesh.RecalculateBounds();
        MeshKit.EnsureFolder("Assets/Art/Generated");
        AssetDatabase.DeleteAsset("Assets/Art/Generated/River.asset");
        AssetDatabase.CreateAsset(mesh, "Assets/Art/Generated/River.asset");
        water.AddComponent<MeshFilter>().sharedMesh = mesh;
        var wr = water.AddComponent<MeshRenderer>();
        wr.sharedMaterial = TextureKit.Water();
        wr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        water.AddComponent<WaterFlow>();

        // Камыш по урезу воды и тополя по берегам.
        for (float z = -Half + 2f; z < Half - 2f; z += Rand(2.5f, 4.5f))
            foreach (float side in new[] { -1f, 1f })
            {
                if (Mathf.Abs(z - HighwayZ) < 9f || Mathf.Abs(z - 66f) < 4f) continue;
                if (rnd.NextDouble() < 0.35) continue;
                var p = new Vector3(RiverX(z) + side * Rand(4.3f, 5.6f), 0f, z + Rand(-1f, 1f));
                PropKit.NoShadows(PropKit.Model(root, "Камыш", "reeds", land.OnGround(p) - Vector3.up * 0.05f, Rand(1.6f, 2.3f), Rand(0f, 360f), false));
            }
        for (float z = -Half + 6f; z < Half - 4f; z += 10f)
            foreach (float side in new[] { -1f, 1f })
            {
                var p = new Vector3(RiverX(z) + side * Rand(8f, 9.5f), 0f, z + Rand(-2f, 2f));
                if (Mathf.Abs(z - HighwayZ) < 10f || rnd.NextDouble() < 0.3 || !FreeOfBuildings(p)) continue;
                PropKit.Tree(land.OnGround(p), Rand(0.9f, 1.15f), rnd, rnd.NextDouble() < 0.6 ? "tree_topol" : "tree_karagach_a").SetParent(root, true);
            }

        // Деревянный мост у «Зари»: поперёк реки, ходить можно по самому настилу (MeshCollider).
        var footbridge = PropKit.Root("Мост", new Vector3(RiverX(66f), -0.45f, 66f), 0f, root);
        var model = PropKit.Model(footbridge, "Мост", "footbridge", Vector3.zero, 13.5f, 0f, false);
        if (model != null)
            foreach (var f in model.GetComponentsInChildren<MeshFilter>())
                f.gameObject.AddComponent<MeshCollider>().sharedMesh = f.sharedMesh;
        land.PaintRoad(new Vector3(RiverX(66f) - 10f, 0f, 66f), new Vector3(RiverX(66f) + 10f, 0f, 66f), 2.5f, VillageTerrain.Layer.Dirt);
        HighwayBridge(root, RiverX(HighwayZ));

        Marker("Река", new Vector3(RiverX(30f), 0f, 30f), MapMarker.Kind.Water);
    }

    // Бетонный мост на трассе: плита пролёта, балки, опоры в русле, парапеты с перилами.
    static void HighwayBridge(Transform parent, float x)
    {
        var b = PropKit.Root("Мост на трассе", new Vector3(x, 0f, HighwayZ), 0f, parent);
        PropKit.Part(b, "Пролёт", PrimitiveType.Cube, new Vector3(0f, -0.2f, 0f), new Vector3(18f, 0.4f, 11f), "Concrete");
        foreach (float z in new[] { -3f, 0f, 3f })
            PropKit.Part(b, "Балка", PrimitiveType.Cube, new Vector3(0f, -0.65f, z), new Vector3(18f, 0.5f, 0.6f), "Concrete", collider: false);
        foreach (float px in new[] { -4.5f, 4.5f })
            PropKit.Part(b, "Опора", PrimitiveType.Cube, new Vector3(px, -0.9f, 0f), new Vector3(0.8f, 1.2f, 9f), "Concrete", collider: false);
        foreach (float side in new[] { -5.3f, 5.3f })
        {
            PropKit.Part(b, "Парапет", PrimitiveType.Cube, new Vector3(0f, 0.3f, side), new Vector3(18f, 0.6f, 0.3f), "Concrete");
            PropKit.Part(b, "Перила", PrimitiveType.Cube, new Vector3(0f, 0.95f, side), new Vector3(18f, 0.06f, 0.06f), "Rust", collider: false);
            for (float px = -8.5f; px <= 8.6f; px += 1.7f)
                PropKit.Part(b, "Стойка перил", PrimitiveType.Cube, new Vector3(px, 0.75f, side), new Vector3(0.05f, 0.4f, 0.05f), "Rust", collider: false);
        }
    }

    static bool FreeOfBuildings(Vector3 p) => occ.Free(p, 1f) || Mathf.Abs(p.x - ArykX) < 20f;
}
