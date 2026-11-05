using System.Collections.Generic;
using UnityEditor;
using UnityEngine;
using static SceneBuildKit;

// Здания, в которые можно зайти, по текстовым планам, как stamp() в старой игре.
// Клетка плана 1,2 × 1,2 м. Строка 0 — задняя (северная в осях дома) стена, последняя — фасад.
//   '#' стена   'w' окно   'd' дверь   'D' гермодверь   '.' пол   ' ' снаружи
//   'b' кровать (над ней ковёр)   'c' шкаф   'u' тумбочка   'f' холодильник ЗиЛ   'k' электроплита
//   'K' кухонный шкаф   'n' мойка   't' стол со стульями   'C' стул   'B' скамья   'q' табурет
//   's' книжная полка   'x' ящик   'S' сейф   'm' аптечка на стене   'l' лабораторный стол
//   'h' стеллаж с товаром   'Q' прилавок   'L' железный шкафчик   'W' верстак   'p' шкаф насосной
//   'r' бочка   'T' телевизор на тумбе   'o' печь   'a' диван   'A' кресло   'e' письменный стол
//   'v' комод   'R' ковёр на полу   'P' сцена (помост)   '1'..'9' метки (места жителей)
// Комнаты находятся заливкой: кухня (есть k, f, K или n) получает кафель, остальные обои.
// Стены строятся по линиям через центры клеток, каждая стена из двух половин толщины:
// у каждой стороны свой материал (обои комнаты, кафель кухни, штукатурка или кирпич снаружи).
public static class HouseKit
{
    public const float Cell = 1.2f;
    public const float WallH = 2.9f;
    public const float T = 0.22f;
    public const float FloorY = 0.12f;
    const float SillH = 0.85f;
    const float WindowTop = 2.1f;
    const float DoorTop = 2.15f;

    public class Style
    {
        public string outer = "Wall";
        public string plinth = "Concrete";
        public float plinthH = 0.5f;
        public string trim = "Frame";
        public string nalichnik = "PaintedWood";
        public string roof = "Roof";
        public string gable = "OldPlanks";
        public bool flatRoof;
        // Без крыши: бункер под землёй, сверху только камера.
        public bool noRoof;
        public int floors = 1;
        public string door = "DarkWood";
        public string floor = "FloorWood";
        public string kitchenFloor = "Linoleum";
        public string[] wallpapers = { "Wallpaper", "WallpaperBlue", "WallpaperGreen", "WallpaperRose", "WallpaperYellow" };
        public string kitchenWall = "WallTiles";
        public bool curtains = true;
        public bool chimney = true;
        public int seed;
        // Таблицы добычи по символу мебели вместо стандартных (например, 'x' → "bandit").
        public Dictionary<char, string> loot = new();
        // Имена контейнеров вместо стандартных.
        public Dictionary<char, string> names = new();
        // Обязательное содержимое контейнеров по символу (первый такой контейнер в доме).
        public Dictionary<char, (string item, int amount)[]> contents = new();
        public bool lockedFront;
    }

    public class Result
    {
        public Transform root;
        public Building building;
        public readonly Dictionary<char, List<Vector3>> marks = new();
        public readonly List<SearchContainer> containers = new();
        public readonly List<Door> doors = new();
        public readonly Dictionary<Vector2Int, Door> doorAt = new();
        public Vector3 frontDoor;
        public Vector2 size;
    }

    class Room
    {
        public bool kitchen, bedroom;
        public string wall, floor;
    }

    class Ctx
    {
        public string[] plan;
        public int R, C;
        public Transform root;
        public Style st;
        public int[,] room;
        public readonly List<Room> rooms = new();
        public readonly List<Renderer> walls = new(), roof = new(), upper = new();
        public Result res;
        public System.Random rnd;
        public readonly HashSet<char> filled = new();
    }

    static readonly string WallChars = "#wdD";

    // ---------------------------------------------------------------- вход

    public static Result Build(string name, string[] plan, Vector3 position, float yaw, Style style, Transform parent = null)
    {
        var ctx = new Ctx
        {
            plan = plan,
            R = plan.Length,
            C = plan[0].Length,
            st = style,
            rnd = new System.Random(style.seed + StableHash(name) + (int)(position.x * 13f + position.z * 7f)),
            res = new Result(),
        };
        foreach (var row in plan)
            if (row.Length != ctx.C)
                throw new System.ArgumentException($"План «{name}»: строки разной длины");
        ctx.root = PropKit.Root(name, position, yaw, parent);
        ctx.res.root = ctx.root;
        ctx.res.size = new Vector2((ctx.C - 1) * Cell + T, (ctx.R - 1) * Cell + T);

        FindRooms(ctx);
        BuildFloors(ctx);
        BuildWallLines(ctx);
        BuildRoof(ctx);
        BuildFurniture(ctx);

        var building = ctx.root.gameObject.AddComponent<Building>();
        Set(building, "center", p => p.vector3Value = Vector3.zero);
        Set(building, "size", p => p.vector3Value = new Vector3(ctx.res.size.x, FloorY + WallH * ctx.st.floors, ctx.res.size.y));
        SetRenderers(building, "roof", ctx.roof);
        SetRenderers(building, "walls", ctx.walls);
        SetRenderers(building, "upper", ctx.upper);
        ctx.res.building = building;
        return ctx.res;
    }

    // string.GetHashCode меняется от запуска к запуску, а дом должен пересобираться тем же.
    static int StableHash(string s)
    {
        int h = 17;
        foreach (char ch in s) h = h * 31 + ch;
        return h;
    }

    static void SetRenderers(Object target, string field, List<Renderer> list) => Set(target, field, p =>
    {
        p.arraySize = list.Count;
        for (int i = 0; i < list.Count; i++)
            p.GetArrayElementAtIndex(i).objectReferenceValue = list[i];
    });

    // ---------------------------------------------------------------- клетки

    static char At(Ctx c, int i, int j) => i < 0 || j < 0 || i >= c.C || j >= c.R ? ' ' : c.plan[j][i];
    static bool IsWall(Ctx c, int i, int j) => WallChars.IndexOf(At(c, i, j)) >= 0;
    static bool IsInside(Ctx c, int i, int j) { char ch = At(c, i, j); return ch != ' ' && WallChars.IndexOf(ch) < 0; }
    static float X(Ctx c, int i) => (i - (c.C - 1) / 2f) * Cell;
    static float Z(Ctx c, int j) => ((c.R - 1) / 2f - j) * Cell;
    static Vector3 P(Ctx c, int i, int j, float y = 0f) => new(X(c, i), y, Z(c, j));
    static Material M(string name) => PropKit.M(name);

    static void FindRooms(Ctx c)
    {
        c.room = new int[c.C, c.R];
        for (int i = 0; i < c.C; i++)
            for (int j = 0; j < c.R; j++)
                c.room[i, j] = -1;
        int wallpaper = c.rnd.Next(c.st.wallpapers.Length);
        for (int j = 0; j < c.R; j++)
            for (int i = 0; i < c.C; i++)
            {
                if (!IsInside(c, i, j) || c.room[i, j] >= 0)
                    continue;
                int id = c.rooms.Count;
                var room = new Room();
                c.rooms.Add(room);
                var stack = new Stack<(int, int)>();
                stack.Push((i, j));
                c.room[i, j] = id;
                while (stack.Count > 0)
                {
                    var (x, y) = stack.Pop();
                    char ch = At(c, x, y);
                    if ("kfKn".IndexOf(ch) >= 0) room.kitchen = true;
                    if (ch == 'b') room.bedroom = true;
                    foreach (var (dx, dy) in new[] { (1, 0), (-1, 0), (0, 1), (0, -1) })
                    {
                        int nx = x + dx, ny = y + dy;
                        if (IsInside(c, nx, ny) && c.room[nx, ny] < 0)
                        {
                            c.room[nx, ny] = id;
                            stack.Push((nx, ny));
                        }
                    }
                }
                room.wall = room.kitchen ? c.st.kitchenWall : c.st.wallpapers[(wallpaper + id) % c.st.wallpapers.Length];
                room.floor = room.kitchen ? c.st.kitchenFloor : c.st.floor;
            }
    }

    // Материал стороны стены, которая смотрит в клетку (i, j): комната или улица.
    static string SideMaterial(Ctx c, int i, int j, out bool outside)
    {
        outside = !IsInside(c, i, j);
        if (outside)
            return c.st.outer;
        return c.rooms[c.room[i, j]].wall;
    }

    // ---------------------------------------------------------------- пол

