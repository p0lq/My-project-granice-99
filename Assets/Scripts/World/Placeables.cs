using System.Collections.Generic;
using UnityEngine;

// Объекты, которые ставит крафт. Строятся из моделей Poly Haven (если их нет, из примитивов)
// в реальном размере и запоминаются для сохранения (SaveSystem пишет их тип и место).
public static class Placeables
{
    public class Placed
    {
        public string kind;
        public Vector3 position;
        public GameObject obj;
    }

    public static readonly List<Placed> All = new();

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetOnPlay() => All.Clear();

    public static GameObject Place(string kind, Vector3 position)
    {
        position.y = 0f;
        var root = new GameObject(kind);
        root.transform.position = position;
        switch (kind)
        {
            case "campfire":
                Part(root, PrimitiveType.Cylinder, new Vector3(0f, 0.05f, 0f), new Vector3(1.1f, 0.05f, 1.1f), new Color(0.35f, 0.33f, 0.3f), true);
                Part(root, PrimitiveType.Cube, new Vector3(0f, 0.12f, 0f), new Vector3(0.8f, 0.1f, 0.1f), new Color(0.3f, 0.2f, 0.12f), false).transform.localRotation = Quaternion.Euler(0f, 30f, 0f);
                Part(root, PrimitiveType.Cube, new Vector3(0f, 0.14f, 0f), new Vector3(0.8f, 0.1f, 0.1f), new Color(0.3f, 0.2f, 0.12f), false).transform.localRotation = Quaternion.Euler(0f, -40f, 0f);
                Part(root, PrimitiveType.Sphere, new Vector3(0f, 0.22f, 0f), new Vector3(0.4f, 0.25f, 0.4f), new Color(0.95f, 0.5f, 0.15f), false);
                Flame(root);
                // Костёр из хвороста горит 6 игровых часов.
                root.AddComponent<Campfire>().SetBurnTime(6 * 60f);
                break;
            case "burzhuika":
                if (Model(root, "barrel_stove", 0.9f) == null)
                    Part(root, PrimitiveType.Cylinder, new Vector3(0f, 0.45f, 0f), new Vector3(0.6f, 0.45f, 0.6f), new Color(0.2f, 0.2f, 0.22f), true);
                Part(root, PrimitiveType.Cylinder, new Vector3(0f, 1.4f, 0f), new Vector3(0.12f, 0.5f, 0.12f), new Color(0.25f, 0.25f, 0.27f), false);
                Flame(root);
                // Печка горит всегда: в ней и греются, и готовят.
                root.AddComponent<Campfire>();
                break;
            case "workbench":
                if (Model(root, "WoodenTable_01", 1.6f) != null)
                    PropModels.Create("metal_toolbox", root.transform, 0.4f)?.transform.SetLocalPositionAndRotation(new Vector3(0.4f, 0.49f, 0f), Quaternion.identity);
                else
                    Part(root, PrimitiveType.Cube, new Vector3(0f, 0.45f, 0f), new Vector3(1.6f, 0.9f, 0.7f), new Color(0.45f, 0.33f, 0.2f), true);
                root.AddComponent<Workbench>();
                break;
            case "rain_collector":
                if (Model(root, "barrel_03", 0.9f) == null)
                    Part(root, PrimitiveType.Cylinder, new Vector3(0f, 0.4f, 0f), new Vector3(0.8f, 0.4f, 0.8f), new Color(0.3f, 0.4f, 0.5f), true);
                Part(root, PrimitiveType.Cube, new Vector3(0f, 0.95f, 0f), new Vector3(1.4f, 0.05f, 1.4f), new Color(0.3f, 0.45f, 0.35f), false);
                root.AddComponent<RainCollector>();
                break;
            case "can_alarm":
                for (int i = 0; i < 3; i++)
                {
                    var can = PropModels.Create("can_rusted", root.transform, 0.12f);
                    if (can != null)
                        can.transform.localPosition = new Vector3(-0.3f + i * 0.3f, 0.55f, 0f);
                    else
                        Part(root, PrimitiveType.Cylinder, new Vector3(-0.3f + i * 0.3f, 0.6f, 0f), new Vector3(0.1f, 0.06f, 0.1f), new Color(0.6f, 0.6f, 0.62f), false);
                }
                Part(root, PrimitiveType.Cube, new Vector3(0f, 0.7f, 0f), new Vector3(1.2f, 0.01f, 0.01f), new Color(0.7f, 0.65f, 0.5f), false);
                root.AddComponent<CanAlarm>();
                break;
        }
        All.Add(new Placed { kind = kind, position = position, obj = root });
        return root;
    }

    // Модель на земле с коробчатым коллайдером по её габаритам. null, если модели нет.
    static GameObject Model(GameObject root, string model, float size)
    {
        var holder = PropModels.Create(model, root.transform, size);
        if (holder != null)
            PropModels.AddBox(holder);
        return holder;
    }

    static void Flame(GameObject root)
    {
        var light = new GameObject("Огонь").AddComponent<Light>();
        light.type = LightType.Point;
        light.color = new Color(1f, 0.6f, 0.3f);
        light.intensity = 2.5f;
        light.range = 7f;
        light.transform.SetParent(root.transform, false);
        light.transform.localPosition = Vector3.up * 0.6f;
    }

    static GameObject Part(GameObject root, PrimitiveType type, Vector3 pos, Vector3 size, Color color, bool collider)
    {
        var go = GameObject.CreatePrimitive(type);
        go.transform.SetParent(root.transform, false);
        go.transform.localPosition = pos;
        go.transform.localScale = size;
        go.GetComponent<Renderer>().material.color = color;
        var c = go.GetComponent<Collider>();
        if (!collider)
            Object.Destroy(c);
        else if (type == PrimitiveType.Cylinder)
        {
            // У плоского цилиндра капсульный коллайдер раздувается в шар.
            Object.Destroy(c);
            go.AddComponent<BoxCollider>();
        }
        return go;
    }
}
