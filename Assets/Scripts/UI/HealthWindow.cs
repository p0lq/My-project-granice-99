using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

// Окно состояния [H]: здоровье, потребности, болезнь и список состояний героя.
// Лечение — бинтами и лекарствами из инвентаря (ПКМ по предмету).
public class HealthWindow : GameWindows.Window
{
    Text stats;

    public override void Build(Transform canvas)
    {
        var box = UIFactory.Window(canvas, "Состояние", new Vector2(640f, 620f), out root, GameWindows.Close);
        stats = UIFactory.Text("Состояние", box, "", 22, TextAnchor.UpperLeft);
        stats.supportRichText = true;
        UIFactory.Place(stats.rectTransform, new Vector2(0f, 1f), new Vector2(30f, -86f), new Vector2(580f, 510f));
    }

    public override void Refresh()
    {
        var s = GameSession.Data;
        var player = GameObject.FindWithTag("Player");
        var health = player != null ? player.GetComponent<Health>() : null;
        var needs = player != null ? player.GetComponent<PlayerNeeds>() : null;

        float hp = health != null ? health.Current : 0f, max = health != null ? health.Max : 100f;
        string Bar(string name, float v)
        {
            string color = v > 70f ? "#e06050" : v > 40f ? "#e0b050" : "#a0d080";
            return $"{name}: <color={color}>{v:0}</color>";
        }
        var lines = new List<string>
        {
            $"<b>{s.heroName}</b>   {WorldClock.Text}",
            $"Здоровье: {hp:0} / {max:0}",
            Bar("Голод", s.hunger), Bar("Жажда", s.thirst), Bar("Усталость", s.fatigue), Bar("Болезнь", s.disease),
            "", "<b>Состояния</b>",
        };
        if (needs != null)
            foreach (var (text, level) in needs.Moodles())
                lines.Add(new string('!', level) + " " + text);
        lines.Add("");
        lines.Add("Лечиться — бинтами, зелёнкой и таблетками из инвентаря. Спать — на кровати [E]. Болезнь лечится антидотом «ПФ-2» и углём, в пыли спасает респиратор.");
        stats.text = string.Join("\n", lines);
    }
}
