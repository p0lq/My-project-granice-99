using System;
using UnityEngine;
using UnityEngine.UI;

// Действие, которое занимает время: съесть, выпить, перезарядить, пролезть в окно,
// заколотить окно или дверь. Как start_action в старой игре: полоска над героем,
// герой стоит на месте, удар по нему или движение (если разрешено прервать) отменяют действие.
[RequireComponent(typeof(PlayerMovement))]
public class PlayerAction : MonoBehaviour
{
    public static PlayerAction Instance { get; private set; }

    PlayerMovement movement;
    Health health;
    CharacterAnimator characterAnimator;
    PlayerCombat combat;

    string label;
    float started;
    float duration;
    Action done;
    Action<float> tick;
    float noiseRadius;
    float nextNoise;
    float lastHealth;

    RectTransform barRoot;
    RectTransform fill;
    Text caption;

    public bool Busy => done != null;
    public float Progress => Busy ? Mathf.Clamp01((Time.time - started) / duration) : 0f;

    void Awake()
    {
        Instance = this;
        movement = GetComponent<PlayerMovement>();
        health = GetComponent<Health>();
        combat = GetComponent<PlayerCombat>();
        characterAnimator = GetComponentInChildren<CharacterAnimator>();
    }

    void OnDestroy()
    {
        if (Instance == this)
            Instance = null;
    }

    // anim — имя триггера аниматора (Eat, Drink, Reload, Climb, Hammer). Если такого состояния
    // в контроллере нет, герой просто стоит. tick получает долю 0..1 каждый кадр.
    public bool Begin(string text, float seconds, Action onDone, float noise = 0f, string anim = null, Action<float> onTick = null)
    {
        if (Busy || (health != null && health.IsDead))
            return false;
        label = text;
        started = Time.time;
        duration = Mathf.Max(0.1f, seconds);
        done = onDone;
        tick = onTick;
        noiseRadius = noise;
        nextNoise = Time.time;
        lastHealth = health != null ? health.Current : 0f;
        if (anim != null && characterAnimator != null)
            characterAnimator.PlayAction(anim);
        ShowBar(true);
        return true;
    }

    public void Cancel(string why = null)
    {
        if (!Busy)
            return;
        done = null;
        tick = null;
        ShowBar(false);
        if (characterAnimator != null)
            characterAnimator.StopAction();
        if (why != null)
            GameMessages.Show(why);
    }

    void Update()
    {
        if (!Busy)
            return;
        if (health != null && (health.IsDead || health.Current < lastHealth - 0.01f))
        {
            Cancel(health.IsDead ? null : $"Прервано: {label.ToLowerInvariant()}");
            return;
        }
        movement.Lock(0.1f);
        float p = Progress;
        tick?.Invoke(p);
        if (noiseRadius > 0f && combat != null && Time.time >= nextNoise)
        {
            combat.MakeNoise(noiseRadius);
            nextNoise = Time.time + 0.8f;
        }
        UpdateBar(p);
        if (p < 1f)
            return;
        var action = done;
        done = null;
        tick = null;
        ShowBar(false);
        if (characterAnimator != null)
            characterAnimator.StopAction();
        action();
    }

    void ShowBar(bool show)
    {
        if (barRoot == null)
        {
            var canvas = UIFactory.Canvas("Действие", 6).transform;
            barRoot = UIFactory.Rect("Полоса действия", canvas);
            UIFactory.Place(barRoot, new Vector2(0.5f, 0f), new Vector2(0f, 230f), new Vector2(360f, 58f));
            caption = UIFactory.Text("Что делаю", barRoot, "", 22, TextAnchor.UpperCenter);
            UIFactory.Place(caption.rectTransform, new Vector2(0.5f, 1f), Vector2.zero, new Vector2(360f, 28f));
            var bar = UIFactory.Bar("Прогресс", barRoot, UIFactory.AccentColor, out fill);
            UIFactory.Place(bar, new Vector2(0.5f, 0f), new Vector2(0f, 4f), new Vector2(340f, 16f));
        }
        barRoot.gameObject.SetActive(show);
        if (show)
        {
            caption.text = label + "…";
            UIFactory.SetBar(fill, 0f);
        }
    }

    void UpdateBar(float p)
    {
        if (fill != null)
            UIFactory.SetBar(fill, p);
    }
}
