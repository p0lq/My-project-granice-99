using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

// Земля района как Terrain Unity: высоты (русло реки с пологими берегами, высохшее русло),
// раскраска текстурами вместо плоских плашек (грунт улиц и дворов, песок, солончак, щебень)
// и степная трава деталями Terrain. Мир собран на высоте 0, поэтому Terrain стоит на −Base:
// ровная степь — ровно 0, вниз идут только русла.
public class VillageTerrain
{
    public const float Base = 2f;
    const float HeightRange = 4f;
    const int HeightRes = 513;
    const int SplatRes = 512;
    const int DetailRes = 320;

    public enum Layer { Ground, Dirt, Sand, Salt, Gravel }

    static readonly (string tex, float tile)[] Layers =
    {
        ("Ground109", 5f), ("Ground062S", 4f), ("Ground054", 5f), ("Ground033", 6f), ("Gravel023", 3f),
    };

    readonly float size, origin;
    readonly float[,] heights = new float[HeightRes, HeightRes];
    readonly float[,,] splat = new float[SplatRes, SplatRes, Layers.Length];
    readonly bool[,] noGrass = new bool[DetailRes, DetailRes];

    public VillageTerrain(float size)
    {
        this.size = size;
        origin = -size / 2f;
        for (int y = 0; y < HeightRes; y++)
            for (int x = 0; x < HeightRes; x++)
                heights[y, x] = Base / HeightRange;
        for (int y = 0; y < SplatRes; y++)
            for (int x = 0; x < SplatRes; x++)
                splat[y, x, 0] = 1f;
    }

    // ---------------------------------------------------------------- высоты

    // Высота земли в точке мира (0 — ровная степь, меньше нуля — русло).
    public float Height(float wx, float wz)
    {
        float fx = (wx - origin) / size * (HeightRes - 1), fz = (wz - origin) / size * (HeightRes - 1);
        int x = Mathf.Clamp((int)fx, 0, HeightRes - 2), z = Mathf.Clamp((int)fz, 0, HeightRes - 2);
        float tx = fx - x, tz = fz - z;
        float h = Mathf.Lerp(Mathf.Lerp(heights[z, x], heights[z, x + 1], tx), Mathf.Lerp(heights[z + 1, x], heights[z + 1, x + 1], tx), tz);
        return h * HeightRange - Base;
    }

    public Vector3 OnGround(Vector3 p) => new Vector3(p.x, Height(p.x, p.z), p.z);

    // Опустить землю вдоль кривой: depth — глубина по центру, flat — полуширина дна,
    // bank — ширина откоса. path возвращает точку центра по параметру t (0..1).
    public void Carve(System.Func<float, Vector2> path, int steps, float depth, float flat, float bank)
    {
        var pts = new Vector2[steps + 1];
        for (int i = 0; i <= steps; i++)
            pts[i] = path(i / (float)steps);
        float reach = flat + bank;
        for (int y = 0; y < HeightRes; y++)
        {
            float wz = origin + y / (float)(HeightRes - 1) * size;
            for (int x = 0; x < HeightRes; x++)
            {
                float wx = origin + x / (float)(HeightRes - 1) * size;
                float d = Distance(pts, new Vector2(wx, wz), reach);
                if (d >= reach)
                    continue;
                float k = d <= flat ? 1f : 1f - Mathf.SmoothStep(0f, 1f, (d - flat) / bank);
                float h = (Base - depth * k) / HeightRange;
                heights[y, x] = Mathf.Min(heights[y, x], h);
            }
        }
    }

    static float Distance(Vector2[] pts, Vector2 p, float cut)
    {
        float best = float.MaxValue;
        for (int i = 0; i < pts.Length - 1; i++)
        {
            Vector2 a = pts[i], b = pts[i + 1];
            if (Mathf.Min(a.x, b.x) - cut > p.x || Mathf.Max(a.x, b.x) + cut < p.x || Mathf.Min(a.y, b.y) - cut > p.y || Mathf.Max(a.y, b.y) + cut < p.y)
                continue;
            Vector2 ab = b - a;
            float t = Mathf.Clamp01(Vector2.Dot(p - a, ab) / Mathf.Max(1e-6f, ab.sqrMagnitude));
            best = Mathf.Min(best, Vector2.Distance(p, a + ab * t));
        }
        return best;
    }

    // ---------------------------------------------------------------- раскраска

