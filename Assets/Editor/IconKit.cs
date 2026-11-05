using System.IO;
using UnityEditor;
using UnityEngine;

// Иконки инвентаря: каждый предмет из items.json снимается в три четверти сверху на прозрачном
// фоне — модель Poly Haven (PropModels) или фигурка ItemShapes. Assets/Resources/Icons/<id>.png.
public static class IconKit
{
    const int Size = 128;
    const int Layer = 28;
    const string Folder = "Assets/Resources/Icons";

    [MenuItem("Граница-99/Нарисовать иконки предметов", priority = 30)]
    public static void RenderAll()
    {
        PropImport.Setup();
        MeshKit.EnsureFolder(Folder);
        var stage = new GameObject("Сцена иконок") { hideFlags = HideFlags.HideAndDontSave };
        stage.transform.position = new Vector3(0f, -1000f, 0f);
        var camGo = new GameObject("Камера иконок") { hideFlags = HideFlags.HideAndDontSave };
        var cam = camGo.AddComponent<Camera>();
        cam.orthographic = true;
        cam.clearFlags = CameraClearFlags.SolidColor;
        cam.backgroundColor = new Color(0f, 0f, 0f, 0f);
        cam.cullingMask = 1 << Layer;
        cam.nearClipPlane = 0.01f;
        cam.farClipPlane = 20f;
        cam.allowHDR = false;
        cam.allowMSAA = true;
        var lights = new[] { MakeLight(new Vector3(1f, 2f, -1.5f), 2.2f), MakeLight(new Vector3(-1.5f, 1f, -0.5f), 0.9f), MakeLight(new Vector3(0f, 1.5f, 1.5f), 0.7f) };
        var ambient = RenderSettings.ambientLight;
        var ambientMode = RenderSettings.ambientMode;
        RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Flat;
        RenderSettings.ambientLight = new Color(0.55f, 0.53f, 0.5f);
        var rt = new RenderTexture(Size, Size, 24, RenderTextureFormat.ARGB32) { antiAliasing = 4 };
        cam.targetTexture = rt;

        int count = 0;
        foreach (string id in GameData.Items.Keys)
        {
            var holder = PropModels.HasItemModel(id) ? PropModels.ForItem(id, stage.transform) : ItemShapes.Build(id, stage.transform);
            if (holder == null)
                continue;
            holder.transform.localPosition = Vector3.zero;
            // Длинные предметы (оружие) кладём по диагонали, остальные чуть поворачиваем.
            var b0 = Bounds(holder);
            bool tall = b0.size.y > Mathf.Max(b0.size.x, b0.size.z) * 1.6f;
            holder.transform.localRotation = tall ? Quaternion.Euler(0f, 0f, -55f) : Quaternion.Euler(0f, 25f, 0f);
            foreach (var t in holder.GetComponentsInChildren<Transform>(true))
                t.gameObject.layer = Layer;
            var b = Bounds(holder);
            float extent = Mathf.Max(b.extents.x, b.extents.y, b.extents.z);
            cam.orthographicSize = extent * 1.25f;
            cam.transform.position = b.center + Quaternion.Euler(32f, -30f, 0f) * Vector3.back * (extent * 4f + 1f);
            cam.transform.LookAt(b.center);
            foreach (var l in lights)
                l.transform.position = b.center + l.transform.position.normalized * (extent * 3f + 0.5f);

            cam.Render();
            RenderTexture.active = rt;
            var image = new Texture2D(Size, Size, TextureFormat.RGBA32, false);
            image.ReadPixels(new Rect(0, 0, Size, Size), 0, 0);
            image.Apply();
            RenderTexture.active = null;
            string path = $"{Folder}/{id}.png";
            File.WriteAllBytes(path, image.EncodeToPNG());
            Object.DestroyImmediate(image);
            Object.DestroyImmediate(holder);
            count++;
        }

        cam.targetTexture = null;
        Object.DestroyImmediate(rt);
        Object.DestroyImmediate(camGo);
        foreach (var l in lights)
            Object.DestroyImmediate(l.gameObject);
        Object.DestroyImmediate(stage);
        RenderSettings.ambientLight = ambient;
        RenderSettings.ambientMode = ambientMode;
        AssetDatabase.Refresh();
        foreach (string id in GameData.Items.Keys)
        {
            var importer = AssetImporter.GetAtPath($"{Folder}/{id}.png") as TextureImporter;
            if (importer == null) continue;
            importer.alphaIsTransparency = true;
            importer.mipmapEnabled = false;
            importer.textureCompression = TextureImporterCompression.Uncompressed;
            importer.SaveAndReimport();
        }
        Debug.Log($"Нарисовано иконок: {count}");
    }

    static Light MakeLight(Vector3 dir, float intensity)
    {
        var go = new GameObject("Свет иконки") { hideFlags = HideFlags.HideAndDontSave };
        go.transform.position = dir;
        var l = go.AddComponent<Light>();
        l.type = LightType.Point;
        l.intensity = intensity;
        l.range = 50f;
        l.color = new Color(1f, 0.96f, 0.9f);
        return l;
    }

    static Bounds Bounds(GameObject go)
    {
        var rs = go.GetComponentsInChildren<Renderer>();
        var b = rs.Length > 0 ? rs[0].bounds : new Bounds(go.transform.position, Vector3.one * 0.1f);
        foreach (var r in rs) b.Encapsulate(r.bounds);
        return b;
    }
}
