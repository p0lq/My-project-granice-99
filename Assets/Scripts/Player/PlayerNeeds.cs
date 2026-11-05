using System.Collections.Generic;
using UnityEngine;

// Потребности героя: голод, жажда, усталость (сон) от 0 (всё хорошо) до 100 (смертельно)
// и болезнь 0..100. Болезнь набирается в пыли без респиратора, от сырого мяса и грязной воды,
// от укусов «Серых»; лечится антидотом, углём и отваром колючки. Все скорости «за игровую минуту».
[RequireComponent(typeof(Health))]
public class PlayerNeeds : MonoBehaviour
{
    [Tooltip("Сколько болезни в минуту набирается в облаке пыли без респиратора")]
    [SerializeField] float dustRate = 1.5f;

    Health health;
    PlayerMovement movement;
    float dustUntil;

    SessionData S => GameSession.Data;

    public bool Sleeping { get; private set; }
    public bool InDust => Time.time < dustUntil;

    void Awake()
    {
        health = GetComponent<Health>();
        movement = GetComponent<PlayerMovement>();
        health.Damaged += OnHurt;
    }

    void Update()
    {
        var clock = WorldClock.Instance;
        if (clock == null || health.IsDead)
            return;
        float mins = clock.DeltaMinutes;
        if (mins <= 0f)
            return;

        UpdateNeeds(mins);
        if (S.disease >= 100f)
            health.Drain(health.Current);

        if (Sleeping && (S.fatigue <= 2f || EnemiesClose()))
            WakeUp(S.fatigue <= 2f ? "Выспался" : "Проснулся: рядом «Серые»!");
    }

    void UpdateNeeds(float mins)
    {
        bool running = movement != null && movement.IsRunning;
        float kSleep = Sleeping ? 0.5f : 1f;

        S.hunger = Mathf.Min(100f, S.hunger + 0.065f * (GameSession.HasTrait("glutton") ? 1.3f : 1f) * kSleep * mins);
        S.thirst = Mathf.Min(100f, S.thirst + 0.09f * (running ? 1.5f : 1f) * kSleep * mins);

        if (Sleeping)
            S.fatigue = Mathf.Max(0f, S.fatigue - 0.4f * mins);
        else
        {
            float rate = 0.055f;
            if (running) rate *= GameSession.HasTrait("asthma") ? 2.2f : 1.8f;
            S.fatigue = Mathf.Min(100f, S.fatigue + rate * mins);
        }

        UpdateDisease(mins);

        float dmg = 0f;
        if (S.hunger >= 90f) dmg += 0.03f;
        if (S.thirst >= 90f) dmg += 0.06f;
        if (S.disease >= 50f) dmg += 0.02f;
        if (dmg > 0f)
            health.Drain(dmg * mins);
        else if (S.hunger < 70f && S.thirst < 70f && S.disease < 30f)
            health.Heal((Sleeping ? 0.06f : 0.02f) * mins);
    }

    void UpdateDisease(float mins)
    {
        float exposure = InDust ? dustRate : 0f;
        var face = GameSession.Equipped("face");
        if (exposure > 0f && face != null && face.charge > 0f)
        {
            // Фильтр защищает, но тратится.
            face.charge = Mathf.Max(0f, face.charge - mins * 3f);
            if (face.charge <= 0f)
                GameMessages.Show("Фильтр забился! Нужен новый");
            exposure = 0f;
        }
        if (GameSession.HasTrait("asthma"))
            exposure *= 1.5f;

        float before = S.disease;
        if (exposure > 0f)
            S.disease += exposure * mins;
        else if (S.disease >= 40f)
            S.disease += 0.006f * mins; // запущенная болезнь сама не проходит
        else
            S.disease = Mathf.Max(0f, S.disease - 0.01f * mins);
        S.disease = Mathf.Min(100f, S.disease);

        if (before < 15f && S.disease >= 15f) GameMessages.Show("Тебе нехорошо. Горло дерёт, мутит");
        if (before < 40f && S.disease >= 40f) GameMessages.Show("Тебя лихорадит. Болезнь сама не пройдёт");
        if (before < 70f && S.disease >= 70f) GameMessages.Show("Голова плывёт. Голоса... Нужен антидот!");
    }

    // Вызывают «Серые» и бандиты. Урон по здоровью уже прошёл в Health.
    void OnHurt(float amount)
    {
        if (Sleeping)
            WakeUp("Проснулся от удара!");
        float protection = Mathf.Min(0.6f, GameSession.EquipSum("protect"));
        if (health.LastDamageKind == "infected" && Random.value < 0.2f * (1f - protection))
        {
            S.disease = Mathf.Min(100f, S.disease + Random.Range(8f, 16f));
            GameMessages.Show("Укус жжёт... Штамм попал в кровь");
        }
    }

    // ---------------------------------------------------------------- влияние на героя

    public float SpeedMultiplier
    {
        get
        {
            float k = 1f;
            if (S.fatigue > 80f) k *= 0.75f;
            float over = GameSession.Weight() / GameSession.CarryLimit();
            if (over > 1.5f) k *= 0.4f;
            else if (over > 1f) k *= 0.7f;
            return k;
        }
    }