    static void BuildFloors(Ctx c)
    {
        var floors = PropKit.Root("Пол", Vector3.zero, 0f, c.root);
        floors.localPosition = Vector3.zero;
        floors.localRotation = Quaternion.identity;
        for (int j = 0; j < c.R; j++)
        {
            int i = 0;
            while (i < c.C)
            {
                if (!IsInside(c, i, j) && !IsDoor(c, i, j)) { i++; continue; }
                int start = i;
                int roomId = IsInside(c, i, j) ? c.room[i, j] : -2;
                while (i < c.C && (IsInside(c, i, j) ? c.room[i, j] : IsDoor(c, i, j) ? -2 : -3) == roomId)
                    i++;
                string mat = roomId >= 0 ? c.rooms[roomId].floor : c.st.floor;
                float x0 = X(c, start) - Cell / 2f, x1 = X(c, i - 1) + Cell / 2f;
                Box(floors, "Пол", new Vector3((x0 + x1) / 2f, FloorY / 2f, Z(c, j)), new Vector3(x1 - x0, FloorY, Cell), mat, true);
            }
        }
    }

    static bool IsDoor(Ctx c, int i, int j) => At(c, i, j) is 'd' or 'D';

    // ---------------------------------------------------------------- стены

    struct Span { public float a, b; public int cell; }

    static void BuildWallLines(Ctx c)
    {
        var walls = PropKit.Root("Стены", Vector3.zero, 0f, c.root);
        walls.localPosition = Vector3.zero;
        walls.localRotation = Quaternion.identity;
        float top = FloorY + WallH;

        // Горизонтальные линии (вдоль X) по строкам и вертикальные (вдоль Z) по столбцам.
        for (int pass = 0; pass < 2; pass++)
        {
            bool horizontal = pass == 0;
            int lines = horizontal ? c.R : c.C;
            int cells = horizontal ? c.C : c.R;
            for (int line = 0; line < lines; line++)
            {
                var spans = new List<Span>();
                for (int k = 0; k < cells; k++)
                {
                    int i = horizontal ? k : line, j = horizontal ? line : k;
                    if (!IsWall(c, i, j))
                        continue;
                    bool prev = horizontal ? IsWall(c, i - 1, j) : IsWall(c, i, j - 1);
                    bool next = horizontal ? IsWall(c, i + 1, j) : IsWall(c, i, j + 1);
                    bool crossA = horizontal ? IsWall(c, i, j - 1) : IsWall(c, i - 1, j);
                    bool crossB = horizontal ? IsWall(c, i, j + 1) : IsWall(c, i + 1, j);
                    char ch = At(c, i, j);
                    float center = Along(c, horizontal, k);
                    if (ch != '#' && prev && next)
                    {
                        // Проём в этой линии.
                        if (ch == 'w') WindowAt(c, walls, horizontal, i, j);
                        else DoorAt(c, walls, horizontal, i, j, ch == 'D');
                        continue;
                    }
                    if (ch != '#')
                        continue;
                    // Вдоль вертикальной линии номер строки растёт к −Z: предыдущая клетка выше по Z.
                    float toPrev = horizontal ? -1f : 1f;
                    if (prev) spans.Add(new Span { a = Mathf.Min(center, center + toPrev * Cell / 2f), b = Mathf.Max(center, center + toPrev * Cell / 2f), cell = k });
                    if (next) spans.Add(new Span { a = Mathf.Min(center, center - toPrev * Cell / 2f), b = Mathf.Max(center, center - toPrev * Cell / 2f), cell = k });
                    // Столб в углу и на конце стены, чтобы стыки не светились.
                    if (!prev && !next && !(crossA || crossB) && horizontal)
                        spans.Add(new Span { a = center - T / 2f, b = center + T / 2f, cell = k });
                }
                // Склеиваем соседние куски, но не длиннее двух клеток: так стены срезаются
                // камерой по частям, а не целиком.
                spans.Sort((x, y) => x.a.CompareTo(y.a));
                int s = 0;
                while (s < spans.Count)
                {
                    float a = spans[s].a, b = spans[s].b;
                    int first = spans[s].cell, last = first;
                    s++;
                    while (s < spans.Count && Mathf.Abs(spans[s].a - b) < 0.01f && b - a < Cell * 2f - 0.01f)
                    {
                        b = spans[s].b;
                        last = spans[s].cell;
                        s++;
                    }
                    // Конец стены в центре клетки (угол, тупик) — удлиняем на полтолщины.
                    if (IsCenter(c, horizontal, a)) a -= T / 2f;
                    if (IsCenter(c, horizontal, b)) b += T / 2f;
                    int mid = Mathf.Clamp(Mathf.RoundToInt(((a + b) / 2f) / Cell + ((horizontal ? c.C : c.R) - 1) / 2f), 0, cells - 1);
                    if (!horizontal) mid = Mathf.Clamp(Mathf.RoundToInt(((c.R - 1) / 2f) - ((a + b) / 2f) / Cell), 0, cells - 1);
                    int ii = horizontal ? mid : line, jj = horizontal ? line : mid;
                    Solid(c, walls, horizontal, ii, jj, a, b, 0f, top);
                }
            }
        }
    }

    // Координата вдоль линии: X для горизонтальной, Z для вертикальной.
    static float Along(Ctx c, bool horizontal, int k) => horizontal ? X(c, k) : Z(c, k);

    static bool IsCenter(Ctx c, bool horizontal, float v)
    {
        int n = horizontal ? c.C : c.R;
        float k = horizontal ? v / Cell + (n - 1) / 2f : (n - 1) / 2f - v / Cell;
        return Mathf.Abs(k - Mathf.Round(k)) < 0.01f;
    }

    // Рамка линии: ось u вдоль стены, нормаль n — локальная +Z рамки.
    // Горизонтальная: u = +X, n = +Z (сторона «плюс» — клетка выше, j − 1).
    // Вертикальная: поворот −90°, u = +Z, n = −X (сторона «плюс» — клетка левее, i − 1).
    static Quaternion LineRotation(bool horizontal) => Quaternion.Euler(0f, horizontal ? 0f : -90f, 0f);
    static Vector3 Normal(bool horizontal) => horizontal ? Vector3.forward : Vector3.left;
    static (int, int) PlusCell(bool horizontal, int i, int j) => horizontal ? (i, j - 1) : (i - 1, j);
    static (int, int) MinusCell(bool horizontal, int i, int j) => horizontal ? (i, j + 1) : (i + 1, j);

    static Vector3 LinePoint(Ctx c, bool horizontal, int i, int j, float along, float y) =>
        horizontal ? new Vector3(along, y, Z(c, j)) : new Vector3(X(c, i), y, along);

    // Глухой кусок стены от a до b по высоте y0..y1, две половины толщины.
    static void Solid(Ctx c, Transform parent, bool horizontal, int i, int j, float a, float b, float y0, float y1)
    {
        var rot = LineRotation(horizontal);
        Vector3 n = Normal(horizontal);
        float len = b - a;
        Vector3 mid = LinePoint(c, horizontal, i, j, (a + b) / 2f, (y0 + y1) / 2f);
        var (pi, pj) = PlusCell(horizontal, i, j);
        var (mi, mj) = MinusCell(horizontal, i, j);
        foreach (int sign in new[] { 1, -1 })
        {
            var (si, sj) = sign > 0 ? (pi, pj) : (mi, mj);
            // Если за стеной снова стена (Т-образный стык), смотрим через клетку.
            if (IsWall(c, si, sj))
            {
                si += horizontal ? 0 : -sign;
                sj += horizontal ? -sign : 0;
            }
            string mat = SideMaterial(c, si, sj, out bool outside);
            var half = Box(parent, outside ? "Стена снаружи" : "Стена", mid + n * sign * T / 4f, new Vector3(len, y1 - y0, T / 2f), mat, true, rot);
            c.walls.Add(half.GetComponent<Renderer>());
            if (y0 > 0.01f)
                continue;
            if (outside)
            {
                // Цоколь: выступает на 4 см и поднимается на plinthH.
                var plinth = Box(parent, "Цоколь", LinePoint(c, horizontal, i, j, (a + b) / 2f, c.st.plinthH / 2f) + n * sign * (T / 2f + 0.03f),
                    new Vector3(len + 0.06f, c.st.plinthH, 0.06f), c.st.plinth, false, rot);
                c.walls.Add(plinth.GetComponent<Renderer>());
            }
            else
            {
                var board = Box(parent, "Плинтус", LinePoint(c, horizontal, i, j, (a + b) / 2f, FloorY + 0.05f) + n * sign * (T / 2f + 0.012f),
                    new Vector3(len, 0.1f, 0.024f), "DarkWood", false, rot);
                c.walls.Add(board.GetComponent<Renderer>());
            }
        }
    }

    // ---------------------------------------------------------------- окна

