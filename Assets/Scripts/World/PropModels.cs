using System.Collections.Generic;
using UnityEngine;

// Модели Poly Haven (CC0) из Assets/Resources/Props/<id>/<id>.fbx: оружие, ящики, мебель,
// консервы и прочее. Модель подгоняется под заданный размер в метрах, поэтому неважно,
// в каких единицах её сохранил автор. Нужно и сборщику сцен, и игре (оружие в руке,
// выброшенные предметы, поставленная буржуйка).
public static class PropModels
{
    // Какая модель изображает предмет из items.json, и сколько он в длину, м.
    static readonly Dictionary<string, (string model, float size)> ItemModels = new()
    {
        { "knife", ("fish_knife", 0.28f) },
        { "machete", ("machete", 0.6f) },
        { "crowbar", ("crowbar_01", 0.75f) },
        { "axe", ("hatchet", 0.6f) },
        { "ketmen", ("wooden_axe_03", 0.9f) },
        { "hammer", ("cross_pein_hammer", 0.32f) },
        { "sledgehammer", ("sledgehammer_01", 0.9f) },
        { "nail_bat", ("baseball_bat", 0.85f) },
        { "shovel", ("rusted_spade_01", 1.05f) },
        { "pipe_wrench", ("pipe_wrench", 0.45f) },
        { "pm", ("service_pistol", 0.18f) },
        { "shotgun", ("bolt_action_rifle_7_62", 1f) },
        { "rifle", ("bolt_action_rifle_7_62", 1.1f) },
        { "tushenka", ("food_can_tall", 0.11f) },
        { "kilka", ("food_can_flat", 0.12f) },
        { "condensed", ("food_can_tall", 0.1f) },
        { "can_empty", ("can_rusted", 0.12f) },
        { "scrap", ("can_rusted", 0.2f) },
        { "ammo_9", ("ammo_box", 0.2f) },
        { "ammo_16", ("ammo_box", 0.22f) },
        { "ammo_762", ("ammo_box", 0.24f) },
        { "bandage", ("medical_tape", 0.08f) },
        { "kazan", ("brass_pot_01", 0.35f) },
        { "gasmask", ("old_gas_mask", 0.3f) },
        { "flashlight", ("vintage_flashlight", 0.22f) },
        { "radio", ("vintage_radio_transceiver", 0.35f) },
        { "brushwood", ("dry_branches_medium_01", 0.7f) },
        { "backpack", ("vintage_suitcase", 0.5f) },
        { "bag", ("wicker_basket_01", 0.4f) },
        { "lab_journal", ("binder_notebook", 0.25f) },
        { "note_ru", ("office_notepads", 0.18f) },
        { "kumys", ("jug_01", 0.3f) },
        { "thorn_tea", ("metal_jug", 0.25f) },
        { "water_filter", ("plastic_thermos", 0.3f) },
        { "tea_hot", ("tea_set_01", 0.3f) },
    };

    // Модели, которые лежат в файле «вверх ногами» относительно остальных: поправка, градусы.
    static readonly Dictionary<string, Vector3> Fixes = new()
    {
        { "rusted_spade_01", new Vector3(180f, 0f, 0f) },
    };

    static readonly Dictionary<string, GameObject> loaded = new();

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetOnPlay() => loaded.Clear();

    public static GameObject Asset(string model)
    {
        if (!loaded.TryGetValue(model, out var asset))
        {
            asset = Resources.Load<GameObject>($"Props/{model}/{model}");
            loaded[model] = asset;
        }
        return asset;
    }

    public static bool HasItemModel(string itemId) => ItemModels.ContainsKey(itemId) && Asset(ItemModels[itemId].model) != null;

    public static GameObject ForItem(string itemId, Transform parent)
    {
        if (!ItemModels.TryGetValue(itemId, out var m))
            return null;
        return Create(m.model, parent, m.size);
    }

    // Создать модель внутри parent и подогнать её наибольший размер под size метров.
    // Возвращается пустой объект-держатель: модель внутри стоит низом по центру на его нуле,
    // так что держатель можно двигать и поворачивать как угодно. Колайдеров нет: их ставит
    // тот, кто создаёт объект, под свою задачу.
    public static GameObject Create(string model, Transform parent, float size)
    {
        var asset = Asset(model);
        if (asset == null)
            return null;
        var holder = new GameObject(model);
        holder.transform.SetParent(parent, false);
        GameObject go;
#if UNITY_EDITOR
        // При сборке сцены в редакторе — экземпляр модели-префаба: сцена хранит ссылку
        // на модель, а не полную копию всех её частей (иначе файл сцены растёт до 60 МБ).
        if (!Application.isPlaying)
            go = (GameObject)UnityEditor.PrefabUtility.InstantiatePrefab(asset, holder.transform);
        else
#endif
            go = Object.Instantiate(asset, holder.transform, false);
        if (Fixes.TryGetValue(model, out var fix))
            go.transform.localRotation = Quaternion.Euler(fix) * go.transform.localRotation;
        foreach (var c in go.GetComponentsInChildren<Collider>())
            Object.DestroyImmediate(c);
        Fit(go, size);
        return holder;
    }

    // Подогнать размер модели и поставить её низом по центру на нуль родителя.
    public static void Fit(GameObject go, float size)
    {
        var renderers = go.GetComponentsInChildren<Renderer>();
        if (renderers.Length == 0)
            return;
        float max = Bounds(renderers).size;
        if (max > 1e-4f)
            go.transform.localScale *= size / max;
        var b = Bounds(renderers).bounds;
        var holder = go.transform.parent;
        Vector3 bottom = new Vector3(b.center.x, b.min.y, b.center.z);
        go.transform.position += (holder != null ? holder.position : Vector3.zero) - bottom;
    }

    // Габариты модели в осях держателя, по сеткам (не по осевым рамкам мира).
    // part — считать только эту часть модели (например, крышку ящика).
    public static Bounds LocalBounds(Transform holder, Transform part = null)
    {
        var b = new Bounds();
        bool first = true;
        foreach (var f in (part != null ? part : holder).GetComponentsInChildren<MeshFilter>())
        {
            if (f.sharedMesh == null)
                continue;
            var m = holder.worldToLocalMatrix * f.transform.localToWorldMatrix;
            var mb = f.sharedMesh.bounds;
            for (int i = 0; i < 8; i++)
            {
                var p = m.MultiplyPoint3x4(mb.center + Vector3.Scale(mb.extents, new Vector3((i & 1) * 2 - 1, (i & 2) - 1, (i & 4) / 2 - 1)));
                if (first) { b = new Bounds(p, Vector3.zero); first = false; }
                else b.Encapsulate(p);
            }
        }
        return b;
    }

    // Коробчатый коллайдер по габаритам модели на самом держателе.
    public static BoxCollider AddBox(GameObject holder)
    {
        var b = LocalBounds(holder.transform);
        var box = holder.AddComponent<BoxCollider>();
        box.center = b.center;
        box.size = b.size;
        return box;
    }

    static (Bounds bounds, float size) Bounds(Renderer[] renderers)
    {
        var b = renderers[0].bounds;
        foreach (var r in renderers)
            b.Encapsulate(r.bounds);
        return (b, Mathf.Max(b.size.x, b.size.y, b.size.z));
    }
}