    public float MeleeMultiplier
    {
        get
        {
            float k = 1f + 0.08f * GameSession.Skill("melee");
            if (S.fatigue > 80f) k *= 0.7f;
            if (GameSession.HasTrait("weak")) k *= 0.8f;
            return k;
        }
    }

    public float NoiseMultiplier
    {
        get
        {
            float k = GameSession.HasTrait("clumsy") ? 1.3f : 1f;
            if (movement != null && movement.IsCrouching)
                k *= Mathf.Max(0.25f, 0.55f - 0.04f * GameSession.Skill("sneak")) / 0.55f;
            return k;
        }
    }

    // Отметка «стою в пыли». Ставит DamageZone каждый кадр, пока игрок внутри.
    public void MarkDust() => dustUntil = Time.time + 0.2f;

    // ---------------------------------------------------------------- сон

    public bool CanSleep(out string reason)
    {
        reason = null;
        if (S.fatigue < 25f)
            reason = "Спать пока не хочется";
        else if (EnemiesClose())
            reason = "Нельзя спать: рядом «Серые»";
        return reason == null;
    }

    public void Sleep()
    {
        Sleeping = true;
        if (GameSession.Data.hardcore && GameManager.Instance != null)
            GameManager.Instance.SaveNow();
        if (movement != null) movement.CanMove = false;
        if (WorldClock.Instance != null) WorldClock.Instance.Sleeping = true;
        GameMessages.Show("Ты лёг спать...");
    }

    public void WakeUp(string message)
    {
        if (!Sleeping)
            return;
        Sleeping = false;
        if (movement != null && !health.IsDead) movement.CanMove = true;
        if (WorldClock.Instance != null) WorldClock.Instance.Sleeping = false;
        GameMessages.Show($"{message}. {WorldClock.Text}");
    }

    bool EnemiesClose()
    {
        foreach (var e in EnemyAI.All)
            if (e != null && e.Current != EnemyAI.State.Dead && Vector3.Distance(e.transform.position, transform.position) < 12f)
                return true;
        return false;
    }

    // ---------------------------------------------------------------- еда и лекарства

    // Съесть, выпить или применить лекарство. Бинт, зелёнка, шина и анальгин просто
    // возвращают здоровье (поле heal), навык первой помощи и черта «врач» усиливают их.
    public bool Consume(ItemStack stack)
    {
        var def = stack.Def;
        if (def == null)
            return false;

        if (def.type == "medical")
        {
            switch (def.S("med"))
            {
                case "heal":
                    float bonus = 1f + 0.1f * GameSession.Skill("firstaid") + (GameSession.HasTrait("doctor") ? 0.3f : 0f);
                    health.Heal(def.F("heal") * bonus);
                    GameSession.AddXp("firstaid", 10f);
                    GameMessages.Show($"Подлечился: {def.name}");
                    break;
                case "charcoal":
                    S.disease = Mathf.Max(0f, S.disease - 25f);
                    GameMessages.Show("Выпил активированный уголь. Мутить стало меньше");
                    break;
                case "antidote":
                    S.disease = 0f;
                    GameMessages.Show("Ввёл антидот «ПФ-2». Болезнь отступает");
                    break;
                default:
                    return false;
            }
            GameSession.RemoveStack(stack);
            return true;
        }

        if (def.type != "food" && def.type != "drink")
            return false;
        S.hunger = Mathf.Clamp(S.hunger + def.F("hunger"), 0f, 100f);
        S.thirst = Mathf.Clamp(S.thirst + def.F("thirst"), 0f, 100f);
        if (def.Has("disease"))
            S.disease = Mathf.Max(0f, S.disease + def.F("disease"));
        if (def.Has("poison"))
        {
            float chance = def.F("poison_chance", 1f);
            float amount = def.F("poison");
            if (GameSession.HasTrait("stomach")) { chance /= 2f; amount /= 2f; }
            if (Random.value < chance)
            {
                S.disease = Mathf.Min(100f, S.disease + amount * 0.6f);
                GameMessages.Show("Живот скрутило... Похоже на отравление");
            }
        }
        GameMessages.Show($"{(def.type == "drink" ? "Выпил" : "Съел")}: {def.name}");
        GameSession.RemoveStack(stack);
        if (def.Has("leaves"))
            GameSession.Add(def.S("leaves"));
        return true;
    }

    // ---------------------------------------------------------------- состояния для HUD

    // Список состояний (текст, уровень 1..3), как «мудлы» в старой игре.
    public List<(string text, int level)> Moodles()
    {
        var list = new List<(string, int)>();
        void Add(float value, float[] th, string[] names)
        {
            for (int i = th.Length - 1; i >= 0; i--)
                if (value >= th[i]) { list.Add((names[i], i + 1)); return; }
        }
        Add(S.hunger, new[] { 40f, 70f, 90f }, new[] { "Голод", "Сильный голод", "Истощение" });
        Add(S.thirst, new[] { 40f, 70f, 90f }, new[] { "Жажда", "Сильная жажда", "Обезвоживание" });
        Add(S.fatigue, new[] { 50f, 80f, 95f }, new[] { "Усталость", "Изнеможение", "Валится с ног" });
        Add(S.disease, new[] { 15f, 40f, 70f }, new[] { "Недомогание", "Лихорадка", "Бред" });
        if (GameSession.Weight() > GameSession.CarryLimit()) list.Add(("Перегруз", 1));
        return list;
    }
}