    static void WindowAt(Ctx c, Transform parent, bool horizontal, int i, int j)
    {
        float top = FloorY + WallH;
        float center = horizontal ? X(c, i) : Z(c, j);
        float a = center - Cell / 2f, b = center + Cell / 2f;
        Solid(c, parent, horizontal, i, j, a, b, 0f, FloorY + SillH);
        Solid(c, parent, horizontal, i, j, a, b, FloorY + WindowTop, top);

        var (pi, pj) = PlusCell(horizontal, i, j);
        var (mi, mj) = MinusCell(horizontal, i, j);
        bool plusOutside = !IsInside(c, pi, pj);
        bool minusOutside = !IsInside(c, mi, mj);
        // Улица со стороны «плюс» — окно смотрит туда (нормаль рамки), иначе разворачиваем.
        float outSign = plusOutside ? 1f : minusOutside ? -1f : 1f;
        var root = PropKit.Root("Окно", Vector3.zero, 0f, parent);
        root.localPosition = P(c, i, j);
        root.localRotation = LineRotation(horizontal) * Quaternion.Euler(0f, outSign > 0f ? 0f : 180f, 0f);
        float w = Cell - 0.06f, h = WindowTop - SillH, cy = FloorY + SillH + h / 2f;
        string trim = c.st.trim;

        // Рама: коробка, импост посередине, переплёт с форточкой сверху (как у советских окон).
        var frame = PropKit.Root("Рама", Vector3.zero, 0f, root);
        frame.localPosition = Vector3.zero;
        frame.localRotation = Quaternion.identity;
        Box(frame, "Рама верх", new Vector3(0f, cy + h / 2f - 0.03f, 0f), new Vector3(w, 0.06f, 0.1f), trim, false);
        Box(frame, "Рама низ", new Vector3(0f, cy - h / 2f + 0.03f, 0f), new Vector3(w, 0.06f, 0.1f), trim, false);
        Box(frame, "Рама лево", new Vector3(-w / 2f + 0.03f, cy, 0f), new Vector3(0.06f, h, 0.1f), trim, false);
        Box(frame, "Рама право", new Vector3(w / 2f - 0.03f, cy, 0f), new Vector3(0.06f, h, 0.1f), trim, false);
        Box(frame, "Импост", new Vector3(0f, cy, 0f), new Vector3(0.05f, h, 0.08f), trim, false);
        Box(frame, "Форточка", new Vector3(-w / 4f, cy + h * 0.22f, 0f), new Vector3(w / 2f, 0.04f, 0.07f), trim, false);
        foreach (Transform t in frame) c.walls.Add(t.GetComponent<Renderer>());

        var glass = PropKit.Root("Стекло", Vector3.zero, 0f, root);
        glass.localPosition = Vector3.zero;
        glass.localRotation = Quaternion.identity;
        Box(glass, "Стекло", new Vector3(0f, cy, 0f), new Vector3(w - 0.08f, h - 0.08f, 0.01f), "Glass", false);

        // Осколки по краям рамы: остаются, когда окно разбито.
        var shards = PropKit.Root("Осколки", Vector3.zero, 0f, root);
        shards.localPosition = Vector3.zero;
        shards.localRotation = Quaternion.identity;
        for (int k = 0; k < 7; k++)
        {
            float t = (float)c.rnd.NextDouble();
            bool side = k % 2 == 0;
            Vector3 pos = side ? new Vector3((t < 0.5f ? -1f : 1f) * (w / 2f - 0.08f), cy - h / 2f + 0.1f + t * (h - 0.2f), 0f)
                               : new Vector3(-w / 2f + 0.1f + t * (w - 0.2f), (k % 4 == 1 ? cy + h / 2f - 0.1f : cy - h / 2f + 0.1f), 0f);
            Box(shards, "Осколок", pos, new Vector3(0.08f + 0.1f * t, 0.12f + 0.12f * (1f - t), 0.008f), "Glass", false, Quaternion.Euler(0f, 0f, 20f + 140f * t));
        }
        shards.gameObject.SetActive(false);

        var boards = PropKit.Root("Доски", Vector3.zero, 0f, root);
        boards.localPosition = Vector3.zero;
        boards.localRotation = Quaternion.identity;
        foreach (var (y, angle) in new[] { (cy - h * 0.3f, 6f), (cy, -8f), (cy + h * 0.3f, 4f) })
            Box(boards, "Доска", new Vector3(0f, y, -0.12f), new Vector3(w + 0.25f, 0.16f, 0.03f), "OldPlanks", false, Quaternion.Euler(0f, 0f, angle));
        boards.gameObject.SetActive(false);

        // Снаружи — наличник с «кокошником» и жестяной отлив, внутри — подоконник и шторы.
        bool street = plusOutside || minusOutside;
        if (street)
        {
            string nal = c.st.nalichnik;
            float z = T / 2f + 0.025f;
            var outer = new List<GameObject>
            {
                Box(root, "Наличник", new Vector3(-w / 2f - 0.05f, cy, z), new Vector3(0.1f, h + 0.2f, 0.03f), nal, false),
                Box(root, "Наличник", new Vector3(w / 2f + 0.05f, cy, z), new Vector3(0.1f, h + 0.2f, 0.03f), nal, false),
                Box(root, "Наличник", new Vector3(0f, cy + h / 2f + 0.08f, z), new Vector3(w + 0.3f, 0.12f, 0.035f), nal, false),
                Box(root, "Отлив", new Vector3(0f, cy - h / 2f - 0.02f, z + 0.03f), new Vector3(w + 0.1f, 0.03f, 0.12f), "Metal", false, Quaternion.Euler(12f, 0f, 0f)),
            };
            if (c.st.nalichnik == "PaintedWood")
                outer.Add(MeshKit.PrismObject("Кокошник", root, new Vector3(0f, cy + h / 2f + 0.14f, z), new Vector3(w + 0.3f, 0.22f, 0.03f), M(nal)));
            foreach (var go in outer) c.walls.Add(go.GetComponent<Renderer>());
            float zi = -(T / 2f + 0.06f);
            c.walls.Add(Box(root, "Подоконник", new Vector3(0f, cy - h / 2f - 0.02f, zi + 0.02f), new Vector3(w + 0.16f, 0.04f, 0.2f), "Enamel", false).GetComponent<Renderer>());
            var (ri, rj) = outSign > 0f ? (mi, mj) : (pi, pj);
            if (c.st.curtains && IsInside(c, ri, rj) && !c.rooms[c.room[ri, rj]].kitchen)
            {
                c.walls.Add(Box(root, "Карниз", new Vector3(0f, FloorY + WindowTop + 0.18f, zi - 0.06f), new Vector3(w + 0.6f, 0.03f, 0.03f), "Chrome", false).GetComponent<Renderer>());
                foreach (float side in new[] { -1f, 1f })
                    c.walls.Add(Box(root, "Штора", new Vector3(side * (w / 2f + 0.12f), FloorY + (WindowTop + 0.15f) / 2f + 0.1f, zi - 0.08f),
                        new Vector3(0.38f, WindowTop + 0.05f, 0.025f), "Curtain", false).GetComponent<Renderer>());
            }
        }

        // Проём закрыт невидимым коллайдером: сквозь окно не пройти, только пролезть.
        var blocker = root.gameObject.AddComponent<BoxCollider>();
        blocker.center = new Vector3(0f, cy, 0f);
        blocker.size = new Vector3(Cell, h, T);
        var window = root.gameObject.AddComponent<HouseWindow>();
        SetObject(window, "glass", glass.gameObject);
        SetObject(window, "shards", shards.gameObject);
        SetObject(window, "boards", boards.gameObject);
    }

    // ---------------------------------------------------------------- двери

