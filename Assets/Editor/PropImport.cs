using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;

// Импорт моделей Poly Haven из Assets/Resources/Props/<id>/ и текстур ambientCG из
// Assets/Art/Surfaces/<id>/. У каждой модели один набор карт: <id>_albedo, <id>_normal
// и <id>_mask (R металл, A гладкость, как ждёт URP Lit). Их собирает из исходных EXR
// скрипт в Blender, а материал <id>.mat лежит рядом с моделью.
public class PropImport : AssetPostprocessor
{
    const string Props = "Assets/Resources/Props/";
    const string Surfaces = "Assets/Art/Surfaces/";

    void OnPreprocessTexture()
    {
        if (!assetPath.StartsWith(Props) && !assetPath.StartsWith(Surfaces))
            return;
        var importer = (TextureImporter)assetImporter;
        string name = Path.GetFileNameWithoutExtension(assetPath);
        if (name.EndsWith("_normal") || name.EndsWith("_NormalGL"))
            importer.textureType = TextureImporterType.NormalMap;
        else if (name.EndsWith("_mask") || name.EndsWith("_Roughness") || name.EndsWith("_Metalness"))
            importer.sRGBTexture = false;
        importer.maxTextureSize = 1024;
        importer.anisoLevel = 4;
    }

    void OnPreprocessModel()
    {
        if (!assetPath.StartsWith(Props))
            return;
        var importer = (ModelImporter)assetImporter;
        importer.importAnimation = false;
        importer.importCameras = false;
        importer.importLights = false;
        importer.animationType = ModelImporterAnimationType.None;
        importer.materialImportMode = ModelImporterMaterialImportMode.ImportStandard;
        // Вершины нужны в игре: WeaponHolder по форме модели находит приклад и рукоять.
        importer.isReadable = true;
    }

    // Материалы с картами модели и подмена ими материалов из FBX.
    // Вызывается перед сборкой сцен: при импорте модели текстуры могут быть ещё не готовы.
    public static void Setup()
    {
        foreach (string dir in Directory.GetDirectories(Props))
        {
            string id = Path.GetFileName(dir);
            string folder = Props + id;
            // Наборы карт: <набор>_albedo. У простой модели один набор с её именем,
            // у составной (карабин, рация, лампа) — по набору на материал из FBX.
            var sets = new List<string>();
            foreach (string f in Directory.GetFiles(dir))
            {
                string n = Path.GetFileNameWithoutExtension(f);
                if (n.EndsWith("_albedo") && (f.EndsWith(".jpg") || f.EndsWith(".png")))
                    sets.Add(n.Substring(0, n.Length - "_albedo".Length));
            }
            if (sets.Count == 0)
                continue;
            var materials = new Dictionary<string, Material>();
            foreach (string set in sets)
                materials[set] = SetMaterial(folder, set);
            Remap($"{folder}/{id}.fbx", materials, sets.Contains(id) ? id : sets[0]);
        }
        AssetDatabase.SaveAssets();
    }

    static Material SetMaterial(string folder, string set)
    {
        string matPath = $"{folder}/{set}.mat";
        var material = AssetDatabase.LoadAssetAtPath<Material>(matPath);
        if (material == null)
        {
            material = new Material(Shader.Find("Universal Render Pipeline/Lit"));
            AssetDatabase.CreateAsset(material, matPath);
        }
        var albedo = Load(folder, set + "_albedo");
        var normal = Load(folder, set + "_normal");
        var mask = Load(folder, set + "_mask");
        material.shader = Shader.Find("Universal Render Pipeline/Lit");
        material.color = Color.white;
        material.SetTexture("_BaseMap", albedo);
        if (normal != null)
        {
            material.SetTexture("_BumpMap", normal);
            material.EnableKeyword("_NORMALMAP");
        }
        if (mask != null)
        {
            material.SetTexture("_MetallicGlossMap", mask);
            material.SetFloat("_Smoothness", 1f);
            material.EnableKeyword("_METALLICSPECGLOSSMAP");
        }
        // Трава, куст, решётки генератора и печки: альфа в albedo.
        bool cutout = albedo != null && AssetDatabase.GetAssetPath(albedo).EndsWith(".png");
        // Стекло лампы и огонь — прозрачные, а не вырезанные.
        bool glass = set.EndsWith("_glass") || set.EndsWith("_flame");
        material.SetFloat("_Surface", glass ? 1f : 0f);
        if (glass)
        {
            material.SetFloat("_SrcBlend", (float)UnityEngine.Rendering.BlendMode.SrcAlpha);
            material.SetFloat("_DstBlend", (float)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
            material.SetFloat("_ZWrite", 0f);
            material.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            material.renderQueue = (int)UnityEngine.Rendering.RenderQueue.Transparent;
            cutout = false;
        }
        material.SetFloat("_AlphaClip", cutout ? 1f : 0f);
        material.SetFloat("_Cutoff", 0.5f);
        if (cutout)
            material.EnableKeyword("_ALPHATEST_ON");
        else
            material.DisableKeyword("_ALPHATEST_ON");
        // Листья и трава из плоскостей: видны с обеих сторон.
        material.SetFloat("_Cull", cutout ? 0f : 2f);
        material.doubleSidedGI = cutout;
        // Трава рисуется деталями Terrain с инстансингом, остальное тоже выигрывает.
        material.enableInstancing = true;
        EditorUtility.SetDirty(material);
        return material;
    }

    // Каждому материалу FBX — набор с самым длинным совпадающим началом имени.
    static void Remap(string fbx, Dictionary<string, Material> sets, string fallback)
    {
        if (AssetImporter.GetAtPath(fbx) is not ModelImporter importer)
            return;
        var names = new HashSet<string>();
        foreach (var key in importer.GetExternalObjectMap().Keys)
            if (key.type == typeof(Material))
                names.Add(key.name);
        foreach (var asset in AssetDatabase.LoadAllAssetsAtPath(fbx))
            if (asset is Material embedded)
                names.Add(embedded.name);
        bool changed = false;
        var map = importer.GetExternalObjectMap();
        foreach (string name in names)
        {
            string best = null;
            foreach (string set in sets.Keys)
                if (name.StartsWith(set) && (best == null || set.Length > best.Length))
                    best = set;
            var material = sets[best ?? fallback];
            var key = new AssetImporter.SourceAssetIdentifier(typeof(Material), name);
            if (map.TryGetValue(key, out var current) && current == material)
                continue;
            importer.AddRemap(key, material);
            changed = true;
        }
        if (changed)
            importer.SaveAndReimport();
    }

    static Texture2D Load(string folder, string name)
    {
        foreach (string ext in new[] { ".jpg", ".png" })
        {
            var t = AssetDatabase.LoadAssetAtPath<Texture2D>($"{folder}/{name}{ext}");
            if (t != null)
                return t;
        }
        return null;
    }
}
