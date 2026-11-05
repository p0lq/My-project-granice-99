using UnityEngine;

// Течение реки: карта нормалей ряби медленно сдвигается вдоль русла (ось V развёртки).
[RequireComponent(typeof(Renderer))]
public class WaterFlow : MonoBehaviour
{
    [SerializeField] float speed = 0.04f;

    Material material;

    void Start() => material = GetComponent<Renderer>().material;

    void Update()
    {
        if (material != null)
            material.SetTextureOffset("_BumpMap", new Vector2(Time.time * speed * 0.2f, -Time.time * speed));
    }
}