    static void DoorAt(Ctx c, Transform parent, bool horizontal, int i, int j, bool metal)
    {
        float top = FloorY + WallH;
        float center = horizontal ? X(c, i) : Z(c, j);
        float a = center - Cell / 2f, b = center + Cell / 2f;
        Solid(c, parent, horizontal, i, j, a, b, FloorY + DoorTop, top);

        var (pi, pj) = PlusCell(horizontal, i, j);
        var (mi, mj) = MinusCell(horizontal, i, j);
        bool plusOutside = !IsInside(c, pi, pj), minusOutside = !IsInside(c, mi, mj);
        bool exterior = plusOutside || minusOutside;
        var rot = LineRotation(horizontal);
        Vector3 n = Normal(horizontal);
        Vector3 u = rot * Vector3.right;
        float width = Cell - 0.16f, height = DoorTop - 0.03f;

        // Коробка (наличник) с обеих сторон.
        foreach (int sign in new[] { 1, -1 })
        {
            Vector3 face = P(c, i, j) + n * sign * (T / 2f + 0.012f);
            c.walls.Add(Box(parent, "Наличник двери", face + u * (width / 2f + 0.05f) + Vector3.up * (FloorY + DoorTop / 2f), new Vector3(0.09f, DoorTop, 0.025f), c.st.trim, false, rot).GetComponent<Renderer>());
            c.walls.Add(Box(parent, "Наличник двери", face - u * (width / 2f + 0.05f) + Vector3.up * (FloorY + DoorTop / 2f), new Vector3(0.09f, DoorTop, 0.025f), c.st.trim, false, rot).GetComponent<Renderer>());
            c.walls.Add(Box(parent, "Наличник двери", face + Vector3.up * (FloorY + DoorTop + 0.04f), new Vector3(width + 0.2f, 0.09f, 0.025f), c.st.trim, false, rot).GetComponent<Renderer>());
        }

        // Петля на краю проёма, полотно вдоль u. Открывается внутрь дома.
        Vector3 hinge = P(c, i, j, FloorY + 0.01f) - u * (width / 2f);
        var root = new GameObject(metal ? "Гермодверь" : "Дверь").transform;
        root.SetParent(parent, false);
        root.localPosition = hinge;
        root.localRotation = rot;
        var mat = metal ? "Metal" : c.st.door;
        var panel = Box(root, "Полотно", new Vector3(width / 2f, height / 2f, 0f), new Vector3(width, height, 0.05f), mat, true);
        foreach (float side in new[] { 1f, -1f })
        {
            // Филёнки и ручка с обеих сторон полотна.
            Box(panel.transform.parent, "Филёнка", new Vector3(width / 2f, height * 0.7f, side * 0.03f), new Vector3(width * 0.7f, height * 0.4f, 0.012f), mat, false);
            Box(panel.transform.parent, "Филёнка", new Vector3(width / 2f, height * 0.25f, side * 0.03f), new Vector3(width * 0.7f, height * 0.3f, 0.012f), mat, false);
            Box(panel.transform.parent, "Ручка", new Vector3(width - 0.1f, 1.0f, side * 0.05f), new Vector3(0.12f, 0.03f, 0.04f), "Chrome", false);
        }
        var door = root.gameObject.AddComponent<Door>();
        // Плюс-сторона — локальная +Z рамки; поворот на −угол уводит полотно в +Z.
        bool openToPlus = exterior ? minusOutside : true;
        Set(door, "openAngle", p => p.floatValue = openToPlus ? -100f : 100f);
        if (metal)
            SetBool(door, "metal", true);
        SetString(door, "doorName", metal ? "гермодверь" : "дверь");
        c.res.doors.Add(door);
        c.res.doorAt[new Vector2Int(i, j)] = door;
        if (exterior)
        {
            c.res.frontDoor = c.root.TransformPoint(P(c, i, j));
            // Крыльцо со ступенькой снаружи.
            Vector3 outN = n * (plusOutside ? 1f : -1f);
            Box(parent, "Крыльцо", P(c, i, j, 0.06f) + outN * (T / 2f + 0.5f), new Vector3(Cell + 0.4f, 0.12f, 1f), c.st.plinth, true, rot);
        }
    }

    // ---------------------------------------------------------------- крыша

    static void BuildRoof(Ctx c)
    {
        if (c.st.noRoof)
            return;
        float top = FloorY + WallH;
        // Габарит по стенам.
        int minI = c.C, maxI = 0, minJ = c.R, maxJ = 0;
        for (int j = 0; j < c.R; j++)
            for (int i = 0; i < c.C; i++)
                if (IsWall(c, i, j)) { minI = Mathf.Min(minI, i); maxI = Mathf.Max(maxI, i); minJ = Mathf.Min(minJ, j); maxJ = Mathf.Max(maxJ, j); }
        float w = (maxI - minI) * Cell + T, d = (maxJ - minJ) * Cell + T;
        Vector3 center = (P(c, minI, minJ) + P(c, maxI, maxJ)) / 2f;

        if (c.st.floors > 1)
        {
            UpperFloors(c, minI, maxI, minJ, maxJ);
            top += WallH * (c.st.floors - 1);
        }

        var roof = PropKit.Root("Крыша", Vector3.zero, 0f, c.root);
        roof.localPosition = center + Vector3.up * top;
        roof.localRotation = Quaternion.identity;
        if (c.st.flatRoof)
        {
            Collect(c.roof, Box(roof, "Перекрытие", new Vector3(0f, 0.1f, 0f), new Vector3(w + 0.1f, 0.2f, d + 0.1f), c.st.plinth, false));
            Collect(c.roof, Box(roof, "Рубероид", new Vector3(0f, 0.21f, 0f), new Vector3(w - 0.2f, 0.02f, d - 0.2f), "Tire", false));
            foreach (var (pos, size) in new[]
            {
                (new Vector3(0f, 0.4f, d / 2f), new Vector3(w + 0.1f, 0.4f, 0.2f)), (new Vector3(0f, 0.4f, -d / 2f), new Vector3(w + 0.1f, 0.4f, 0.2f)),
                (new Vector3(w / 2f, 0.4f, 0f), new Vector3(0.2f, 0.4f, d)), (new Vector3(-w / 2f, 0.4f, 0f), new Vector3(0.2f, 0.4f, d)),
            })
                Collect(c.roof, Box(roof, "Парапет", pos, size, c.st.outer, false));
            Collect(c.roof, Box(roof, "Выход на крышу", new Vector3(w * 0.3f, 0.7f, 0f), new Vector3(1.4f, 1.2f, 1.4f), c.st.outer, false));
            return;
        }

        // Конёк вдоль длинной стороны.
        bool ridgeX = w >= d;
        float length = ridgeX ? w : d, span = ridgeX ? d : w;
        roof.localRotation = Quaternion.Euler(0f, ridgeX ? 0f : 90f, 0f);
        const float pitch = 30f, over = 0.45f, ends = 0.35f;
        float half = span / 2f + over;
        float rise = (span / 2f) * Mathf.Tan(pitch * Mathf.Deg2Rad);
        float slab = half / Mathf.Cos(pitch * Mathf.Deg2Rad);
        float drop = over * Mathf.Tan(pitch * Mathf.Deg2Rad);
        foreach (int side in new[] { 1, -1 })
        {
            var s = Box(roof, "Скат", new Vector3(0f, rise - (half / 2f) * Mathf.Tan(pitch * Mathf.Deg2Rad) + 0.05f, side * half / 2f),
                new Vector3(length + ends * 2f, 0.08f, slab), c.st.roof, false, Quaternion.Euler(side * pitch, 0f, 0f));
            Collect(c.roof, s);
            Collect(c.roof, Box(roof, "Ветровая доска", new Vector3(0f, -drop + 0.02f, side * (half - 0.02f)), new Vector3(length + ends * 2f, 0.16f, 0.04f), "OldPlanks", false));
        }
        Collect(c.roof, Box(roof, "Конёк", new Vector3(0f, rise + 0.1f, 0f), new Vector3(length + ends * 2f, 0.08f, 0.28f), c.st.roof == "Slate" ? "Slate" : "Metal", false));
        foreach (int side in new[] { 1, -1 })
        {
            var g = MeshKit.PrismObject("Фронтон", roof, new Vector3(side * (length / 2f - T / 4f), 0f, 0f), new Vector3(span, rise, T / 2f), M(c.st.gable), new Vector3(0f, 90f, 0f));
            Collect(c.roof, g);
            // Слуховое окошко на фронтоне.
            Collect(c.roof, Box(roof, "Слуховое окно", new Vector3(side * (length / 2f + 0.01f), rise * 0.4f, 0f), new Vector3(0.04f, 0.45f, 0.6f), "Glass", false));
            Collect(c.roof, Box(roof, "Рама слухового окна", new Vector3(side * (length / 2f + 0.02f), rise * 0.4f, 0f), new Vector3(0.03f, 0.55f, 0.7f), c.st.trim, false));
        }
        if (c.st.chimney)
        {
            float cx = length * (c.rnd.NextDouble() < 0.5 ? 0.22f : -0.22f);
            Collect(c.roof, Box(roof, "Труба", new Vector3(cx, rise * 0.75f, span * 0.12f), new Vector3(0.5f, rise + 0.9f, 0.5f), "Brick", false));
            Collect(c.roof, Box(roof, "Колпак трубы", new Vector3(cx, rise * 0.75f + (rise + 0.9f) / 2f + 0.05f, span * 0.12f), new Vector3(0.62f, 0.06f, 0.62f), "Metal", false));
        }
        // Потолок: чтобы сквозь срезанную крышу не было видно неба над стенами.
        Collect(c.roof, Box(roof, "Потолок", new Vector3(0f, 0.02f, 0f), new Vector3(length, 0.04f, span), "Whitewash", false));
    }

