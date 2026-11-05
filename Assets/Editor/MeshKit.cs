using System.IO;
using UnityEditor;
using UnityEngine;

// Сетки, которых нет среди примитивов Unity: треугольная призма для фронтонов и скатов.
// Сохраняются ассетами в Assets/Art/Generated, чтобы сцена ссылалась на них после пересборки.
public static class MeshKit
{
    const string Folder = "Assets/Art/Generated";

    // Треугольная призма: основание по X от −0,5 до 0,5 на высоте 0, вершина (0, 1), глубина по Z.
    public static Mesh Prism()
    {
        string path = $"{Folder}/Prism.asset";
        var mesh = AssetDatabase.LoadAssetAtPath<Mesh>(path);
        if (mesh != null)
            return mesh;
        EnsureFolder(Folder);
        mesh = new Mesh { name = "Призма" };
        Vector3 a = new(-0.5f, 0f, -0.5f), b = new(0.5f, 0f, -0.5f), c = new(0f, 1f, -0.5f);
        Vector3 a2 = new(-0.5f, 0f, 0.5f), b2 = new(0.5f, 0f, 0.5f), c2 = new(0f, 1f, 0.5f);
        var v = new System.Collections.Generic.List<Vector3>();
        var t = new System.Collections.Generic.List<int>();
        var uv = new System.Collections.Generic.List<Vector2>();
        void Face(params Vector3[] p)
        {
            int start = v.Count;
            v.AddRange(p);
            foreach (var q in p) uv.Add(new Vector2(q.x + q.z, q.y));
            for (int i = 1; i < p.Length - 1; i++) { t.Add(start); t.Add(start + i); t.Add(start + i + 1); }
        }
        Face(a, c, b);          // передний треугольник
        Face(a2, b2, c2);       // задний
        Face(a, a2, c2, c);     // левый скат
        Face(b, c, c2, b2);     // правый скат
        Face(a, b, b2, a2);     // низ
        mesh.SetVertices(v);
        mesh.SetTriangles(t, 0);
        mesh.SetUVs(0, uv);
        mesh.RecalculateNormals();
        mesh.RecalculateBounds();
        mesh.RecalculateTangents();
        AssetDatabase.CreateAsset(mesh, path);
        return mesh;
    }

    // Папка должна быть известна базе ассетов, иначе CreateAsset откажет.
    public static void EnsureFolder(string path)
    {
        if (AssetDatabase.IsValidFolder(path))
            return;
        string parent = Path.GetDirectoryName(path).Replace('\\', '/');
        EnsureFolder(parent);
        AssetDatabase.CreateFolder(parent, Path.GetFileName(path));
    }

    public static GameObject PrismObject(string name, Transform parent, Vector3 localPos, Vector3 size, Material material, Vector3 euler = default, bool collider = false)
    {
        var go = new GameObject(name);
        go.transform.SetParent(parent, false);
        go.transform.localPosition = localPos;
        go.transform.localRotation = Quaternion.Euler(euler);
        go.transform.localScale = size;
        go.AddComponent<MeshFilter>().sharedMesh = Prism();
        go.AddComponent<MeshRenderer>().sharedMaterial = material;
        SceneBuildKit.TextureScale(go, material);
        if (collider)
            go.AddComponent<MeshCollider>().sharedMesh = Prism();
        return go;
    }
}
