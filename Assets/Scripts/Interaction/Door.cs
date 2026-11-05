using System.Collections.Generic;
using UnityEngine;

// Дверь на петлях. Объект с этим скриптом стоит на оси петель, полотно его дочерний объект,
// поэтому дверь поворачивается вокруг края, а не вокруг центра.
// Может быть заперта: открывается ключом (requiredItem) или рубильником (Unlock).
// Деревянную закрытую дверь «Серые» выламывают (Bash), металлическую нет.
public class Door : Interactable, ISaveable
{
    // Все двери сцены, чтобы «Серый» нашёл ту, что отделяет его от игрока.
    static readonly List<Door> all = new();

    [SerializeField] string doorName = "дверь";
    [SerializeField] float openAngle = 100f;
    [SerializeField] float speed = 4f;
    [Tooltip("Металлическая (гермодверь): другой звук, выломать нельзя")]
    [SerializeField] bool metal;

    [Header("Замок")]
    [SerializeField] bool locked;
    [Tooltip("Если заперта и нужен предмет — каким ключом открывается")]
    [SerializeField] bool needsItem;
    [SerializeField] ItemId requiredItem = ItemId.BunkerKey;
    [Tooltip("Что написать, если дверь заперта и ключа нет")]
    [SerializeField] string lockedMessage = "Заперто";

    [Header("Прочность")]
    [Tooltip("Сколько урона выдерживает от «Серых». Один удар — 15, то есть около шести ударов")]
    [SerializeField] float strength = 90f;

    Quaternion closedRotation;
    Quaternion openRotation;
    bool open;
    bool broken;
    bool boarded;
    GameObject boards;
    float lastBashTime = float.NegativeInfinity;
    AudioSource bashSound;
    Collider panel;

    public bool CanBeBashed => !metal && !broken && !open;
    public bool CanBoard => !metal && !broken && !boarded;
    public bool Boarded => boarded;
    public Vector3 Center => panel != null ? panel.bounds.center : transform.position;
    public override bool CanInteract => !broken;

    public override string Prompt
    {
        get
        {
            if (boarded)
                return GameSession.Has("crowbar") || GameSession.Has("hammer") ? "Отодрать доски с двери" : "Дверь заколочена";
            if (locked)
                return needsItem && GameSession.Has(requiredItem) ? $"Отпереть {doorName}" : lockedMessage;
            return open ? $"Закрыть {doorName}" : $"Открыть {doorName}";
        }
    }

    // Ближайшая к точке закрытая дверь, которую можно выломать, не дальше maxDistance.
    public static Door NearestBashable(Vector3 point, float maxDistance)
    {
        Door best = null;
        float bestDistance = maxDistance;
        foreach (var door in all)
        {
            if (!door.CanBeBashed)
                continue;
            float d = Vector3.Distance(point, door.Center);
            if (d < bestDistance)
            {
                bestDistance = d;
                best = door;
            }
        }
        return best;
    }

    string saveKey;
    public string SaveKey => saveKey ??= SaveKeys.Of(this, transform.position);
    public string SaveState() => $"{(open ? 1 : 0)};{(broken ? 1 : 0)};{(locked ? 1 : 0)};{strength.ToString(System.Globalization.CultureInfo.InvariantCulture)};{(boarded ? 1 : 0)}";
    public void LoadState(string state)
    {
        var p = state.Split(';');
        if (p.Length < 4)
            return;
        open = p[0] == "1";
        locked = p[2] == "1";
        strength = float.Parse(p[3], System.Globalization.CultureInfo.InvariantCulture);
        if (p[1] == "1" && !broken)
            Break(false);
        transform.localRotation = open ? openRotation : closedRotation;
        if (p.Length > 4 && p[4] == "1" && !boarded)
            Board(false);
    }

    void OnEnable() => all.Add(this);

    void OnDisable() => all.Remove(this);

    void Awake()
    {
        closedRotation = transform.localRotation;
        openRotation = closedRotation * Quaternion.Euler(0f, openAngle, 0f);
        panel = GetComponentInChildren<Collider>();
    }

    void Update()
    {
        var target = open ? openRotation : closedRotation;
        transform.localRotation = Quaternion.Slerp(transform.localRotation, target, 1f - Mathf.Exp(-speed * Time.deltaTime));

        // Звук ломки идёт, пока в дверь бьют, и затихает через пару секунд после последнего удара.
        if (bashSound != null && bashSound.isPlaying && Time.time - lastBashTime > 2f)
        {
            bashSound.volume = Mathf.MoveTowards(bashSound.volume, 0f, Time.deltaTime * 0.5f);
            if (bashSound.volume <= 0f)
                bashSound.Stop();
        }
    }

    public override void Interact(PlayerInteractor player)
    {
        if (boarded)
        {
            Unboard(player);
            return;
        }
        if (locked)
        {
            if (needsItem && GameSession.Has(requiredItem))
            {
                locked = false;
                GameMessages.Show($"{Items.Name(requiredItem)} подошёл");
            }
            else
            {
                GameMessages.Show(lockedMessage);
                Sfx.Play(SoundId.Locked, transform.position + Vector3.up, 0.28f);
                return;
            }
        }
        open = !open;
        Sfx.Play(OpenCloseSound(), transform.position + Vector3.up, 0.42f);
    }

