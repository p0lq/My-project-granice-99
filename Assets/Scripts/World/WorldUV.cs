using System.Collections.Generic;
using UnityEngine;

// Текстура по реальному размеру. У примитивов Unity развёртка 0..1 на каждую грань,
// и на стене 8 м кирпич растягивается до размера двери. Здесь развёртка пересчитывается
// проекцией с трёх сторон (по нормали грани) в метрах: tile метров на один повтор текстуры.
// Одинаковые сочетания «сетка + размер» делят одну пересчитанную сетку.
[RequireComponent(typeof(MeshFilter))]
public class WorldUV : MonoBehaviour
{
    [Tooltip("Сколько метров занимает один повтор текстуры")]
    [SerializeField] float tile = 2f;

    static readonly Dictionary<string, Mesh> cache = new();

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetOnPlay() => cache.Clear();

    public void SetTile(float meters) => tile = meters;

    void Awake()
    {
        var filter = GetComponent<MeshFilter>();
        var source = filter.sharedMesh;
        if (source == null || !source.isReadable)
            return;
        Vector3 s = transform.lossyScale;
        string key = $"{source.GetEntityId()}:{s.x:0.##}:{s.y:0.##}:{s.z:0.##}:{tile:0.##}";
        if (!cache.TryGetValue(key, out var mesh))
        {
            mesh = Instantiate(source);
            mesh.name = source.name + " (развёртка в метрах)";
            var vertices = mesh.vertices;
            var normals = mesh.normals;
            var uv = new Vector2[vertices.Length];
            for (int i = 0; i < vertices.Length; i++)
            {
                Vector3 v = Vector3.Scale(vertices[i], s) / tile;
                Vector3 n = normals.Length > i ? normals[i] : Vector3.up;
                n = new Vector3(Mathf.Abs(n.x), Mathf.Abs(n.y), Mathf.Abs(n.z));
                uv[i] = n.x >= n.y && n.x >= n.z ? new Vector2(v.z, v.y)
                      : n.y >= n.z ? new Vector2(v.x, v.z)
                      : new Vector2(v.x, v.y);
            }
            mesh.uv = uv;
            cache[key] = mesh;
        }
        filter.sharedMesh = mesh;
    }
}