    static void Collect(List<Renderer> list, GameObject go)
    {
        foreach (var r in go.GetComponentsInChildren<Renderer>())
            list.Add(r);
    }

    // Верхние этажи «двухэтажки»: глухая коробка с окнами как на первом этаже.
    static void UpperFloors(Ctx c, int minI, int maxI, int minJ, int maxJ)
    {
        for (int floor = 1; floor < c.st.floors; floor++)
        {
            float y0 = FloorY + WallH * floor, y1 = y0 + WallH;
            var root = PropKit.Root($"Этаж {floor + 1}", Vector3.zero, 0f, c.root);
            root.localPosition = Vector3.zero;
            root.localRotation = Quaternion.identity;
            Collect(c.upper, Box(root, "Перекрытие", (P(c, minI, minJ) + P(c, maxI, maxJ)) / 2f + Vector3.up * (y0 - 0.05f),
                new Vector3((maxI - minI) * Cell + T + 0.3f, 0.12f, (maxJ - minJ) * Cell + T + 0.3f), c.st.plinth, false));
            foreach (var (fromI, fromJ, toI, toJ, horizontal) in new[] { (minI, minJ, maxI, minJ, true), (minI, maxJ, maxI, maxJ, true), (minI, minJ, minI, maxJ, false), (maxI, minJ, maxI, maxJ, false) })
            {
                int count = horizontal ? toI - fromI : toJ - fromJ;
                for (int k = 0; k <= count; k++)
                {
                    int i = horizontal ? fromI + k : fromI, j = horizontal ? fromJ : fromJ + k;
                    char ch = At(c, i, j);
                    float center = horizontal ? X(c, i) : Z(c, j);
                    float a = center - Cell / 2f, b = center + Cell / 2f;
                    if (k == 0) a = center - T / 2f;
                    if (k == count) b = center + T / 2f;
                    var rot = LineRotation(horizontal);
                    Vector3 mid = LinePoint(c, horizontal, i, j, (a + b) / 2f, (y0 + y1) / 2f);
                    bool window = (ch == 'w' || ch == 'd') && k > 0 && k < count;
                    if (!window)
                    {
                        Collect(c.upper, Box(root, "Стена", mid, new Vector3(b - a, WallH, T), c.st.outer, false, rot));
                        continue;
                    }
                    Collect(c.upper, Box(root, "Стена", LinePoint(c, horizontal, i, j, center, y0 + SillH / 2f), new Vector3(Cell, SillH, T), c.st.outer, false, rot));
                    Collect(c.upper, Box(root, "Стена", LinePoint(c, horizontal, i, j, center, (y0 + WindowTop + y1) / 2f), new Vector3(Cell, y1 - y0 - WindowTop, T), c.st.outer, false, rot));
                    Collect(c.upper, Box(root, "Стекло", LinePoint(c, horizontal, i, j, center, y0 + (SillH + WindowTop) / 2f), new Vector3(Cell - 0.1f, WindowTop - SillH, 0.04f), "Glass", false, rot));
                    Collect(c.upper, Box(root, "Рама", LinePoint(c, horizontal, i, j, center, y0 + (SillH + WindowTop) / 2f), new Vector3(0.05f, WindowTop - SillH, 0.08f), c.st.trim, false, rot));
                    // Балкон через одно окно на длинных сторонах.
                    if (horizontal && (k % 4 == 2))
                    {
                        Vector3 outN = (j == minJ ? Vector3.forward : Vector3.back);
                        Vector3 bc = LinePoint(c, horizontal, i, j, center, y0) + outN * 0.65f;
                        Collect(c.upper, Box(root, "Балкон", bc, new Vector3(Cell * 2f, 0.12f, 1.1f), c.st.plinth, false));
                        Collect(c.upper, Box(root, "Ограждение балкона", bc + outN * 0.5f + Vector3.up * 0.5f, new Vector3(Cell * 2f, 0.9f, 0.05f), "Rust", false));
                    }
                }
            }
        }
    }

    // ---------------------------------------------------------------- мебель

    static readonly (int di, int dj)[] Around = { (0, -1), (0, 1), (-1, 0), (1, 0) };

    // Направление к ближайшей стене (в локальных осях дома) или ноль.
    static Vector3 WallDir(Ctx c, int i, int j)
    {
        foreach (var (di, dj) in Around)
            if (IsWall(c, i + di, j + dj))
                return new Vector3(di, 0f, -dj);
        return Vector3.zero;
    }

    static float YawOf(Vector3 facing) => Mathf.Atan2(facing.x, facing.z) * Mathf.Rad2Deg;

    static void BuildFurniture(Ctx c)
    {
        var root = PropKit.Root("Обстановка", Vector3.zero, 0f, c.root);
        root.localPosition = Vector3.zero;
        root.localRotation = Quaternion.identity;
        for (int j = 0; j < c.R; j++)
            for (int i = 0; i < c.C; i++)
            {
                char ch = At(c, i, j);
                if (!IsInside(c, i, j) || ch == '.')
                    continue;
                if (ch >= '1' && ch <= '9')
                {
                    Mark(c, ch, c.root.TransformPoint(P(c, i, j, FloorY)));
                    continue;
                }
                Furniture(c, root, ch, i, j);
            }
        // Лампа под потолком в каждой комнате.
        var done = new HashSet<int>();
        for (int j = 0; j < c.R; j++)
            for (int i = 0; i < c.C; i++)
            {
                if (!IsInside(c, i, j) || !done.Add(c.room[i, j]))
                    continue;
                Vector3 sum = Vector3.zero;
                int n = 0;
                for (int y = 0; y < c.R; y++)
                    for (int x = 0; x < c.C; x++)
                        if (IsInside(c, x, y) && c.room[x, y] == c.room[i, j]) { sum += P(c, x, y); n++; }
                var lamp = PropKit.Model(root, "Лампочка", "pull_chain_light_socket", sum / n + Vector3.up * (FloorY + WallH - 0.35f), 0.3f, 0f, false);
                if (lamp != null) Collect(c.walls, lamp);
            }
    }

    static void Mark(Ctx c, char ch, Vector3 world)
    {
        if (!c.res.marks.TryGetValue(ch, out var list))
            c.res.marks[ch] = list = new List<Vector3>();
        list.Add(world);
    }

    // Модель у стены: спиной к стене, вплотную. Возвращает держатель или null.
    static GameObject AgainstWall(Ctx c, Transform root, string name, string model, int i, int j, float size, float extraYaw = 0f, bool collider = true, float y = 0f)
    {
        Vector3 toWall = WallDir(c, i, j);
        Vector3 facing = toWall == Vector3.zero ? Vector3.forward : -toWall;
        var go = PropKit.Model(root, name, model, P(c, i, j, FloorY + y), size, YawOf(facing) + extraYaw, collider);
        if (go == null)
            return null;
        if (toWall != Vector3.zero)
        {
            var b = PropModels.LocalBounds(go.transform);
            float depth = Mathf.Abs(extraYaw % 180f) > 45f ? b.size.x : b.size.z;
            go.transform.localPosition += toWall * (Cell / 2f - T / 2f - depth / 2f - 0.02f) - toWall * (Vector3.Dot(go.transform.localRotation * b.center, toWall));
        }
        return go;
    }

    static SearchContainer Container(Ctx c, GameObject go, char ch, string name, string table, Transform lid = null, Vector3? lidOpen = null)
    {
        if (go == null)
            return null;
        if (c.st.loot.TryGetValue(ch, out var custom)) table = custom;
        if (c.st.names.TryGetValue(ch, out var customName)) name = customName;
        var sc = go.AddComponent<SearchContainer>();
        SetString(sc, "containerName", name);
        SetString(sc, "lootTable", table);
        if (lid != null)
        {
            SetObject(sc, "lid", lid);
            if (lidOpen.HasValue) Set(sc, "lidOpen", p => p.vector3Value = lidOpen.Value);
        }
        if (c.st.contents.TryGetValue(ch, out var items) && c.filled.Add(ch))
            Set(sc, "contents", p =>
            {
                p.arraySize = items.Length;
                for (int k = 0; k < items.Length; k++)
                {
                    var e = p.GetArrayElementAtIndex(k);
                    e.FindPropertyRelative("item").stringValue = items[k].item;
                    e.FindPropertyRelative("amount").intValue = items[k].amount;
                }
            });
        c.res.containers.Add(sc);
        return sc;
    }

