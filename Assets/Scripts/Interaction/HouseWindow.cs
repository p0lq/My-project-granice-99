using System.Collections.Generic;
using UnityEngine;

// Окно дома. Как в старой игре (climb_window, barricade):
//   E — пролезть на другую сторону. Целое стекло при этом разбивается: громко, «Серые» слышат.
//       Через разбитое лезть можно, но можно порезаться о края.
//   B — заколотить (Barricader): молоток, 2 доски, 2 горсти гвоздей. Заколоченное не пролезть,
//       зато «Серым» его ломать долго. Отодрать доски — монтировкой или молотком [E].
// Проём всегда закрыт невидимым коллайдером: ходить сквозь окно нельзя, только лезть.
public class HouseWindow : Interactable, ISaveable
{
    public enum State { Intact, Broken, Boarded }

    static readonly List<HouseWindow> all = new();
    public static IReadOnlyList<HouseWindow> All => all;

    [SerializeField] State state = State.Intact;
    [Tooltip("Целое стекло")]
    [SerializeField] GameObject glass;
    [Tooltip("Осколки по краям рамы, видны после того, как стекло разбили")]
    [SerializeField] GameObject shards;
    [Tooltip("Доски поперёк проёма")]
    [SerializeField] GameObject boards;
    [Tooltip("Насколько глубоко за окно переносится герой, м (от плоскости окна)")]
    [SerializeField] float climbDepth = 0.75f;
    [SerializeField] float boardStrength = 90f;

    float strength;
    string saveKey;

    public State Current => state;
    public bool CanBoard => state != State.Boarded;
    public Vector3 Center => transform.position + Vector3.up * 1.4f;

    public string SaveKey => saveKey ??= SaveKeys.Of(this, transform.position);
    public string SaveState() => $"{(int)state};{strength.ToString(System.Globalization.CultureInfo.InvariantCulture)}";
    public void LoadState(string s)
    {
        var p = s.Split(';');
        if (p.Length < 2)
            return;
        state = (State)int.Parse(p[0]);
        strength = float.Parse(p[1], System.Globalization.CultureInfo.InvariantCulture);
        Apply();
    }

    void OnEnable() => all.Add(this);
    void OnDisable() => all.Remove(this);

    void Awake()
    {
        strength = boardStrength;
        Apply();
    }

    void Apply()
    {
        if (glass != null) glass.SetActive(state == State.Intact);
        if (shards != null) shards.SetActive(state != State.Intact);
        if (boards != null) boards.SetActive(state == State.Boarded);
    }

    public override string Prompt => state switch
    {
        State.Intact => "Разбить окно и пролезть",
        State.Broken => "Пролезть в окно",
        _ => GameSession.Has("crowbar") || GameSession.Has("hammer") ? "Отодрать доски" : "Окно заколочено",
    };

    public override void Interact(PlayerInteractor player)
    {
        var action = player.GetComponent<PlayerAction>();
        if (action == null || action.Busy)
            return;
        if (state == State.Boarded)
        {
            if (!GameSession.Has("crowbar") && !GameSession.Has("hammer"))
            {
                GameMessages.Show("Без монтировки или молотка доски не отодрать");
                return;
            }
            action.Begin("Отдираю доски", 4f, () =>
            {
                state = State.Broken;
                Apply();
                GameSession.Add("planks", 1);
                GameMessages.Show("Отодрал доски. Одна уцелела");
            }, 9f, "Hammer");
            return;
        }
        Climb(player, action);
    }

    void Climb(PlayerInteractor player, PlayerAction action)
    {
        var body = player.transform;
        // Сторона, с которой стоит герой: лезем на противоположную.
        Vector3 normal = transform.forward;
        float side = Mathf.Sign(Vector3.Dot(body.position - transform.position, normal));
        Vector3 from = body.position;
        Vector3 to = transform.position - normal * side * climbDepth;
        to.y = from.y;
        if (Physics.CheckCapsule(to + Vector3.up * 0.5f, to + Vector3.up * 1.5f, 0.3f, ~0, QueryTriggerInteraction.Ignore))
        {
            GameMessages.Show("С той стороны не пролезть");
            return;
        }

        if (state == State.Intact)
        {
            state = State.Broken;
            Apply();
            Sfx.Play(SoundId.Glass, Center, 0.7f, 0.05f);
            player.GetComponent<PlayerCombat>()?.MakeNoise(14f);
            GameMessages.Show("Разбил окно. Это было громко");
        }
        bool cut = state == State.Broken && Random.value < 0.25f;
        var controller = body.GetComponent<CharacterController>();
        body.rotation = Quaternion.LookRotation(-normal * side);
        action.Begin("Лезу в окно", 1.4f, () =>
        {
            Teleport(body, controller, to);
            if (cut)
            {
                body.GetComponent<Health>()?.TakeDamage(8f, "glass");
                GameMessages.Show("Порезался о стекло");
            }
        }, 3f, "Climb", p =>
        {
            // Перелезаем по дуге через подоконник, а не проходим сквозь стену.
            Vector3 pos = Vector3.Lerp(from, to, Mathf.SmoothStep(0f, 1f, p));
            pos.y = from.y + Mathf.Sin(p * Mathf.PI) * 0.8f;
            Teleport(body, controller, pos);
        });
    }

    static void Teleport(Transform body, CharacterController controller, Vector3 position)
    {
        if (controller != null) controller.enabled = false;
        body.position = position;
        if (controller != null) controller.enabled = true;
    }

    public void Board()
    {
        state = State.Boarded;
        strength = boardStrength;
        Apply();
    }

    // Удар «Серого» по окну. Целое разбивается сразу, доски держат boardStrength урона.
    public bool Bash(float damage)
    {
        if (state == State.Intact)
        {
            state = State.Broken;
            Apply();
            Sfx.Play(SoundId.Glass, Center, 0.7f, 0.05f);
            return true;
        }
        if (state != State.Boarded)
            return false;
        strength -= damage;
        Sfx.Play(SoundId.DoorBash, Center, 0.4f, 0.1f);
        if (strength > 0f)
            return false;
        state = State.Broken;
        Apply();
        GameMessages.Show("«Серые» выломали доски на окне!");
        return true;
    }
}
