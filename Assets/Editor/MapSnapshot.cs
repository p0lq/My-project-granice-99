using System.IO;
using UnityEditor;
using UnityEngine;

// Снимок уровня строго сверху для окна карты [M]: Assets/Resources/Map/<имя>.png.
// Делается сборщиком сцены после постройки, поэтому карта всегда совпадает с уровнем.
// Свет на время снимка дневной и ровный, без тумана.
public static class MapSnapshot
{
    const int Resolution = 1024;

    public static void Render(string name, Vector2 center, float size)
    {
        var go = new GameObject("Камера карты") { hideFlags = HideFlags.HideAndDontSave };
        var cam = go.AddComponent<Camera>();
        cam.orthographic = true;
        cam.orthographicSize = size / 2f;
        cam.transform.position = new Vector3(center.x, 150f, center.y);
        cam.transform.rotation = Quaternion.Euler(90f, 0f, 0f);
        cam.clearFlags = CameraClearFlags.SolidColor;
        cam.backgroundColor = new Color(0.55f, 0.5f, 0.4f);
        cam.farClipPlane = 300f;

        bool fog = RenderSettings.fog;
        var ambientMode = RenderSettings.ambientMode;
        var ambient = RenderSettings.ambientLight;
        RenderSettings.fog = false;
        RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Flat;
        RenderSettings.ambientLight = new Color(0.85f, 0.82f, 0.78f);

        var rt = new RenderTexture(Resolution, Resolution, 24);
        cam.targetTexture = rt;
        cam.Render();
        RenderTexture.active = rt;
        var image = new Texture2D(Resolution, Resolution, TextureFormat.RGB24, false);
        image.ReadPixels(new Rect(0, 0, Resolution, Resolution), 0, 0);
        image.Apply();
        RenderTexture.active = null;

        RenderSettings.fog = fog;
        RenderSettings.ambientMode = ambientMode;
        RenderSettings.ambientLight = ambient;
        cam.targetTexture = null;
        Object.DestroyImmediate(rt);
        Object.DestroyImmediate(go);

        MeshKit.EnsureFolder("Assets/Resources/Map");
        string path = $"Assets/Resources/Map/{name}.png";
        File.WriteAllBytes(path, image.EncodeToPNG());
        Object.DestroyImmediate(image);
        AssetDatabase.ImportAsset(path);
        var importer = (TextureImporter)AssetImporter.GetAtPath(path);
        importer.textureType = TextureImporterType.Default;
        importer.mipmapEnabled = false;
        importer.maxTextureSize = Resolution;
        importer.SaveAndReimport();
    }
}
