using System.IO;
using UnityEditor;
using UnityEngine;

// Текстуры, которые рисуются кодом: ковры на стену и на пол (узор «гёль» туркменских
// и казахских ковров: красное поле, ряды восьмиугольников, кайма с ромбами).
// Как графика старой игры, только в PNG: Assets/Art/Generated/Rug_<n>.png.
public static class TextureKit
{
    const string Folder = "Assets/Art/Generated";

    static readonly Color[][] Palettes =
    {
        new[] { new Color(0.55f, 0.08f, 0.07f), new Color(0.12f, 0.12f, 0.3f), new Color(0.9f, 0.82f, 0.62f), new Color(0.85f, 0.45f, 0.12f) },
        new[] { new Color(0.16f, 0.18f, 0.38f), new Color(0.6f, 0.1f, 0.1f), new Color(0.92f, 0.86f, 0.7f), new Color(0.2f, 0.45f, 0.35f) },
        new[] { new Color(0.45f, 0.12f, 0.18f), new Color(0.08f, 0.08f, 0.1f), new Color(0.85f, 0.75f, 0.5f), new Color(0.7f, 0.25f, 0.1f) },
    };

    public static Material Rug(int variant)
    {
        variant = Mathf.Abs(variant) % Palettes.Length;
        string matPath = $"{Folder}/Rug_{variant}.mat";
        var mat = AssetDatabase.LoadAssetAtPath<Material>(matPath);
        if (mat != null)
            return mat;
        MeshKit.EnsureFolder(Folder);
        string texPath = $"{Folder}/Rug_{variant}.png";
        File.WriteAllBytes(texPath, Draw(Palettes[variant], variant).EncodeToPNG());
        AssetDatabase.ImportAsset(texPath);
        var tex = AssetDatabase.LoadAssetAtPath<Texture2D>(texPath);
        mat = new Material(Shader.Find("Universal Render Pipeline/Lit"));
        mat.SetTexture("_BaseMap", tex);
        mat.SetFloat("_Smoothness", 0.05f);
        AssetDatabase.CreateAsset(mat, matPath);
        return mat;
    }

    // Штакетник: вертикальные рейки с заострённым верхом и просветами (вырез по альфе).
    // Одна плоскость на секцию забора вместо сотни коробок.
    public static Material Picket(Color wood)
    {
        return Cutout("Picket", wood, (x, y, w, h) =>
        {
            int slat = x % 32;
            if (slat > 22) return 0f;
            float peak = h - 1 - Mathf.Abs(slat - 11) * 1.4f;
            return y < peak ? 1f : 0f;
        }, 128, 256);
    }

    // Сетка-рабица: ромбы из проволоки.
    public static Material Chainlink()
    {
        return Cutout("Chainlink", new Color(0.55f, 0.55f, 0.55f), (x, y, w, h) =>
        {
            int a = (x + y) % 32, b = (x - y + 1024) % 32;
            return a < 3 || b < 3 ? 1f : 0f;
        }, 128, 128);
    }

    static Material Cutout(string name, Color color, System.Func<int, int, int, int, float> alpha, int W, int H)
    {
        string matPath = $"{Folder}/{name}.mat";
        var mat = AssetDatabase.LoadAssetAtPath<Material>(matPath);
        if (mat != null)
            return mat;
        MeshKit.EnsureFolder(Folder);
        var tex = new Texture2D(W, H, TextureFormat.RGBA32, true);
        var rnd = new System.Random(name.Length);
        for (int y = 0; y < H; y++)
            for (int x = 0; x < W; x++)
            {
                float n = 0.85f + 0.3f * (float)rnd.NextDouble();
                // Волокна дерева: полосы вдоль реек.
                float grain = 0.92f + 0.08f * Mathf.Sin(x * 1.7f + Mathf.Sin(y * 0.05f) * 3f);
                var c = color * n * grain;
                c.a = alpha(x, y, W, H);
                tex.SetPixel(x, y, c);
            }
        tex.Apply();
        string texPath = $"{Folder}/{name}.png";
        File.WriteAllBytes(texPath, tex.EncodeToPNG());
        AssetDatabase.ImportAsset(texPath);
        var importer = (TextureImporter)AssetImporter.GetAtPath(texPath);
        importer.alphaIsTransparency = true;
        importer.SaveAndReimport();
        mat = new Material(Shader.Find("Universal Render Pipeline/Lit"));
        mat.SetTexture("_BaseMap", AssetDatabase.LoadAssetAtPath<Texture2D>(texPath));
        mat.SetFloat("_AlphaClip", 1f);
        mat.SetFloat("_Cutoff", 0.5f);
        mat.EnableKeyword("_ALPHATEST_ON");
        mat.SetFloat("_Cull", 0f);
        mat.SetFloat("_Smoothness", 0.1f);
        mat.renderQueue = (int)UnityEngine.Rendering.RenderQueue.AlphaTest;
        AssetDatabase.CreateAsset(mat, matPath);
        return mat;
    }

