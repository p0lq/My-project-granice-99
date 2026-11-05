using System.Collections.Generic;
using System.Text;
using UnityEngine;

// Карта уровня для окна [M]: снимок сверху (Resources/Map/<сцена>.png, его делает сборщик
// сцен) и область мира, которую он покрывает. Здесь же «туман»: открываются клетки 4 × 4 м
// в радиусе обзора вокруг героя, открытое хранится в сохранении.
public class MapInfo : MonoBehaviour
{
    public const float Cell = 4f;

    public static MapInfo Current { get; private set; }

    [SerializeField] string mapName = "Village";
    [SerializeField] Vector2 center;
    [SerializeField] Vector2 size = new Vector2(240f, 240f);
    [Tooltip("Без тумана: бункер видно целиком сразу")]
    [SerializeField] bool fullyKnown;
    [SerializeField] float revealRadius = 22f;

    Transform player;
    bool[] seen;
    int cols, rows;
    float nextReveal;
    Texture2D mapTexture;
    Texture2D fog;
    bool fogDirty = true;

    public Vector2 Center => center;
    public Vector2 Size => size;
    public string Title => mapName;
    public Texture2D MapTexture => mapTexture ??= Resources.Load<Texture2D>("Map/" + mapName);

    void Awake()
    {
        Current = this;
        cols = Mathf.CeilToInt(size.x / Cell);
        rows = Mathf.CeilToInt(size.y / Cell);
        seen = new bool[cols * rows];
        if (GameSession.Data.mapSeen.TryGetValue(mapName, out var s) && s.Length == seen.Length)
            for (int i = 0; i < seen.Length; i++)
                seen[i] = s[i] == '1';
        if (fullyKnown)
            for (int i = 0; i < seen.Length; i++)
                seen[i] = true;
    }

    void OnDestroy()
    {
        Store();
        if (Current == this)
            Current = null;
    }

    void Start()
    {
        var p = GameObject.FindWithTag("Player");
        player = p != null ? p.transform : null;
    }

    void Update()
    {
        if (player == null || Time.time < nextReveal)
            return;
        nextReveal = Time.time + 0.5f;
        Reveal(player.position, revealRadius);
    }

    public void Reveal(Vector3 world, float radius)
    {
        Vector2 uv = WorldToMap(world);
        int cx = Mathf.FloorToInt(uv.x * cols), cy = Mathf.FloorToInt(uv.y * rows);
        int r = Mathf.CeilToInt(radius / Cell);
        bool changed = false;
        for (int y = cy - r; y <= cy + r; y++)
            for (int x = cx - r; x <= cx + r; x++)
            {
                if (x < 0 || y < 0 || x >= cols || y >= rows || (x - cx) * (x - cx) + (y - cy) * (y - cy) > r * r)
                    continue;
                int i = y * cols + x;
                if (!seen[i]) { seen[i] = true; changed = true; }
            }
        if (changed)
        {
            fogDirty = true;
            Store();
        }
    }

    void Store()
    {
        if (seen == null || fullyKnown)
            return;
        var sb = new StringBuilder(seen.Length);
        foreach (bool b in seen)
            sb.Append(b ? '1' : '0');
        GameSession.Data.mapSeen[mapName] = sb.ToString();
    }

    // 0..1 по карте: x на восток, y на север.
    public Vector2 WorldToMap(Vector3 world) =>
        new Vector2((world.x - center.x) / size.x + 0.5f, (world.z - center.y) / size.y + 0.5f);

    public bool Seen(Vector3 world)
    {
        Vector2 uv = WorldToMap(world);
        int x = Mathf.FloorToInt(uv.x * cols), y = Mathf.FloorToInt(uv.y * rows);
        return x >= 0 && y >= 0 && x < cols && y < rows && seen[y * cols + x];
    }

    // Затемнение неоткрытых клеток для окна карты, мягкое по краям (фильтр текстуры).
    public Texture2D Fog
    {
        get
        {
            if (fog == null)
            {
                fog = new Texture2D(cols, rows, TextureFormat.RGBA32, false) { filterMode = FilterMode.Bilinear, wrapMode = TextureWrapMode.Clamp };
                fogDirty = true;
            }
            if (fogDirty)
            {
                var px = new Color32[cols * rows];
                for (int i = 0; i < px.Length; i++)
                    px[i] = seen[i] ? new Color32(0, 0, 0, 0) : new Color32(18, 15, 12, 245);
                fog.SetPixels32(px);
                fog.Apply();
                fogDirty = false;
            }
            return fog;
        }
    }
}