    // Повёрнутый прямоугольник с мягким краем soft метров.
    public void PaintRect(Vector3 center, Vector2 sz, float yaw, Layer layer, float soft = 1.2f, bool clearGrass = true)
    {
        float r = yaw * Mathf.Deg2Rad, cos = Mathf.Cos(r), sin = Mathf.Sin(r);
        float reach = (sz.magnitude / 2f) + soft;
        Paint(center, reach, layer, clearGrass, (dx, dz) =>
        {
            float lx = Mathf.Abs(dx * cos - dz * sin) - sz.x / 2f, lz = Mathf.Abs(dx * sin + dz * cos) - sz.y / 2f;
            float outside = Mathf.Max(lx, lz);
            return outside <= 0f ? 1f : 1f - Mathf.Clamp01(outside / soft);
        });
    }

    public void PaintEllipse(Vector3 center, Vector2 sz, float yaw, Layer layer, float soft = 2f)
    {
        float r = yaw * Mathf.Deg2Rad, cos = Mathf.Cos(r), sin = Mathf.Sin(r);
        Paint(center, Mathf.Max(sz.x, sz.y) / 2f + soft, layer, false, (dx, dz) =>
        {
            float lx = (dx * cos - dz * sin) / (sz.x / 2f), lz = (dx * sin + dz * cos) / (sz.y / 2f);
            float e = Mathf.Sqrt(lx * lx + lz * lz);
            return e <= 1f ? 1f : 1f - Mathf.Clamp01((e - 1f) * Mathf.Max(sz.x, sz.y) / 2f / soft);
        });
    }

    public void PaintRoad(Vector3 a, Vector3 b, float width, Layer layer)
    {
        Vector3 d = b - a;
        PaintRect((a + b) / 2f, new Vector2(width, d.magnitude), Mathf.Atan2(d.x, d.z) * Mathf.Rad2Deg, layer, 1f);
    }

    public void PaintAlong(System.Func<float, Vector2> path, int steps, float width, Layer layer, float soft = 2f)
    {
        var pts = new Vector2[steps + 1];
        for (int i = 0; i <= steps; i++)
            pts[i] = path(i / (float)steps);
        for (int y = 0; y < SplatRes; y++)
        {
            float wz = origin + (y + 0.5f) / SplatRes * size;
            for (int x = 0; x < SplatRes; x++)
            {
                float wx = origin + (x + 0.5f) / SplatRes * size;
                float d = Distance(pts, new Vector2(wx, wz), width / 2f + soft);
                if (d >= width / 2f + soft)
                    continue;
                Blend(y, x, layer, d <= width / 2f ? 1f : 1f - (d - width / 2f) / soft);
            }
        }
    }

    void Paint(Vector3 center, float reach, Layer layer, bool clearGrass, System.Func<float, float, float> weight)
    {
        int x0 = Mathf.Max(0, (int)((center.x - reach - origin) / size * SplatRes)), x1 = Mathf.Min(SplatRes - 1, (int)((center.x + reach - origin) / size * SplatRes) + 1);
        int y0 = Mathf.Max(0, (int)((center.z - reach - origin) / size * SplatRes)), y1 = Mathf.Min(SplatRes - 1, (int)((center.z + reach - origin) / size * SplatRes) + 1);
        for (int y = y0; y <= y1; y++)
            for (int x = x0; x <= x1; x++)
            {
                float wx = origin + (x + 0.5f) / SplatRes * size, wz = origin + (y + 0.5f) / SplatRes * size;
                float w = weight(wx - center.x, wz - center.z);
                if (w > 0f)
                    Blend(y, x, layer, w);
            }
        if (clearGrass)
            NoGrass(center, reach);
    }

    void Blend(int y, int x, Layer layer, float w)
    {
        int l = (int)layer;
        for (int i = 0; i < Layers.Length; i++)
            splat[y, x, i] *= 1f - w;
        splat[y, x, l] += w;
    }

    // Где не растёт трава: дороги, дворы, постройки.
    public void NoGrass(Vector3 center, float radius)
    {
        int x0 = Mathf.Max(0, (int)((center.x - radius - origin) / size * DetailRes)), x1 = Mathf.Min(DetailRes - 1, (int)((center.x + radius - origin) / size * DetailRes) + 1);
        int y0 = Mathf.Max(0, (int)((center.z - radius - origin) / size * DetailRes)), y1 = Mathf.Min(DetailRes - 1, (int)((center.z + radius - origin) / size * DetailRes) + 1);
        for (int y = y0; y <= y1; y++)
            for (int x = x0; x <= x1; x++)
                noGrass[y, x] = true;
    }