    static void Furniture(Ctx c, Transform root, char ch, int i, int j)
    {
        Vector3 toWall = WallDir(c, i, j);
        switch (ch)
        {
            case 'b': Bed(c, root, i, j); break;
            case 'c':
                Container(c, AgainstWall(c, root, "Шкаф", "painted_wooden_cabinet_02", i, j, 1.9f) ?? Fallback(c, root, i, j, new Vector3(1f, 1.9f, 0.55f), "PaintedWood"), ch, "шкаф", "home");
                break;
            case 'u':
                Container(c, AgainstWall(c, root, "Тумбочка", "painted_wooden_nightstand", i, j, 0.6f), ch, "тумбочку", "table");
                break;
            case 'f': Fridge(c, root, i, j); break;
            case 'k':
                var stove = AgainstWall(c, root, "Плита", "electric_stove", i, j, 0.9f) ?? Fallback(c, root, i, j, new Vector3(0.55f, 0.85f, 0.55f), "Enamel");
                Container(c, stove, ch, "плиту", "kitchen");
                // Газовый баллон рядом с плитой, как в посёлках без газопровода.
                Vector3 along = new Vector3(toWall.z, 0f, -toWall.x);
                PropKit.Model(root, "Газовый баллон", "propane_tank", stove.transform.localPosition + along * 0.55f, 0.6f, 30f);
                break;
            case 'v':
                Container(c, AgainstWall(c, root, "Комод", "vintage_wooden_drawer_01", i, j, 1.5f), ch, "комод", "home");
                break;
            case 'K':
                Container(c, AgainstWall(c, root, "Кухонный шкаф", "painted_wooden_cabinet", i, j, 1.15f) ?? Fallback(c, root, i, j, new Vector3(1.1f, 0.9f, 0.55f), "PaintedWood"), ch, "кухонный шкаф", "kitchen");
                var shelf = AgainstWall(c, root, "Полка", "painted_wooden_shelves", i, j, 0.9f, 0f, false, 1.45f);
                if (shelf != null) Collect(c.walls, shelf);
                break;
            case 'n': Sink(c, root, i, j); break;
            case 't': Table(c, root, i, j); break;
            case 'C': PropKit.Model(root, "Стул", "painted_wooden_chair_01", P(c, i, j, FloorY), 0.9f, toWall == Vector3.zero ? 0f : YawOf(-toWall)); break;
            case 'B': AgainstWall(c, root, "Скамья", "painted_wooden_bench", i, j, 1.2f, 0f); break;
            case 'q': PropKit.Model(root, "Табурет", "painted_wooden_stool", P(c, i, j, FloorY), 0.5f, (float)c.rnd.NextDouble() * 90f); break;
            case 's':
                Container(c, AgainstWall(c, root, "Книжная полка", "wooden_bookshelf_worn", i, j, 1.9f), ch, "книжную полку", "books");
                break;
            case 'x':
                Container(c, CrateModel(c, root, i, j), ch, "ящик", "crate");
                break;
            case 'S': Safe(c, root, i, j); break;
            case 'm': MedCabinet(c, root, i, j); break;
            case 'l':
                var desk = AgainstWall(c, root, "Лабораторный стол", "metal_office_desk", i, j, 1.4f);
                Container(c, desk, ch, "лабораторный стол", "lab");
                if (desk != null) PropKit.Model(desk.transform, "Микроскоп", "medical_box", new Vector3(0.3f, 0.76f, 0f), 0.35f, 0f, false);
                break;
            case 'h': Shelf(c, root, i, j); break;
            case 'Q': Counter(c, root, i, j); break;
            case 'L': Locker(c, root, i, j); break;
            case 'W':
                var bench = AgainstWall(c, root, "Верстак", "WoodenTable_02", i, j, 1.6f);
                if (bench != null)
                {
                    bench.AddComponent<Workbench>();
                    var top = PropModels.LocalBounds(bench.transform).max.y;
                    PropKit.Model(bench.transform, "Тиски", "bench_vice_01", new Vector3(0.55f, top, 0f), 0.3f, 0f, false);
                    PropKit.Model(bench.transform, "Ящик с инструментом", "metal_toolbox", new Vector3(-0.4f, top, 0.05f), 0.4f, 15f, false);
                    PropKit.Model(bench.transform, "Ножовка", "handsaw_wood", new Vector3(0f, top + 0.02f, 0.1f), 0.5f, 80f, false);
                    PropKit.Model(bench.transform, "Отвёртка", "screwdriver", new Vector3(0.25f, top, -0.15f), 0.2f, 40f, false);
                    PropKit.Model(bench.transform, "Плоскогубцы", "pliers", new Vector3(-0.1f, top, -0.2f), 0.18f, -20f, false);
                    PropKit.Model(bench.transform, "Маслёнка", "small_oil_can_01", new Vector3(0.7f, top, 0.2f), 0.2f, 0f, false);
                }
                break;
            case 'p':
                Container(c, AgainstWall(c, root, "Шкаф насосной", "metal_tool_chest", i, j, 1.1f) ?? Fallback(c, root, i, j, new Vector3(0.8f, 1.1f, 0.5f), "Locker"), ch, "шкаф насосной", "pump");
                break;
            case 'r': PropKit.Model(root, "Бочка", "barrel_03", P(c, i, j, FloorY), 0.9f, (float)c.rnd.NextDouble() * 360f); break;
            case 'T':
                var stand = AgainstWall(c, root, "Тумба", "painted_wooden_nightstand", i, j, 0.65f);
                if (stand != null)
                {
                    PropKit.Model(stand.transform, "Телевизор «Рубин»", "Television_01", new Vector3(0f, PropModels.LocalBounds(stand.transform).max.y, 0f), 0.6f, 0f, false);
                    var clock = AgainstWall(c, root, "Часы", "wall_clock", i, j, 0.32f, 0f, false, 1.9f);
                    if (clock != null) Collect(c.walls, clock);
                }
                break;
            case 'o': AgainstWall(c, root, "Печь", "scandinavian_masonry_heater", i, j, 1.9f); break;
            case 'a':
                AgainstWall(c, root, "Диван", "painted_wooden_sofa", i, j, 1.9f);
                var picture = AgainstWall(c, root, "Картина", "hanging_picture_frame_01", i, j, 0.6f, 0f, false, 1.5f);
                if (picture != null) Collect(c.walls, picture);
                break;
            case 'A': AgainstWall(c, root, "Кресло", "ArmChair_01", i, j, 0.9f); break;
            case 'e':
                var desk2 = AgainstWall(c, root, "Письменный стол", "SchoolDesk_01", i, j, 1.2f);
                Container(c, desk2, ch, "письменный стол", "table");
                if (desk2 != null)
                    PropKit.Model(root, "Стул", "SchoolChair_01", desk2.transform.localPosition - WallDir(c, i, j) * 0.6f, 0.85f, YawOf(WallDir(c, i, j)), false);
                break;
            case 'R':
                var rug = GameObject.CreatePrimitive(PrimitiveType.Quad);
                Object.DestroyImmediate(rug.GetComponent<Collider>());
                rug.name = "Ковёр";
                rug.transform.SetParent(root, false);
                rug.transform.localPosition = P(c, i, j, FloorY + 0.006f);
                rug.transform.localRotation = Quaternion.Euler(90f, c.rnd.Next(2) * 90f, 0f);
                rug.transform.localScale = new Vector3(1.6f, 2.3f, 1f);
                rug.GetComponent<Renderer>().sharedMaterial = TextureKit.Rug(c.rnd.Next(3));
                break;
            case 'P':
                Box(root, "Сцена", P(c, i, j, 0.3f), new Vector3(Cell, 0.6f, Cell), "FloorWood", true);
                break;
            default:
                // Прочие буквы — метки для сборщика сцены (лестница, рубильник, генератор).
                Mark(c, ch, c.root.TransformPoint(P(c, i, j, FloorY)));
                break;
        }
    }

    static GameObject Fallback(Ctx c, Transform root, int i, int j, Vector3 size, string mat)
    {
        Vector3 toWall = WallDir(c, i, j);
        var go = Box(root, "Мебель", P(c, i, j, FloorY + size.y / 2f) + toWall * (Cell / 2f - T / 2f - size.z / 2f), size, mat, true,
            Quaternion.Euler(0f, toWall == Vector3.zero ? 0f : YawOf(-toWall), 0f));
        return go;
    }

    static GameObject CrateModel(Ctx c, Transform root, int i, int j)
    {
        var go = PropKit.Model(root, "Ящик", "wooden_crate_01", P(c, i, j, FloorY), 0.85f, c.rnd.Next(4) * 90f + (float)c.rnd.NextDouble() * 10f);
        if (go != null) CrateLid(go.transform);
        return go;
    }

