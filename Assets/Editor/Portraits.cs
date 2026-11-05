using System.IO;
using UnityEditor;
using UnityEngine;

// Портрет жителя для окна диалога: снимок головы и плеч его модели в сцене,
// на тёплом фоне с боковым светом. Assets/Resources/Portraits/<id диалога>.png.
public static class Portraits
{
    const int Size = 256;

    public static void Render(string id, Transform npc)
    {
        const int layer = 29;
        var originalLayers = new System.Collections.Generic.Dictionary<GameObject, int>();
        foreach (var t in npc.GetComponentsInChildren<Transform>(true))
        {
            originalLayers[t.gameObject] = t.gameObject.layer;
            t.gameObject.layer = layer;
        }

        // Подпись с именем над жителем в кадр не берём.
        var hidden = new System.Collections.Generic.List<GameObject>();
        foreach (var label in npc.GetComponentsInChildren<TextMesh>())
        {
            hidden.Add(label.gameObject);
            label.gameObject.SetActive(false);
        }
        // Высота головы: верх рендеров минус немного.
        var b = new Bounds(npc.position + Vector3.up, Vector3.zero);
        foreach (var r in npc.GetComponentsInChildren<Renderer>())
            b.Encapsulate(r.bounds);
        Vector3 head = new Vector3(npc.position.x, b.max.y - 0.2f, npc.position.z);

        var go = new GameObject("Камера портрета") { hideFlags = HideFlags.HideAndDontSave };
        var cam = go.AddComponent<Camera>();
        cam.cullingMask = 1 << layer;
        cam.clearFlags = CameraClearFlags.SolidColor;
        cam.backgroundColor = new Color(0.32f, 0.24f, 0.16f);
        cam.fieldOfView = 24f;
        cam.transform.position = head + npc.forward * 1.6f + npc.right * 0.25f + Vector3.up * 0.05f;
        cam.transform.LookAt(head - Vector3.up * 0.08f);

        var keyGo = new GameObject("Свет портрета") { hideFlags = HideFlags.HideAndDontSave };
        var key = keyGo.AddComponent<Light>();
        key.type = LightType.Point;
        key.range = 5f;
        key.intensity = 3f;
        key.color = new Color(1f, 0.9f, 0.75f);
        key.cullingMask = 1 << layer;
        keyGo.transform.position = head + npc.forward * 1.2f + npc.right * 1f + Vector3.up * 0.6f;

        var ambient = RenderSettings.ambientLight;
        RenderSettings.ambientLight = new Color(0.45f, 0.4f, 0.36f);
        var rt = new RenderTexture(Size, Size, 24);
        cam.targetTexture = rt;
        cam.Render();
        RenderTexture.active = rt;
        var image = new Texture2D(Size, Size, TextureFormat.RGB24, false);
        image.ReadPixels(new Rect(0, 0, Size, Size), 0, 0);
        image.Apply();
        RenderTexture.active = null;
        RenderSettings.ambientLight = ambient;
        cam.targetTexture = null;
        Object.DestroyImmediate(rt);
        Object.DestroyImmediate(go);
        Object.DestroyImmediate(keyGo);
        foreach (var pair in originalLayers)
            pair.Key.layer = pair.Value;
        foreach (var go2 in hidden)
            go2.SetActive(true);

        MeshKit.EnsureFolder("Assets/Resources/Portraits");
        string path = $"Assets/Resources/Portraits/{id}.png";
        File.WriteAllBytes(path, image.EncodeToPNG());
        Object.DestroyImmediate(image);
        AssetDatabase.ImportAsset(path);
    }
}