    // Вода реки: полупрозрачная, гладкая, с картой нормалей ряби (рисуется кодом),
    // которую сдвигает WaterFlow — течение.
    public static Material Water()
    {
        string matPath = $"{Folder}/River.mat";
        var mat = AssetDatabase.LoadAssetAtPath<Material>(matPath);
        if (mat != null)
            return mat;
        MeshKit.EnsureFolder(Folder);
        const int N = 256;
        var tex = new Texture2D(N, N, TextureFormat.RGBA32, true);
        float H(int x, int y)
        {
            float u = x / (float)N * Mathf.PI * 2f, v = y / (float)N * Mathf.PI * 2f;
            return Mathf.Sin(u * 3f + Mathf.Sin(v * 2f)) * 0.5f + Mathf.Sin(v * 5f + u) * 0.3f + Mathf.Sin((u + v) * 7f) * 0.15f;
        }
        for (int y = 0; y < N; y++)
            for (int x = 0; x < N; x++)
            {
                float dx = H((x + 1) % N, y) - H((x + N - 1) % N, y), dy = H(x, (y + 1) % N) - H(x, (y + N - 1) % N);
                var n = new Vector3(-dx * 2f, -dy * 2f, 1f).normalized;
                tex.SetPixel(x, y, new Color(n.x * 0.5f + 0.5f, n.y * 0.5f + 0.5f, n.z * 0.5f + 0.5f, 1f));
            }
        tex.Apply();
        string texPath = $"{Folder}/RiverNormal.png";
        File.WriteAllBytes(texPath, tex.EncodeToPNG());
        AssetDatabase.ImportAsset(texPath);
        var importer = (TextureImporter)AssetImporter.GetAtPath(texPath);
        importer.textureType = TextureImporterType.NormalMap;
        importer.SaveAndReimport();
        mat = new Material(Shader.Find("Universal Render Pipeline/Lit"));
        mat.SetColor("_BaseColor", new Color(0.2f, 0.32f, 0.3f, 0.72f));
        mat.SetTexture("_BumpMap", AssetDatabase.LoadAssetAtPath<Texture2D>(texPath));
        mat.SetTextureScale("_BumpMap", new Vector2(1f, 6f));
        mat.SetFloat("_BumpScale", 0.6f);
        mat.EnableKeyword("_NORMALMAP");
        mat.SetFloat("_Smoothness", 0.92f);
        mat.SetFloat("_Surface", 1f);
        mat.SetFloat("_SrcBlend", (float)UnityEngine.Rendering.BlendMode.SrcAlpha);
        mat.SetFloat("_DstBlend", (float)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
        mat.SetFloat("_ZWrite", 0f);
        mat.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
        mat.renderQueue = 3000;
        AssetDatabase.CreateAsset(mat, matPath);
        return mat;
    }

    // Мягкое пятно для частиц дождя и пыли (шейдер частиц URP, прозрачность).
    public static Material Particle(string name, Color tint, bool additive = false)
    {
        string matPath = $"{Folder}/{name}.mat";
        var mat = AssetDatabase.LoadAssetAtPath<Material>(matPath);
        if (mat != null)
            return mat;
        MeshKit.EnsureFolder(Folder);
        string texPath = $"{Folder}/SoftParticle.png";
        if (!File.Exists(texPath))
        {
            const int N = 64;
            var tex = new Texture2D(N, N, TextureFormat.RGBA32, false);
            for (int y = 0; y < N; y++)
                for (int x = 0; x < N; x++)
                {
                    float d = Vector2.Distance(new Vector2(x, y), new Vector2(N / 2f - 0.5f, N / 2f - 0.5f)) / (N / 2f);
                    float a = Mathf.Clamp01(1f - d);
                    tex.SetPixel(x, y, new Color(1f, 1f, 1f, a * a));
                }
            tex.Apply();
            File.WriteAllBytes(texPath, tex.EncodeToPNG());
            AssetDatabase.ImportAsset(texPath);
            var importer = (TextureImporter)AssetImporter.GetAtPath(texPath);
            importer.alphaIsTransparency = true;
            importer.SaveAndReimport();
        }
        mat = new Material(Shader.Find("Universal Render Pipeline/Particles/Unlit"));
        mat.SetTexture("_BaseMap", AssetDatabase.LoadAssetAtPath<Texture2D>(texPath));
        mat.SetColor("_BaseColor", tint);
        mat.SetFloat("_Surface", 1f);
        mat.SetFloat("_SrcBlend", (float)UnityEngine.Rendering.BlendMode.SrcAlpha);
        mat.SetFloat("_DstBlend", (float)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
        if (additive)
        {
            // Огонь и искры складываются со светом под ними, как настоящее пламя.
            mat.SetFloat("_Blend", 2f);
            mat.SetFloat("_SrcBlend", (float)UnityEngine.Rendering.BlendMode.SrcAlpha);
            mat.SetFloat("_DstBlend", (float)UnityEngine.Rendering.BlendMode.One);
        }
        mat.SetFloat("_ZWrite", 0f);
        mat.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
        mat.renderQueue = 3000;
        AssetDatabase.CreateAsset(mat, matPath);
        return mat;
    }

    static Texture2D Draw(Color[] p, int seed)
    {
        const int W = 256, H = 384;
        var tex = new Texture2D(W, H, TextureFormat.RGB24, true);
        var rnd = new System.Random(seed * 31 + 7);
        Color field = p[0], dark = p[1], light = p[2], accent = p[3];
        for (int y = 0; y < H; y++)
            for (int x = 0; x < W; x++)
            {
                int bx = Mathf.Min(x, W - 1 - x), by = Mathf.Min(y, H - 1 - y);
                int edge = Mathf.Min(bx, by);
                Color c = field;
                if (edge < 6) c = dark;
                else if (edge < 10) c = light;
                else if (edge < 34)
                {
                    // Кайма: цепочка ромбов.
                    int along = bx < by ? y : x;
                    int across = edge - 10;
                    int d = Mathf.Abs((along % 24) - 12) + Mathf.Abs(across - 12);
                    c = d < 7 ? accent : d < 10 ? light : dark;
                }
                else if (edge < 38) c = light;
                else
                {
                    // Поле: ряды «гёлей» — восьмиугольников с крестом внутри.
                    int gx = (x - 38) % 60 - 30, gy = (y - 38) % 77 - 38;
                    float oct = Mathf.Max(Mathf.Abs(gx) * 1.25f, Mathf.Abs(gy)) + (Mathf.Abs(gx) + Mathf.Abs(gy)) * 0.28f;
                    if (oct < 13f) c = (Mathf.Abs(gx) < 2 || Mathf.Abs(gy) < 2) ? light : (gx * gy > 0 ? accent : dark);
                    else if (oct < 17f) c = light;
                    else if (oct < 21f) c = dark;
                }
                // Ворс: лёгкий шум яркости, чтобы ковёр не выглядел пластиковым.
                float n = 0.9f + 0.2f * (float)rnd.NextDouble();
                tex.SetPixel(x, y, c * n);
            }
        tex.Apply();
        return tex;
    }
}