    // Крышка модели ящика на оси у заднего ребра (как SceneBuildKit.Crate).
    static void CrateLid(Transform holder)
    {
        Transform lid = null;
        foreach (var t in holder.GetComponentsInChildren<Transform>())
            if (t.name.EndsWith("_lid") || t.name.EndsWith("_lid_a")) lid = t;
        if (lid == null) return;
        // Части экземпляра модели переставлять нельзя: распаковываем его в обычные объекты.
        var prefabRoot = UnityEditor.PrefabUtility.GetOutermostPrefabInstanceRoot(lid.gameObject);
        if (prefabRoot != null)
            UnityEditor.PrefabUtility.UnpackPrefabInstance(prefabRoot, UnityEditor.PrefabUnpackMode.Completely, UnityEditor.InteractionMode.AutomatedAction);
        var b = PropModels.LocalBounds(holder, lid);
        var hinge = new GameObject("Ось крышки").transform;
        hinge.SetParent(holder, false);
        hinge.localPosition = new Vector3(b.center.x, b.max.y, b.min.z);
        lid.SetParent(hinge, true);
    }

    static void Bed(Ctx c, Transform root, int i, int j)
    {
        Vector3 toWall = WallDir(c, i, j);
        if (toWall == Vector3.zero) toWall = Vector3.forward;
        // Кровать вдоль стены, изголовьем в угол: смещаем на полклетки вдоль стены, в сторону пола.
        Vector3 along = new Vector3(toWall.z, 0f, -toWall.x);
        int ai = i + Mathf.RoundToInt(along.x), aj = j - Mathf.RoundToInt(along.z);
        if (!IsInside(c, ai, aj)) along = -along;
        var bed = PropKit.Model(root, "Кровать", "old_bed_frame", P(c, i, j, FloorY), 1.95f, YawOf(along));
        if (bed == null)
            bed = Box(root, "Кровать", P(c, i, j, FloorY + 0.3f), new Vector3(0.9f, 0.6f, 1.9f), "Frame", true, Quaternion.Euler(0f, YawOf(along), 0f));
        var b = PropModels.LocalBounds(bed.transform);
        bed.transform.localPosition += along * (Cell / 2f) + toWall * (Cell / 2f - T / 2f - b.size.x / 2f - 0.03f);
        bed.AddComponent<Bed>();
        // Матрас, подушка и одеяло на сетке кровати.
        float y = Mathf.Max(0.42f, b.size.y * 0.38f);
        Box(bed.transform, "Матрас", new Vector3(0f, y, 0f), new Vector3(b.size.x * 0.86f, 0.13f, b.size.z * 0.86f), "Mattress", false);
        Box(bed.transform, "Одеяло", new Vector3(0f, y + 0.08f, -b.size.z * 0.1f), new Vector3(b.size.x * 0.9f, 0.05f, b.size.z * 0.62f), "Blanket", false);
        Box(bed.transform, "Подушка", new Vector3(0f, y + 0.12f, b.size.z * 0.33f), new Vector3(b.size.x * 0.6f, 0.1f, 0.32f), "Mattress", false);
        // Ковёр над кроватью — на стене, у которой она стоит.
        var rug = GameObject.CreatePrimitive(PrimitiveType.Quad);
        Object.DestroyImmediate(rug.GetComponent<Collider>());
        rug.name = "Ковёр на стене";
        rug.transform.SetParent(root, false);
        rug.transform.localPosition = P(c, i, j, FloorY + 1.45f) + along * (Cell / 2f) + toWall * (Cell / 2f - T / 2f - 0.015f);
        rug.transform.localRotation = Quaternion.LookRotation(toWall) * Quaternion.Euler(0f, 0f, 90f);
        rug.transform.localScale = new Vector3(1.3f, 2f, 1f);
        rug.GetComponent<Renderer>().sharedMaterial = TextureKit.Rug(c.rnd.Next(3));
        c.walls.Add(rug.GetComponent<Renderer>());
    }

    // Холодильник «ЗиЛ»: округлый белый корпус, дверца на петлях, хромированная ручка и шильдик.
    static void Fridge(Ctx c, Transform root, int i, int j)
    {
        Vector3 toWall = WallDir(c, i, j);
        Vector3 facing = toWall == Vector3.zero ? Vector3.forward : -toWall;
        var go = new GameObject("Холодильник «ЗиЛ»");
        go.transform.SetParent(root, false);
        go.transform.localPosition = P(c, i, j, FloorY) + toWall * (Cell / 2f - T / 2f - 0.33f);
        go.transform.localRotation = Quaternion.Euler(0f, YawOf(facing), 0f);
        Box(go.transform, "Корпус", new Vector3(0f, 0.75f, -0.03f), new Vector3(0.62f, 1.45f, 0.58f), "Enamel", true);
        Box(go.transform, "Ножки", new Vector3(0f, 0.025f, 0f), new Vector3(0.56f, 0.05f, 0.5f), "Tire", false);
        var hinge = new GameObject("Петли дверцы").transform;
        hinge.SetParent(go.transform, false);
        hinge.localPosition = new Vector3(-0.31f, 0f, 0.27f);
        Box(hinge, "Дверца", new Vector3(0.31f, 0.8f, 0.025f), new Vector3(0.62f, 1.3f, 0.05f), "Enamel", false);
        Box(hinge, "Ручка", new Vector3(0.56f, 0.95f, 0.07f), new Vector3(0.04f, 0.3f, 0.04f), "Chrome", false);
        Box(hinge, "Шильдик ЗиЛ", new Vector3(0.31f, 1.3f, 0.055f), new Vector3(0.2f, 0.05f, 0.01f), "Chrome", false);
        Box(hinge, "Полка дверцы", new Vector3(0.31f, 0.6f, -0.04f), new Vector3(0.5f, 0.04f, 0.08f), "Enamel", false);
        PropKit.Model(go.transform, "Банка", "food_can_tall", new Vector3(0.1f, 0.7f, -0.05f), 0.1f, 0f, false);
        PropKit.Model(go.transform, "Кастрюля", "pot_enamel_01", new Vector3(-0.12f, 0.95f, -0.05f), 0.22f, 30f, false);
        Container(c, go, 'f', "холодильник", "fridge", hinge, new Vector3(0f, -105f, 0f));
    }

    static void Sink(Ctx c, Transform root, int i, int j)
    {
        Vector3 toWall = WallDir(c, i, j);
        Vector3 facing = toWall == Vector3.zero ? Vector3.forward : -toWall;
        var go = new GameObject("Мойка");
        go.transform.SetParent(root, false);
        go.transform.localPosition = P(c, i, j, FloorY) + toWall * (Cell / 2f - T / 2f - 0.3f);
        go.transform.localRotation = Quaternion.Euler(0f, YawOf(facing), 0f);
        Box(go.transform, "Тумба", new Vector3(0f, 0.42f, 0f), new Vector3(0.8f, 0.84f, 0.58f), "PaintedWood", true);
        Box(go.transform, "Раковина", new Vector3(0f, 0.86f, 0f), new Vector3(0.62f, 0.05f, 0.46f), "Chrome", false);
        Box(go.transform, "Кран", new Vector3(0f, 1.02f, -0.22f), new Vector3(0.04f, 0.28f, 0.04f), "Chrome", false);
        Box(go.transform, "Излив", new Vector3(0f, 1.15f, -0.13f), new Vector3(0.03f, 0.03f, 0.2f), "Chrome", false);
        Box(go.transform, "Фартук", new Vector3(0f, 1.25f, -0.28f), new Vector3(0.8f, 0.7f, 0.02f), "WallTiles", false);
        PropKit.Model(go.transform, "Ведро", "wooden_bucket_01", new Vector3(0.6f, 0f, 0.1f), 0.38f, 20f, false);
        Container(c, go, 'n', "тумбу под мойкой", "kitchen");
    }

