using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

// Здание, в которое можно зайти (собирает HouseKit). Камера смотрит сверху под углом, поэтому:
//   герой внутри — крыша прячется, стены между камерой и героем остаются только тенью
//   (видно комнату, как в Project Zomboid), задние стены видны;
//   герой снаружи за домом (дом закрывает его от камеры) — так же срезается ближняя половина.
// Тень от срезанных стен остаётся, свет в доме не меняется.
public class Building : MonoBehaviour
{
    static readonly List<Building> all = new();

    [Tooltip("Габарит здания в его осях: центр и размер, м")]
    [SerializeField] Vector3 center;
    [SerializeField] Vector3 size = new Vector3(8f, 3f, 6f);
    [Tooltip("Крыша, фронтоны, всё, что выше стен")]
    [SerializeField] Renderer[] roof = new Renderer[0];
    [Tooltip("Стены и всё, что на них висит: срезаются со стороны камеры")]
    [SerializeField] Renderer[] walls = new Renderer[0];
    [Tooltip("Здание в два этажа: второй этаж прячется вместе с крышей")]
    [SerializeField] Renderer[] upper = new Renderer[0];

    Transform player;
    Transform cameraTransform;
    bool cut;
    Vector3[] wallCenters;

    // Игрок под крышей хоть какого-то дома: там прохладнее днём и теплее ночью (PlayerNeeds).
    public static bool PlayerInside { get; private set; }
    public static Building Current { get; private set; }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetOnPlay()
    {
        PlayerInside = false;
        Current = null;
    }

    public bool Contains(Vector3 world, float margin = 0f)
    {
        Vector3 p = transform.InverseTransformPoint(world) - center;
        return Mathf.Abs(p.x) < size.x / 2f + margin && Mathf.Abs(p.z) < size.z / 2f + margin && p.y > -1f && p.y < size.y;
    }

    void OnEnable() => all.Add(this);
    void OnDisable() => all.Remove(this);

    void Start()
    {
        var p = GameObject.FindWithTag("Player");
        player = p != null ? p.transform : null;
        wallCenters = new Vector3[walls.Length];
        for (int i = 0; i < walls.Length; i++)
            wallCenters[i] = walls[i] != null ? walls[i].bounds.center : transform.position;
    }

    void LateUpdate()
    {
        if (player == null)
            return;
        if (cameraTransform == null && Camera.main != null)
            cameraTransform = Camera.main.transform;

        bool inside = Contains(player.position);
        if (inside)
        {
            PlayerInside = true;
            Current = this;
        }
        else if (Current == this)
        {
            PlayerInside = false;
            Current = null;
        }

        bool hide = inside || Occludes();
        SetCut(hide);
        if (hide)
            CutWalls();
    }

    // Дом стоит между камерой и героем: луч от героя к камере проходит через габарит дома.
    bool Occludes()
    {
        if (cameraTransform == null)
            return false;
        Vector3 from = player.position + Vector3.up * 1.2f;
        Vector3 dir = (cameraTransform.position - from).normalized;
        // Дальше 25 м от дома проверять нечего.
        if ((transform.position - player.position).sqrMagnitude > 625f)
            return false;
        for (float t = 0.5f; t < 14f; t += 0.5f)
            if (Contains(from + dir * t, 0.2f))
                return true;
        return false;
    }

    void SetCut(bool value)
    {
        if (cut == value)
            return;
        cut = value;
        foreach (var r in roof)
            if (r != null) r.shadowCastingMode = value ? ShadowCastingMode.ShadowsOnly : ShadowCastingMode.On;
        foreach (var r in upper)
            if (r != null) r.shadowCastingMode = value ? ShadowCastingMode.ShadowsOnly : ShadowCastingMode.On;
        if (!value)
            foreach (var r in walls)
                if (r != null) r.shadowCastingMode = ShadowCastingMode.On;
    }

    // Срезаются стены, которые ближе к камере, чем герой (по направлению взгляда камеры).
    void CutWalls()
    {
        if (cameraTransform == null)
            return;
        Vector3 forward = cameraTransform.forward;
        forward.y = 0f;
        forward.Normalize();
        Vector3 hero = player.position;
        for (int i = 0; i < walls.Length; i++)
        {
            if (walls[i] == null)
                continue;
            float along = Vector3.Dot(wallCenters[i] - hero, forward);
            walls[i].shadowCastingMode = along < 0.35f ? ShadowCastingMode.ShadowsOnly : ShadowCastingMode.On;
        }
    }

    void OnDrawGizmosSelected()
    {
        Gizmos.color = Color.yellow;
        Gizmos.matrix = transform.localToWorldMatrix;
        Gizmos.DrawWireCube(center + Vector3.up * size.y / 2f, size);
    }
}
