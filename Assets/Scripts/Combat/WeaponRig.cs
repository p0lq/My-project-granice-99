using System.Collections.Generic;
using UnityEngine;

// Оружие в руке персонажа (герой и бандиты): модель Poly Haven на кости правой кисти
// и точки на ней, за которые берётся поза (WeaponPose):
//   Grip — рукоять под правой рукой (начало держателя),
//   Support — куда кладётся левая рука: цевьё карабина, низ рукояти пистолета, черенок,
//   Muzzle — дульный срез (вспышка), Magazine — магазин (туда тянется рука при перезарядке).
// Огнестрел лежит в файле горизонтально, ствол кладём вдоль +Z держателя, приклад —
// более толстый по высоте конец модели. Холодное стоит рукоятью вниз вдоль +Y.
public class WeaponRig : MonoBehaviour
{
    public Transform Support { get; private set; }
    public Transform Muzzle { get; private set; }
    public Transform Magazine { get; private set; }
    public bool IsGun { get; private set; }
    public bool LongGun { get; private set; }
    public bool TwoHandMelee { get; private set; }
    public float Length { get; private set; }

    public static WeaponRig Create(string itemId, Transform hand, Vector3 gripOffset, Vector3 gripRotation, float gripDepth, Vector3 gunRotation)
    {
        var root = new GameObject("Оружие: " + itemId).transform;
        root.SetParent(hand, false);
        root.localPosition = gripOffset;
        root.localRotation = Quaternion.Euler(gripRotation);
        // Скелет Mixamo импортируется с масштабом; оружие должно быть в метрах мира.
        Vector3 s = hand.lossyScale;
        root.localScale = new Vector3(1f / Mathf.Max(s.x, 1e-4f), 1f / Mathf.Max(s.y, 1e-4f), 1f / Mathf.Max(s.z, 1e-4f));
        var model = PropModels.ForItem(itemId, root);
        if (model == null)
        {
            Destroy(root.gameObject);
            return null;
        }
        var rig = root.gameObject.AddComponent<WeaponRig>();
        var def = GameData.Item(itemId);
        rig.IsGun = def != null && def.type == "gun";
        if (rig.IsGun)
            rig.SetupGun(model.transform, gunRotation);
        else
            rig.SetupMelee(model.transform, gripDepth, def != null && def.weight >= 1.4f);
        foreach (var r in root.GetComponentsInChildren<Renderer>())
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.On;
        return rig;
    }

    Transform Point(string name, Vector3 local)
    {
        var t = new GameObject(name).transform;
        t.SetParent(transform, false);
        t.localPosition = local;
        return t;
    }

    void SetupGun(Transform model, Vector3 gunRotation)
    {
        model.localRotation = Quaternion.Euler(gunRotation);
        var (min, max, back, front) = Extents(model);
        if (max.x - min.x > max.z - min.z)
        {
            model.localRotation = Quaternion.Euler(0f, 90f, 0f) * model.localRotation;
            (min, max, back, front) = Extents(model);
        }
        if (front > back)
        {
            model.localRotation = Quaternion.Euler(0f, 180f, 0f) * model.localRotation;
            (min, max, _, _) = Extents(model);
        }
        float length = max.z - min.z;
        Length = length;
        LongGun = length > 0.5f;
        // Рукоять (кисть) на 28 % длины от приклада, по высоте чуть ниже середины.
        model.localPosition -= new Vector3((min.x + max.x) / 2f, (min.y + max.y) / 2f + 0.02f, min.z + length * 0.28f);
        (min, max, _, _) = Extents(model);
        Muzzle = Point("Дуло", new Vector3(0f, max.y - (max.y - min.y) * 0.3f, max.z));
        // Карабин левой рукой держат под цевьё, пистолет — снизу, накрывая правую.
        Support = LongGun ? Point("Цевьё", new Vector3(0f, min.y + 0.01f, min.z + length * 0.62f))
                          : Point("Подхват", new Vector3(-0.02f, min.y + 0.03f, 0.01f));
        Magazine = Point("Магазин", new Vector3(0f, min.y - 0.02f, LongGun ? min.z + length * 0.4f : 0.02f));
    }

    void SetupMelee(Transform model, float gripDepth, bool heavy)
    {
        model.localPosition = new Vector3(0f, -gripDepth, 0f);
        var (min, max, _, _) = Extents(model);
        Length = max.y - min.y;
        TwoHandMelee = heavy;
        // Вторая рука на черенке выше правой, у тяжёлого — ближе к середине.
        Support = Point("Черенок", new Vector3(0f, Mathf.Min(0.32f, Length * 0.4f), 0f));
        Muzzle = Point("Конец", new Vector3(0f, max.y, 0f));
        Magazine = Support;
    }

    // Габарит модели в осях держателя и толщина по высоте задних и передних 15 % длины (по Z).
    (Vector3 min, Vector3 max, float back, float front) Extents(Transform model)
    {
        var pts = new List<Vector3>();
        foreach (var f in model.GetComponentsInChildren<MeshFilter>())
            if (f.sharedMesh != null && f.sharedMesh.isReadable)
                foreach (var v in f.sharedMesh.vertices)
                    pts.Add(transform.InverseTransformPoint(f.transform.TransformPoint(v)));
        if (pts.Count == 0)
            return (Vector3.zero, Vector3.one * 0.1f, 0f, 0f);
        Vector3 min = pts[0], max = pts[0];
        foreach (var p in pts) { min = Vector3.Min(min, p); max = Vector3.Max(max, p); }
        float cut = (max.z - min.z) * 0.15f;
        float bLo = float.MaxValue, bHi = float.MinValue, fLo = float.MaxValue, fHi = float.MinValue;
        foreach (var p in pts)
        {
            if (p.z < min.z + cut) { bLo = Mathf.Min(bLo, p.y); bHi = Mathf.Max(bHi, p.y); }
            if (p.z > max.z - cut) { fLo = Mathf.Min(fLo, p.y); fHi = Mathf.Max(fHi, p.y); }
        }
        return (min, max, bHi - bLo, fHi - fLo);
    }
}