    static void Table(Ctx c, Transform root, int i, int j)
    {
        Vector3 toWall = WallDir(c, i, j);
        var table = PropKit.Model(root, "Стол", "painted_wooden_table", P(c, i, j, FloorY), 1.7f, toWall == Vector3.zero ? 0f : YawOf(-toWall));
        if (table == null)
            table = Box(root, "Стол", P(c, i, j, FloorY + 0.38f), new Vector3(1.1f, 0.76f, 0.7f), "PaintedWood", true);
        if (toWall != Vector3.zero)
        {
            var b0 = PropModels.LocalBounds(table.transform);
            table.transform.localPosition += toWall * (Cell / 2f - T / 2f - b0.size.z / 2f - 0.02f);
        }
        Container(c, table, 't', "ящик стола", "table");
        var b = PropModels.LocalBounds(table.transform);
        // Клеёнка и чайник на столе, стулья с двух сторон (или с одной, если стол у стены).
        Box(table.transform, "Клеёнка", new Vector3(b.center.x, b.max.y + 0.004f, b.center.z), new Vector3(b.size.x * 0.96f, 0.008f, b.size.z * 0.96f), "Curtain", false);
        PropKit.Model(table.transform, "Пиалы", "tea_set_01", new Vector3(b.center.x + 0.15f, b.max.y + 0.01f, b.center.z), 0.35f, (float)c.rnd.NextDouble() * 90f, false);
        if (c.rnd.NextDouble() < 0.5)
            PropKit.Model(table.transform, "Керосиновая лампа", "vintage_oil_lamp", new Vector3(b.center.x - 0.3f, b.max.y + 0.01f, b.center.z + 0.1f), 0.35f, 0f, false);
        foreach (float side in new[] { 1f, -1f })
        {
            Vector3 local = new Vector3(side * (b.size.x / 2f + 0.25f), 0f, b.center.z);
            Vector3 world = table.transform.TransformPoint(local);
            Vector3 inRoot = root.InverseTransformPoint(world);
            var chair = PropKit.Model(root, "Стул", "painted_wooden_chair_01", new Vector3(inRoot.x, FloorY, inRoot.z), 0.9f,
                table.transform.localEulerAngles.y + (side > 0f ? -90f : 90f));
            if (chair == null) break;
        }
    }

    static void Safe(Ctx c, Transform root, int i, int j)
    {
        Vector3 toWall = WallDir(c, i, j);
        Vector3 facing = toWall == Vector3.zero ? Vector3.forward : -toWall;
        var go = new GameObject("Сейф");
        go.transform.SetParent(root, false);
        go.transform.localPosition = P(c, i, j, FloorY) + toWall * (Cell / 2f - T / 2f - 0.3f);
        go.transform.localRotation = Quaternion.Euler(0f, YawOf(facing), 0f);
        Box(go.transform, "Корпус", new Vector3(0f, 0.45f, 0f), new Vector3(0.6f, 0.9f, 0.55f), "CarGreen", true);
        var hinge = new GameObject("Петли").transform;
        hinge.SetParent(go.transform, false);
        hinge.localPosition = new Vector3(-0.28f, 0f, 0.28f);
        Box(hinge, "Дверца", new Vector3(0.28f, 0.45f, 0.02f), new Vector3(0.54f, 0.82f, 0.05f), "CarGreen", false);
        Box(hinge, "Лимб", new Vector3(0.28f, 0.55f, 0.055f), new Vector3(0.12f, 0.12f, 0.02f), "Chrome", false);
        Box(hinge, "Ручка", new Vector3(0.45f, 0.4f, 0.06f), new Vector3(0.04f, 0.16f, 0.04f), "Chrome", false);
        Container(c, go, 'S', "сейф", "safe", hinge, new Vector3(0f, -100f, 0f));
    }

    static void MedCabinet(Ctx c, Transform root, int i, int j)
    {
        Vector3 toWall = WallDir(c, i, j);
        if (toWall == Vector3.zero) toWall = Vector3.forward;
        var go = new GameObject("Аптечка");
        go.transform.SetParent(root, false);
        go.transform.localPosition = P(c, i, j, FloorY + 1.2f) + toWall * (Cell / 2f - T / 2f - 0.11f);
        go.transform.localRotation = Quaternion.Euler(0f, YawOf(-toWall), 0f);
        Box(go.transform, "Корпус", new Vector3(0f, 0.3f, 0f), new Vector3(0.5f, 0.6f, 0.2f), "Enamel", true);
        var hinge = new GameObject("Петли").transform;
        hinge.SetParent(go.transform, false);
        hinge.localPosition = new Vector3(-0.25f, 0f, 0.1f);
        Box(hinge, "Дверца", new Vector3(0.25f, 0.3f, 0.01f), new Vector3(0.48f, 0.58f, 0.02f), "Enamel", false);
        Box(hinge, "Крест", new Vector3(0.25f, 0.32f, 0.025f), new Vector3(0.24f, 0.07f, 0.01f), "AwningRed", false);
        Box(hinge, "Крест", new Vector3(0.25f, 0.32f, 0.025f), new Vector3(0.07f, 0.24f, 0.01f), "AwningRed", false);
        PropKit.Model(go.transform, "Бинт", "medical_tape", new Vector3(0f, 0.08f, 0f), 0.08f, 0f, false);
        Container(c, go, 'm', "аптечку", "medical", hinge, new Vector3(0f, -110f, 0f));
        c.walls.Add(go.GetComponentInChildren<Renderer>());
    }

    static void Shelf(Ctx c, Transform root, int i, int j)
    {
        var shelf = AgainstWall(c, root, "Стеллаж", "steel_frame_shelves_01", i, j, 1.9f);
        if (shelf == null)
            shelf = Fallback(c, root, i, j, new Vector3(1.1f, 1.9f, 0.45f), "Metal");
        var b = PropModels.LocalBounds(shelf.transform);
        string[] goods = { "food_can_tall", "food_can_flat", "cardboard_box_01", "plastic_bottle_gallon", "jug_01", "long_life_food" };
        for (int level = 0; level < 3; level++)
            for (int k = 0; k < 3; k++)
            {
                if (c.rnd.NextDouble() < 0.35) continue;
                string model = goods[c.rnd.Next(goods.Length)];
                float y = b.min.y + 0.1f + level * (b.size.y - 0.2f) / 3f + 0.02f;
                PropKit.Model(shelf.transform, "Товар", model, new Vector3(b.min.x + b.size.x * (0.2f + 0.3f * k), y, b.center.z), model.StartsWith("food") ? 0.12f : 0.28f, (float)c.rnd.NextDouble() * 360f, false);
            }
        Container(c, shelf, 'h', "стеллаж", "shop");
    }

    static void Counter(Ctx c, Transform root, int i, int j)
    {
        var go = Box(root, "Прилавок", P(c, i, j, FloorY + 0.5f), new Vector3(Cell, 1f, 0.7f), "PaintedWood", true);
        Box(go.transform.parent, "Столешница", P(c, i, j, FloorY + 1.02f), new Vector3(Cell + 0.04f, 0.04f, 0.8f), "Linoleum", false);
        if (c.rnd.NextDouble() < 0.5)
            PropKit.Model(root, "Весы", "metal_jug", P(c, i, j, FloorY + 1.04f), 0.25f, 0f, false);
        Container(c, go, 'Q', "прилавок", "shop");
    }

    static void Locker(Ctx c, Transform root, int i, int j)
    {
        Vector3 toWall = WallDir(c, i, j);
        Vector3 facing = toWall == Vector3.zero ? Vector3.forward : -toWall;
        var go = new GameObject("Железный шкафчик");
        go.transform.SetParent(root, false);
        go.transform.localPosition = P(c, i, j, FloorY) + toWall * (Cell / 2f - T / 2f - 0.26f);
        go.transform.localRotation = Quaternion.Euler(0f, YawOf(facing), 0f);
        Box(go.transform, "Корпус", new Vector3(0f, 0.95f, 0f), new Vector3(0.55f, 1.9f, 0.5f), "Locker", true);
        var hinge = new GameObject("Петли").transform;
        hinge.SetParent(go.transform, false);
        hinge.localPosition = new Vector3(-0.27f, 0f, 0.25f);
        Box(hinge, "Дверца", new Vector3(0.27f, 0.95f, 0.012f), new Vector3(0.53f, 1.85f, 0.025f), "Locker", false);
        for (int k = 0; k < 4; k++)
            Box(hinge, "Жалюзи", new Vector3(0.27f, 1.55f + k * 0.06f, 0.03f), new Vector3(0.3f, 0.02f, 0.01f), "Tire", false);
        Box(hinge, "Ручка", new Vector3(0.48f, 1.0f, 0.04f), new Vector3(0.03f, 0.14f, 0.03f), "Chrome", false);
        Container(c, go, 'L', "железный шкафчик", "locker", hinge, new Vector3(0f, -110f, 0f));
    }

    // ---------------------------------------------------------------- коробка

    static GameObject Box(Transform parent, string name, Vector3 localPos, Vector3 size, string material, bool collider, Quaternion? rotation = null)
    {
        var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
        go.name = name;
        go.transform.SetParent(parent, false);
        go.transform.localPosition = localPos;
        go.transform.localRotation = rotation ?? Quaternion.identity;
        go.transform.localScale = size;
        var mat = M(material);
        go.GetComponent<Renderer>().sharedMaterial = mat;
        TextureScale(go, mat);
        if (!collider)
            Object.DestroyImmediate(go.GetComponent<Collider>());
        return go;
    }
}