    // ---------------------------------------------------------------- сборка

    public Terrain Build(System.Random rnd)
    {
        const string folder = "Assets/Art/Generated/Terrain";
        MeshKit.EnsureFolder(folder);
        var data = new TerrainData { heightmapResolution = HeightRes, alphamapResolution = SplatRes, baseMapResolution = 512 };
        data.size = new Vector3(size, HeightRange, size);
        data.SetHeights(0, 0, heights);

        var layers = new TerrainLayer[Layers.Length];
        for (int i = 0; i < Layers.Length; i++)
        {
            var (tex, tile) = Layers[i];
            string path = $"{folder}/{tex}.terrainlayer";
            var layer = AssetDatabase.LoadAssetAtPath<TerrainLayer>(path);
            if (layer == null)
            {
                layer = new TerrainLayer();
                AssetDatabase.CreateAsset(layer, path);
            }
            layer.diffuseTexture = AssetDatabase.LoadAssetAtPath<Texture2D>($"Assets/Art/Surfaces/{tex}/{tex}_1K-JPG_Color.jpg");
            layer.normalMapTexture = AssetDatabase.LoadAssetAtPath<Texture2D>($"Assets/Art/Surfaces/{tex}/{tex}_1K-JPG_NormalGL.jpg");
            layer.tileSize = new Vector2(tile, tile);
            layer.smoothness = 0.05f;
            EditorUtility.SetDirty(layer);
            layers[i] = layer;
        }
        data.terrainLayers = layers;
        data.SetAlphamaps(0, 0, splat);

        // Трава: пучки из генератора деталями Terrain (рисуются инстансингом, без объектов в сцене).
        var protos = new List<DetailPrototype>();
        foreach (string id in new[] { "grass_dry", "grass_tuft" })
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>($"Assets/Resources/Props/{id}/{id}.fbx");
            if (prefab == null) continue;
            protos.Add(new DetailPrototype
            {
                usePrototypeMesh = true, prototype = prefab, renderMode = DetailRenderMode.VertexLit, useInstancing = true,
                minWidth = 0.8f, maxWidth = 1.4f, minHeight = 0.7f, maxHeight = 1.3f, noiseSpread = 0.3f,
                healthyColor = Color.white, dryColor = new Color(0.9f, 0.85f, 0.7f),
            });
        }
        data.detailPrototypes = protos.ToArray();
        data.SetDetailResolution(DetailRes, 16);
        for (int p = 0; p < protos.Count; p++)
        {
            var layer = new int[DetailRes, DetailRes];
            for (int y = 0; y < DetailRes; y++)
                for (int x = 0; x < DetailRes; x++)
                {
                    if (noGrass[y, x]) continue;
                    float wx = origin + (x + 0.5f) / DetailRes * size, wz = origin + (y + 0.5f) / DetailRes * size;
                    // Пятнами: шум Перлина, ближе к воде гуще, на солончаке не растёт.
                    float n = Mathf.PerlinNoise(wx * 0.05f + p * 7f, wz * 0.05f);
                    float h = Height(wx, wz);
                    float chance = Mathf.Clamp01((n - 0.45f) * 1.4f) * (h < -0.2f ? 0.3f : 1f);
                    if (rnd.NextDouble() < chance * 0.5)
                        layer[y, x] = 1;
                }
            data.SetDetailLayer(0, 0, p, layer);
        }
        data.wavingGrassAmount = 0.2f;
        data.wavingGrassSpeed = 0.3f;
        data.wavingGrassTint = Color.white;

        string dataPath = $"{folder}/Village.asset";
        AssetDatabase.DeleteAsset(dataPath);
        AssetDatabase.CreateAsset(data, dataPath);

        var go = Terrain.CreateTerrainGameObject(data);
        go.name = "Земля";
        go.transform.position = new Vector3(origin, -Base, origin);
        var terrain = go.GetComponent<Terrain>();
        var mat = AssetDatabase.LoadAssetAtPath<Material>($"{folder}/TerrainLit.mat");
        if (mat == null)
        {
            mat = new Material(Shader.Find("Universal Render Pipeline/Terrain/Lit"));
            AssetDatabase.CreateAsset(mat, $"{folder}/TerrainLit.mat");
        }
        terrain.materialTemplate = mat;
        terrain.detailObjectDistance = 70f;
        terrain.detailObjectDensity = 1f;
        terrain.basemapDistance = 120f;
        terrain.heightmapPixelError = 3f;
        return terrain;
    }
}