    SoundId OpenCloseSound() => metal ? SoundId.MetalDoor : open ? SoundId.DoorOpen : SoundId.DoorClose;

    public void Unlock(bool openNow)
    {
        locked = false;
        if (openNow && !open)
        {
            open = true;
            Sfx.Play(OpenCloseSound(), transform.position + Vector3.up, 0.5f, 0f);
        }
    }

    // Заколотить (Barricader): дверь закрывается, держит втрое больше ударов, изнутри её
    // можно только отодрать обратно.
    public void Board(bool sound = true)
    {
        boarded = true;
        open = false;
        strength = Mathf.Max(strength, 0f) + 180f;
        if (boards == null)
            boards = BuildBoards();
        boards.SetActive(true);
        if (sound)
            Sfx.Play(SoundId.Hammer, Center, 0.6f);
    }

    void Unboard(PlayerInteractor player)
    {
        var action = player.GetComponent<PlayerAction>();
        if (action == null || action.Busy)
            return;
        if (!GameSession.Has("crowbar") && !GameSession.Has("hammer"))
        {
            GameMessages.Show("Без монтировки или молотка доски не отодрать");
            return;
        }
        action.Begin("Отдираю доски", 5f, () =>
        {
            boarded = false;
            strength = Mathf.Min(strength, 90f);
            if (boards != null)
                boards.SetActive(false);
            GameSession.Add("planks", 1);
            GameMessages.Show("Отодрал доски. Одна уцелела");
        }, 9f, "Hammer");
    }

    // Доски крест-накрест поверх полотна с обеих сторон. Строятся по полотну в его текущем
    // (закрытом) положении и дальше двигаются вместе с петлёй.
    GameObject BuildBoards()
    {
        var root = new GameObject("Доски");
        root.transform.SetParent(transform, false);
        var p = panel != null ? panel.transform : transform;
        Vector3 s = p.lossyScale;
        bool alongX = Mathf.Abs(s.x) >= Mathf.Abs(s.z);
        Vector3 axis = alongX ? p.right : p.forward;
        Vector3 normal = alongX ? p.forward : p.right;
        float width = alongX ? Mathf.Abs(s.x) : Mathf.Abs(s.z);
        Vector3 center = panel != null ? panel.bounds.center : transform.position + Vector3.up;
        var mat = new Material(Shader.Find("Universal Render Pipeline/Lit")) { color = new Color(0.5f, 0.38f, 0.24f) };
        foreach (float side in new[] { -1f, 1f })
            foreach (float angle in new[] { 32f, -32f, 0f })
            {
                var plank = GameObject.CreatePrimitive(PrimitiveType.Cube);
                Destroy(plank.GetComponent<Collider>());
                plank.GetComponent<Renderer>().sharedMaterial = mat;
                plank.transform.position = center + normal * side * 0.07f + Vector3.up * (angle == 0f ? 0.55f : 0f);
                plank.transform.rotation = Quaternion.AngleAxis(angle, normal) * Quaternion.LookRotation(normal, Vector3.up);
                // Ось X доски — вдоль полотна.
                plank.transform.localScale = new Vector3(width * 1.3f, 0.14f, 0.03f);
                if (Vector3.Dot(plank.transform.right, axis) < 0f)
                    plank.transform.rotation *= Quaternion.Euler(0f, 180f, 0f);
                plank.transform.SetParent(root.transform, true);
            }
        return root;
    }

    // Удар «Серого» по закрытой двери.
    public void Bash(float damage)
    {
        if (!CanBeBashed)
            return;
        lastBashTime = Time.time;
        PlayBashSound();

        // Полотно вздрагивает от удара, потом Update возвращает его на место.
        transform.localRotation = closedRotation * Quaternion.Euler(0f, Random.Range(-4f, 4f), 0f);

        strength -= damage;
        if (strength <= 0f)
            Break();
    }

    void PlayBashSound()
    {
        if (bashSound == null)
        {
            var clip = Sfx.Clip(SoundId.DoorBash);
            if (clip == null)
                return;
            bashSound = gameObject.AddComponent<AudioSource>();
            bashSound.clip = clip;
            bashSound.loop = true;
            // Ломку слышно дальше обычных звуков: это предупреждение игроку.
            Sfx.Make3D(bashSound, 3f, 26f);
        }
        // Записи из Downloads тише исходной громкости на 35 % (как в CharacterSounds).
        bashSound.volume = 0.65f * Sfx.Volume;
        if (!bashSound.isPlaying)
        {
            bashSound.time = Random.Range(0f, bashSound.clip.length * 0.8f);
            bashSound.Play();
        }
    }

    void Break(bool announce = true)
    {
        broken = true;
        boarded = false;
        if (boards != null)
            boards.SetActive(false);
        locked = false;
        open = true;
        // Выломанная дверь висит криво и больше не закрывается.
        openRotation = closedRotation * Quaternion.Euler(8f, openAngle * 0.8f, 0f);
        if (!announce)
            return;
        Sfx.Play(SoundId.DoorClose, transform.position + Vector3.up, 0.6f, 0f);
        GameMessages.Show($"«Серые» выломали {doorName}!");
    }
}
