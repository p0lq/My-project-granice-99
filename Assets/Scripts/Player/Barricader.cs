using UnityEngine;
using UnityEngine.InputSystem;

// [B] — заколотить ближайшее окно или закрытую дверь (barricade в старой игре).
// Нужны молоток, 2 доски и 2 горсти гвоздей. Время зависит от навыка «Плотницкое дело»,
// стук молотка слышно далеко.
[RequireComponent(typeof(PlayerAction))]
public class Barricader : MonoBehaviour
{
    [SerializeField] float reach = 2f;

    PlayerAction action;

    void Awake() => action = GetComponent<PlayerAction>();

    void Update()
    {
        var kb = Keyboard.current;
        if (kb == null || !kb.bKey.wasPressedThisFrame || action.Busy || GameWindows.AnyOpen || DialogueUI.IsOpen)
            return;
        if (GameManager.Instance != null && GameManager.Instance.Current != GameManager.State.Playing)
            return;

        Vector3 me = transform.position + Vector3.up;
        HouseWindow window = null;
        float best = reach;
        foreach (var w in HouseWindow.All)
        {
            float d = Vector3.Distance(me, w.Center);
            if (w.CanBoard && d < best) { best = d; window = w; }
        }
        Door door = null;
        foreach (var d in FindObjectsByType<Door>())
        {
            float dist = Vector3.Distance(me, d.Center);
            if (d.CanBoard && d.CanBeBashed && dist < best) { best = dist; door = d; window = null; }
        }
        if (window == null && door == null)
        {
            GameMessages.Show("Рядом нет окна или закрытой двери, которые можно заколотить");
            return;
        }
        if (!GameSession.Has("hammer") || GameSession.Count("planks") < 2 || GameSession.Count("nails") < 2)
        {
            GameMessages.Show("Нужны молоток, 2 доски и 2 горсти гвоздей");
            return;
        }

        float time = Mathf.Max(2f, 5f - 0.4f * GameSession.Skill("carpentry"));
        Vector3 look = (window != null ? window.Center : door.Center) - transform.position;
        look.y = 0f;
        if (look.sqrMagnitude > 0.01f)
            transform.rotation = Quaternion.LookRotation(look);
        float nextKnock = 0f;
        action.Begin(window != null ? "Заколачиваю окно" : "Заколачиваю дверь", time, () =>
        {
            GameSession.Remove("planks", 2);
            GameSession.Remove("nails", 2);
            if (window != null) window.Board();
            else door.Board();
            GameMessages.Show(window != null ? "Окно заколочено" : "Дверь заколочена");
            GameSession.AddXp("carpentry", 20f);
        }, 12f, "Hammer", p =>
        {
            if (p >= nextKnock)
            {
                Sfx.Play(SoundId.Hammer, transform.position + Vector3.up, 0.55f, 0.08f);
                nextKnock = p + 0.33f;
            }
        });
    }
}
