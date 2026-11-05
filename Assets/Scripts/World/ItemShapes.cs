using System.Collections.Generic;
using UnityEngine;

// Предметы, для которых нет модели Poly Haven: фигурка из простых форм в реальном размере
// и узнаваемых цветах (бутылка, банка, пачка, книга, ватник, тюбетейка, лепёшка, курт…).
// Ими рисуются иконки инвентаря (IconKit) и они лежат на земле, если предмет выбросить.
// Держатель стоит низом по центру на нуле, как у PropModels.Create.
public static class ItemShapes
{
    static readonly Dictionary<Color, Material> materials = new();

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetOnPlay() => materials.Clear();

    static Material Mat(Color c, float smooth = 0.25f, bool glass = false)
    {
        if (materials.TryGetValue(c, out var m) && m != null)
            return m;
        m = new Material(Shader.Find("Universal Render Pipeline/Lit")) { color = c };
        m.SetFloat("_Smoothness", glass ? 0.9f : smooth);
        if (glass)
        {
            m.SetFloat("_Surface", 1f);
            m.SetFloat("_SrcBlend", (float)UnityEngine.Rendering.BlendMode.SrcAlpha);
            m.SetFloat("_DstBlend", (float)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
            m.SetFloat("_ZWrite", 0f);
            m.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            m.renderQueue = 3000;
        }
        materials[c] = m;
        return m;
    }

    static GameObject Part(Transform parent, PrimitiveType type, Vector3 pos, Vector3 size, Color color, Vector3 euler = default, bool glass = false)
    {
        var go = GameObject.CreatePrimitive(type);
        Object.DestroyImmediate(go.GetComponent<Collider>());
        go.transform.SetParent(parent, false);
        go.transform.localPosition = pos;
        go.transform.localRotation = Quaternion.Euler(euler);
        go.transform.localScale = size;
        go.GetComponent<Renderer>().sharedMaterial = Mat(color, 0.25f, glass);
        return go;
    }

    static readonly Color Paper = new(0.9f, 0.88f, 0.8f);
    static readonly Color Wood = new(0.55f, 0.4f, 0.25f);
    static readonly Color Steel = new(0.55f, 0.56f, 0.58f);

    public static GameObject Build(string id, Transform parent)
    {
        var def = GameData.Item(id);
        var root = new GameObject("Предмет: " + id);
        root.transform.SetParent(parent, false);
        var t = root.transform;
        switch (id)
        {
            case "water_clean": Bottle(t, new Color(0.6f, 0.8f, 0.95f, 0.55f), new Color(0.2f, 0.45f, 0.85f), 0.3f); break;
            case "water_dirty": Bottle(t, new Color(0.55f, 0.45f, 0.3f, 0.75f), new Color(0.4f, 0.35f, 0.3f), 0.3f); break;
            case "bottle_empty": Bottle(t, new Color(0.75f, 0.85f, 0.8f, 0.35f), new Color(0.5f, 0.5f, 0.5f), 0.3f); break;
            case "kumys": Bottle(t, new Color(0.95f, 0.94f, 0.9f), new Color(0.7f, 0.2f, 0.15f), 0.3f); break;
            case "tea_hot":
            case "thorn_tea":
                Part(t, PrimitiveType.Cylinder, new Vector3(0f, 0.035f, 0f), new Vector3(0.11f, 0.035f, 0.11f), new Color(0.95f, 0.95f, 0.98f));
                Part(t, PrimitiveType.Cylinder, new Vector3(0f, 0.068f, 0f), new Vector3(0.095f, 0.002f, 0.095f), id == "tea_hot" ? new Color(0.55f, 0.3f, 0.12f) : new Color(0.45f, 0.5f, 0.2f));
                Part(t, PrimitiveType.Cube, new Vector3(0f, 0.05f, 0f), new Vector3(0.112f, 0.012f, 0.112f), new Color(0.2f, 0.35f, 0.75f), new Vector3(0f, 45f, 0f));
                break;
            case "antiseptic": Bottle(t, new Color(0.2f, 0.6f, 0.3f, 0.8f), Paper, 0.09f); break;
            case "analgin":
            case "charcoal":
            case "antidote":
                Part(t, PrimitiveType.Cube, new Vector3(0f, 0.012f, 0f), new Vector3(0.1f, 0.024f, 0.05f), id == "charcoal" ? new Color(0.15f, 0.15f, 0.15f) : id == "antidote" ? new Color(0.3f, 0.75f, 0.4f) : Paper);
                for (int i = 0; i < 4; i++) Part(t, PrimitiveType.Cylinder, new Vector3(-0.03f + i * 0.02f, 0.026f, 0f), new Vector3(0.014f, 0.003f, 0.014f), Color.white);
                break;
            case "bandage":
            case "bandage_home":
                Part(t, PrimitiveType.Cylinder, new Vector3(0f, 0.035f, 0f), new Vector3(0.07f, 0.035f, 0.07f), id == "bandage" ? Color.white : new Color(0.85f, 0.82f, 0.75f), new Vector3(90f, 0f, 0f));
                Part(t, PrimitiveType.Cube, new Vector3(0.05f, 0.002f, 0.02f), new Vector3(0.09f, 0.003f, 0.06f), Color.white);
                break;
            case "rag": Cloth(t, new Color(0.6f, 0.55f, 0.48f), 0.22f); break;
            case "tarp": Cloth(t, new Color(0.3f, 0.38f, 0.28f), 0.4f); break;
            case "splint":
                foreach (float x in new[] { -0.025f, 0.025f }) Part(t, PrimitiveType.Cube, new Vector3(x, 0.006f, 0f), new Vector3(0.035f, 0.012f, 0.35f), Wood);
                foreach (float z in new[] { -0.1f, 0.1f }) Part(t, PrimitiveType.Cube, new Vector3(0f, 0.013f, z), new Vector3(0.09f, 0.008f, 0.025f), Color.white);
                break;
            case "planks":
                for (int i = 0; i < 3; i++) Part(t, PrimitiveType.Cube, new Vector3((i - 1) * 0.13f, 0.012f + (i == 1 ? 0.024f : 0f), 0f), new Vector3(0.12f, 0.024f, 0.9f), Wood * (0.9f + 0.1f * i));
                break;
            case "pipe": Part(t, PrimitiveType.Cylinder, new Vector3(0f, 0.025f, 0f), new Vector3(0.05f, 0.4f, 0.05f), new Color(0.45f, 0.3f, 0.2f), new Vector3(90f, 0f, 0f)); break;
            case "nails":
                Part(t, PrimitiveType.Cube, new Vector3(0f, 0.025f, 0f), new Vector3(0.12f, 0.05f, 0.08f), new Color(0.55f, 0.45f, 0.3f));
                for (int i = 0; i < 5; i++) Part(t, PrimitiveType.Cylinder, new Vector3(-0.04f + i * 0.02f, 0.055f, (i % 2) * 0.02f), new Vector3(0.006f, 0.03f, 0.006f), Steel, new Vector3(80f, i * 20f, 0f));
                break;
            case "wire": Coil(t, new Color(0.7f, 0.45f, 0.25f), 0.08f); break;
            case "twine": Coil(t, new Color(0.75f, 0.65f, 0.45f), 0.06f); break;
            case "matches": Pack(t, new Vector3(0.05f, 0.015f, 0.035f), new Color(0.75f, 0.2f, 0.15f), new Color(0.35f, 0.25f, 0.2f)); break;
            case "cigarettes": Pack(t, new Vector3(0.055f, 0.085f, 0.022f), Paper, new Color(0.6f, 0.15f, 0.15f)); break;
            case "batteries":
                for (int i = 0; i < 2; i++)
                {
                    Part(t, PrimitiveType.Cylinder, new Vector3(i * 0.035f - 0.017f, 0.015f, 0f), new Vector3(0.03f, 0.03f, 0.03f), new Color(0.2f, 0.25f, 0.6f), new Vector3(90f, 0f, 0f));
                    Part(t, PrimitiveType.Cylinder, new Vector3(i * 0.035f - 0.017f, 0.015f, 0.033f), new Vector3(0.012f, 0.004f, 0.012f), Steel, new Vector3(90f, 0f, 0f));
                }
                break;
            case "suhari": Pack(t, new Vector3(0.14f, 0.06f, 0.1f), new Color(0.85f, 0.7f, 0.45f), new Color(0.6f, 0.45f, 0.25f)); break;
            case "tea_dry": Pack(t, new Vector3(0.08f, 0.12f, 0.05f), new Color(0.2f, 0.45f, 0.3f), new Color(0.85f, 0.75f, 0.3f)); break;
            case "rice":
                Part(t, PrimitiveType.Capsule, new Vector3(0f, 0.09f, 0f), new Vector3(0.16f, 0.1f, 0.12f), new Color(0.85f, 0.8f, 0.65f));
                Part(t, PrimitiveType.Cylinder, new Vector3(0f, 0.19f, 0f), new Vector3(0.05f, 0.01f, 0.05f), new Color(0.5f, 0.4f, 0.3f));
                break;
            case "lepeshka":
                Part(t, PrimitiveType.Cylinder, new Vector3(0f, 0.02f, 0f), new Vector3(0.22f, 0.02f, 0.22f), new Color(0.82f, 0.6f, 0.32f));
                Part(t, PrimitiveType.Cylinder, new Vector3(0f, 0.032f, 0f), new Vector3(0.12f, 0.012f, 0.12f), new Color(0.9f, 0.78f, 0.55f));
                break;
            case "kurt":
                foreach (var p in new[] { new Vector3(0f, 0.02f, 0f), new Vector3(0.04f, 0.02f, 0.02f), new Vector3(-0.03f, 0.02f, 0.035f), new Vector3(0.01f, 0.055f, 0.015f) })
                    Part(t, PrimitiveType.Sphere, p, Vector3.one * 0.04f, new Color(0.95f, 0.93f, 0.86f));
                break;
            case "carrot":
                Part(t, PrimitiveType.Capsule, new Vector3(0f, 0.02f, 0f), new Vector3(0.035f, 0.08f, 0.035f), new Color(0.95f, 0.5f, 0.1f), new Vector3(0f, 0f, 90f));
                Part(t, PrimitiveType.Cube, new Vector3(0.09f, 0.02f, 0f), new Vector3(0.04f, 0.01f, 0.03f), new Color(0.3f, 0.55f, 0.2f));
                break;
            case "meat_raw":
            case "meat_cooked":
                Part(t, PrimitiveType.Capsule, new Vector3(0f, 0.03f, 0f), new Vector3(0.1f, 0.06f, 0.07f), id == "meat_raw" ? new Color(0.7f, 0.2f, 0.2f) : new Color(0.45f, 0.25f, 0.12f), new Vector3(0f, 0f, 90f));
                Part(t, PrimitiveType.Cylinder, new Vector3(0.1f, 0.03f, 0f), new Vector3(0.02f, 0.03f, 0.02f), Color.white, new Vector3(0f, 0f, 90f));
                break;
            case "plov":
                Part(t, PrimitiveType.Cylinder, new Vector3(0f, 0.01f, 0f), new Vector3(0.24f, 0.01f, 0.24f), new Color(0.95f, 0.95f, 0.98f));
                Part(t, PrimitiveType.Sphere, new Vector3(0f, 0.03f, 0f), new Vector3(0.18f, 0.06f, 0.18f), new Color(0.85f, 0.6f, 0.3f));
                Part(t, PrimitiveType.Cube, new Vector3(0.03f, 0.06f, 0f), new Vector3(0.04f, 0.02f, 0.03f), new Color(0.95f, 0.5f, 0.1f));
                break;
            case "vatnik": Jacket(t, new Color(0.22f, 0.24f, 0.2f), true); break;
            case "chapan": Jacket(t, new Color(0.55f, 0.15f, 0.2f), false, new Color(0.2f, 0.35f, 0.7f)); break;
            case "jacket": Jacket(t, new Color(0.45f, 0.3f, 0.18f), false); break;
            case "panama":
                Part(t, PrimitiveType.Cylinder, new Vector3(0f, 0.005f, 0f), new Vector3(0.3f, 0.005f, 0.3f), new Color(0.75f, 0.7f, 0.55f));
                Part(t, PrimitiveType.Sphere, new Vector3(0f, 0.02f, 0f), new Vector3(0.19f, 0.12f, 0.19f), new Color(0.78f, 0.72f, 0.58f));
                break;
            case "doppi":
                Part(t, PrimitiveType.Cylinder, new Vector3(0f, 0.04f, 0f), new Vector3(0.18f, 0.04f, 0.18f), new Color(0.1f, 0.1f, 0.12f));
                for (int i = 0; i < 4; i++) Part(t, PrimitiveType.Cube, new Vector3(0f, 0.05f, 0f), new Vector3(0.185f, 0.02f, 0.03f), Color.white, new Vector3(0f, i * 45f, 0f));
                break;
            case "helmet":
                Part(t, PrimitiveType.Sphere, new Vector3(0f, 0.02f, 0f), new Vector3(0.26f, 0.2f, 0.3f), new Color(0.3f, 0.38f, 0.25f), default);
                Part(t, PrimitiveType.Cylinder, new Vector3(0f, 0.01f, 0f), new Vector3(0.3f, 0.01f, 0.34f), new Color(0.28f, 0.35f, 0.22f));
                break;
            case "mask":
                Part(t, PrimitiveType.Sphere, new Vector3(0f, 0.03f, 0f), new Vector3(0.12f, 0.06f, 0.1f), Color.white);
                Part(t, PrimitiveType.Cube, new Vector3(0f, 0.03f, 0f), new Vector3(0.28f, 0.004f, 0.01f), Color.white);
                break;
            case "gas_filter":
            case "gas_filter_home":
                Part(t, PrimitiveType.Cylinder, new Vector3(0f, 0.05f, 0f), new Vector3(0.09f, 0.05f, 0.09f), id == "gas_filter" ? new Color(0.25f, 0.35f, 0.25f) : new Color(0.55f, 0.5f, 0.4f));
                Part(t, PrimitiveType.Cylinder, new Vector3(0f, 0.11f, 0f), new Vector3(0.04f, 0.015f, 0.04f), Steel);
                break;
            case "water_filter":
                Bottle(t, new Color(0.8f, 0.8f, 0.8f, 0.6f), new Color(0.1f, 0.1f, 0.1f), 0.22f);
                Part(t, PrimitiveType.Cylinder, new Vector3(0f, 0.06f, 0f), new Vector3(0.07f, 0.03f, 0.07f), new Color(0.15f, 0.15f, 0.15f));
                break;
            case "cassette":
                Part(t, PrimitiveType.Cube, new Vector3(0f, 0.006f, 0f), new Vector3(0.1f, 0.012f, 0.064f), new Color(0.12f, 0.12f, 0.12f));
                Part(t, PrimitiveType.Cube, new Vector3(0f, 0.0125f, 0.005f), new Vector3(0.07f, 0.002f, 0.03f), new Color(0.9f, 0.85f, 0.7f));
                break;
            case "tenge":
            case "dollars":
                for (int i = 0; i < 3; i++)
                    Part(t, PrimitiveType.Cube, new Vector3(0f, 0.001f + i * 0.0015f, 0f), new Vector3(0.15f, 0.001f, 0.07f), id == "dollars" ? new Color(0.55f, 0.68f, 0.5f) : new Color(0.75f, 0.65f, 0.4f), new Vector3(0f, i * 12f - 12f, 0f));
                break;
            case "bunker_key":
                Part(t, PrimitiveType.Cylinder, new Vector3(-0.04f, 0.004f, 0f), new Vector3(0.04f, 0.004f, 0.04f), new Color(0.75f, 0.6f, 0.3f));
                Part(t, PrimitiveType.Cube, new Vector3(0.02f, 0.004f, 0f), new Vector3(0.08f, 0.006f, 0.012f), new Color(0.75f, 0.6f, 0.3f));
                Part(t, PrimitiveType.Cube, new Vector3(0.05f, 0.004f, 0.01f), new Vector3(0.012f, 0.006f, 0.02f), new Color(0.75f, 0.6f, 0.3f));
                Part(t, PrimitiveType.Cube, new Vector3(-0.04f, 0.009f, 0f), new Vector3(0.03f, 0.002f, 0.06f), new Color(0.8f, 0.2f, 0.15f));
                break;
            default:
                if (def != null && def.type == "book")
                {
                    var cover = id switch { "book_med" => new Color(0.75f, 0.2f, 0.2f), "book_kk" => new Color(0.2f, 0.45f, 0.65f), "book_cook" => new Color(0.85f, 0.55f, 0.15f), "book_tech" => new Color(0.3f, 0.35f, 0.4f), _ => new Color(0.35f, 0.5f, 0.3f) };
                    Part(t, PrimitiveType.Cube, new Vector3(0f, 0.015f, 0f), new Vector3(0.16f, 0.03f, 0.22f), cover);
                    Part(t, PrimitiveType.Cube, new Vector3(0.004f, 0.015f, 0f), new Vector3(0.155f, 0.026f, 0.212f), Paper);
                    Part(t, PrimitiveType.Cube, new Vector3(0f, 0.0305f, 0.04f), new Vector3(0.1f, 0.001f, 0.04f), Color.Lerp(cover, Color.white, 0.6f));
                }
                else if (def != null && def.type == "note")
                {
                    Part(t, PrimitiveType.Cube, new Vector3(0f, 0.001f, 0f), new Vector3(0.15f, 0.002f, 0.2f), id == "lab_journal" ? new Color(0.4f, 0.3f, 0.2f) : Paper, new Vector3(0f, 8f, 0f));
                    for (int i = 0; i < 5; i++)
                        Part(t, PrimitiveType.Cube, new Vector3(0f, 0.0025f, 0.07f - i * 0.03f), new Vector3(0.11f, 0.0005f, 0.006f), new Color(0.2f, 0.25f, 0.4f), new Vector3(0f, 8f, 0f));
                }
                else
                    Part(t, PrimitiveType.Cube, new Vector3(0f, 0.05f, 0f), Vector3.one * 0.1f, new Color(0.6f, 0.55f, 0.45f));
                break;
        }
        return root;
    }

    static void Bottle(Transform t, Color glass, Color cap, float height)
    {
        float r = height * 0.28f;
        Part(t, PrimitiveType.Cylinder, new Vector3(0f, height * 0.35f, 0f), new Vector3(r, height * 0.35f, r), glass, default, glass.a < 0.99f);
        Part(t, PrimitiveType.Sphere, new Vector3(0f, height * 0.7f, 0f), new Vector3(r, height * 0.2f, r), glass, default, glass.a < 0.99f);
        Part(t, PrimitiveType.Cylinder, new Vector3(0f, height * 0.85f, 0f), new Vector3(r * 0.35f, height * 0.08f, r * 0.35f), glass, default, glass.a < 0.99f);
        Part(t, PrimitiveType.Cylinder, new Vector3(0f, height * 0.95f, 0f), new Vector3(r * 0.4f, height * 0.04f, r * 0.4f), cap);
        Part(t, PrimitiveType.Cylinder, new Vector3(0f, height * 0.38f, 0f), new Vector3(r * 1.02f, height * 0.12f, r * 1.02f), new Color(0.9f, 0.88f, 0.8f));
    }

    static void Pack(Transform t, Vector3 size, Color body, Color stripe)
    {
        Part(t, PrimitiveType.Cube, new Vector3(0f, size.y / 2f, 0f), size, body);
        Part(t, PrimitiveType.Cube, new Vector3(0f, size.y * 0.6f, 0f), new Vector3(size.x * 1.01f, size.y * 0.25f, size.z * 1.01f), stripe);
    }

    static void Cloth(Transform t, Color c, float size)
    {
        for (int i = 0; i < 3; i++)
            Part(t, PrimitiveType.Cube, new Vector3(0.01f * i, 0.008f + i * 0.012f, -0.01f * i), new Vector3(size * (1f - i * 0.12f), 0.012f, size * 0.7f * (1f - i * 0.12f)), c * (1f - i * 0.06f), new Vector3(0f, i * 17f, i * 3f));
    }

    static void Coil(Transform t, Color c, float r)
    {
        for (int i = 0; i < 14; i++)
        {
            float a = i * Mathf.PI * 2f / 14f;
            Part(t, PrimitiveType.Cube, new Vector3(Mathf.Cos(a) * r, 0.01f + (i % 3) * 0.004f, Mathf.Sin(a) * r), new Vector3(r * 0.5f, 0.012f, 0.012f), c, new Vector3(0f, -a * Mathf.Rad2Deg + 90f, 0f));
        }
    }

    // Ватник, чапан, куртка: сложенные на земле — туловище и рукава.
    static void Jacket(Transform t, Color c, bool quilted, Color? stripe = null)
    {
        Part(t, PrimitiveType.Cube, new Vector3(0f, 0.025f, 0f), new Vector3(0.42f, 0.05f, 0.55f), c);
        foreach (float side in new[] { -1f, 1f })
            Part(t, PrimitiveType.Cube, new Vector3(side * 0.3f, 0.02f, 0.12f), new Vector3(0.16f, 0.04f, 0.4f), c * 0.95f, new Vector3(0f, side * 25f, 0f));
        Part(t, PrimitiveType.Cube, new Vector3(0f, 0.052f, 0.24f), new Vector3(0.2f, 0.01f, 0.06f), c * 0.8f);
        if (quilted)
            for (int i = 0; i < 6; i++)
                Part(t, PrimitiveType.Cube, new Vector3(0f, 0.051f, -0.22f + i * 0.08f), new Vector3(0.42f, 0.004f, 0.01f), c * 0.7f);
        if (stripe.HasValue)
            for (int i = 0; i < 5; i++)
                Part(t, PrimitiveType.Cube, new Vector3(-0.16f + i * 0.08f, 0.051f, 0f), new Vector3(0.02f, 0.004f, 0.55f), stripe.Value);
        Part(t, PrimitiveType.Cube, new Vector3(0f, 0.051f, 0f), new Vector3(0.012f, 0.004f, 0.5f), c * 0.6f);
    }
}
