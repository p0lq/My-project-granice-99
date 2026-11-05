using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

// Карта [M]: снимок уровня сверху под «туманом» неоткрытых мест, стрелка героя,
// подписи мест (MapMarker), текущая цель. Колесо мыши приближает, ЛКМ-перетаскивание двигает.
public class MapWindow : GameWindows.Window
{
    const float View = 720f;

    RectTransform viewport;
    RectTransform content;
    RawImage map;
    RawImage fog;
    RectTransform arrow;
    Text title;
    Text objective;
    Text legend;
    readonly List<(MapMarker marker, Image dot, Text label)> labels = new();
    float zoom = 1f;
    Vector2 pan;

    public override void Build(Transform canvas)
    {
        var box = UIFactory.Window(canvas, "Карта", new Vector2(1240f, 840f), out root, GameWindows.Close);
        title = UIFactory.Text("Название", box, "", 22, TextAnchor.UpperLeft);
        UIFactory.Place(title.rectTransform, new Vector2(0f, 1f), new Vector2(200f, -28f), new Vector2(600f, 34f));

        viewport = UIFactory.Image("Окно карты", box, new Color(0.07f, 0.06f, 0.05f)).rectTransform;
        UIFactory.Place(viewport, new Vector2(0f, 1f), new Vector2(30f, -86f), new Vector2(View, View));
        viewport.gameObject.AddComponent<RectMask2D>();
        var drag = viewport.gameObject.AddComponent<MapDrag>();
        drag.window = this;

        content = UIFactory.Rect("Карта", viewport);
        content.anchorMin = content.anchorMax = new Vector2(0.5f, 0.5f);
        content.sizeDelta = new Vector2(View, View);
        map = new GameObject("Снимок", typeof(RectTransform), typeof(RawImage)).GetComponent<RawImage>();
        map.transform.SetParent(content, false);
        map.raycastTarget = false;
        UIFactory.Stretch(map.rectTransform);
        fog = new GameObject("Туман", typeof(RectTransform), typeof(RawImage)).GetComponent<RawImage>();
        fog.transform.SetParent(content, false);
        fog.raycastTarget = false;
        UIFactory.Stretch(fog.rectTransform);

        var arrowImage = UIFactory.Image("Герой", content, new Color(1f, 0.85f, 0.3f));
        arrowImage.raycastTarget = false;
        arrow = arrowImage.rectTransform;
        arrow.sizeDelta = new Vector2(14f, 22f);
        arrow.anchorMin = arrow.anchorMax = new Vector2(0f, 0f);
        var nose = UIFactory.Image("Нос", arrow, new Color(0.95f, 0.3f, 0.2f));
        nose.raycastTarget = false;
        UIFactory.Place(nose.rectTransform, new Vector2(0.5f, 1f), new Vector2(0f, 4f), new Vector2(8f, 8f));

        objective = UIFactory.Text("Цель", box, "", 22, TextAnchor.UpperLeft);
        objective.color = UIFactory.AccentColor;
        UIFactory.Place(objective.rectTransform, new Vector2(1f, 1f), new Vector2(-30f, -86f), new Vector2(400f, 140f));
        legend = UIFactory.Text("Условные знаки", box, "", 19, TextAnchor.UpperLeft);
        legend.supportRichText = true;
        UIFactory.Place(legend.rectTransform, new Vector2(1f, 1f), new Vector2(-30f, -240f), new Vector2(400f, 520f));
    }

    public void Zoom(float delta, Vector2 localPoint)
    {
        float old = zoom;
        zoom = Mathf.Clamp(zoom * (delta > 0f ? 1.2f : 1f / 1.2f), 1f, 5f);
        // Приближаем к точке под курсором.
        pan = (pan - localPoint) * (zoom / old) + localPoint;
        Clamp();
    }

    public void Pan(Vector2 delta)
    {
        pan += delta;
        Clamp();
    }

    void Clamp()
    {
        float limit = View * (zoom - 1f) / 2f;
        pan.x = Mathf.Clamp(pan.x, -limit, limit);
        pan.y = Mathf.Clamp(pan.y, -limit, limit);
    }

    public override void Refresh()
    {
        var info = MapInfo.Current;
        if (info == null)
        {
            title.text = "Карты этого места нет";
            map.texture = null;
            return;
        }
        title.text = info.Title switch { "Village" => "Район Сарыкудук", "Bunker" => "Бункер «Подземка»", _ => info.Title };
        map.texture = info.MapTexture;
        fog.texture = info.Fog;
        objective.text = string.IsNullOrEmpty(GameSession.Objective) ? "" : "Цель:\n" + GameSession.Objective;

        foreach (var l in labels)
            if (l.dot != null) Object.Destroy(l.dot.gameObject);
        labels.Clear();
        foreach (var m in MapMarker.All)
        {
            var dot = UIFactory.Image("Метка", content, KindColor(m.Type));
            dot.raycastTarget = false;
            dot.rectTransform.anchorMin = dot.rectTransform.anchorMax = Vector2.zero;
            dot.rectTransform.sizeDelta = new Vector2(12f, 12f);
            var text = UIFactory.Text("Подпись", dot.transform, m.Label, 17, TextAnchor.MiddleLeft);
            text.raycastTarget = false;
            text.gameObject.AddComponent<Outline>().effectColor = new Color(0f, 0f, 0f, 0.9f);
            UIFactory.Place(text.rectTransform, new Vector2(1f, 0.5f), new Vector2(214f, 0f), new Vector2(200f, 26f));
            labels.Add((m, dot, text));
        }
        legend.text = "<b>Условные знаки</b>\n" +
            $"<color=#{Hex(KindColor(MapMarker.Kind.Place))}>■</color> место\n" +
            $"<color=#{Hex(KindColor(MapMarker.Kind.People))}>■</color> люди\n" +
            $"<color=#{Hex(KindColor(MapMarker.Kind.Water))}>■</color> вода, колодец\n" +
            $"<color=#{Hex(KindColor(MapMarker.Kind.Danger))}>■</color> опасно\n" +
            $"<color=#{Hex(KindColor(MapMarker.Kind.Bandits))}>■</color> бандиты\n" +
            $"<color=#{Hex(KindColor(MapMarker.Kind.Exit))}>■</color> спуск, выход\n\n" +
            "Тёмное — места, где ты ещё не был.\nКолесо мыши — приблизить, перетащи карту — сдвинуть.";
        Tick();
    }

    static string Hex(Color c) => ColorUtility.ToHtmlStringRGB(c);

    static Color KindColor(MapMarker.Kind kind) => kind switch
    {
        MapMarker.Kind.Water => new Color(0.4f, 0.7f, 0.95f),
        MapMarker.Kind.Danger => new Color(0.95f, 0.75f, 0.2f),
        MapMarker.Kind.Bandits => new Color(0.9f, 0.3f, 0.25f),
        MapMarker.Kind.People => new Color(0.5f, 0.85f, 0.45f),
        MapMarker.Kind.Exit => new Color(0.8f, 0.5f, 0.95f),
        _ => new Color(0.95f, 0.92f, 0.85f),
    };

    public override void Tick()
    {
        var info = MapInfo.Current;
        if (info == null)
            return;
        content.sizeDelta = new Vector2(View, View) * zoom;
        content.anchoredPosition = pan;
        Vector2 size = content.sizeDelta;
        var player = GameObject.FindWithTag("Player");
        if (player != null)
        {
            Vector2 uv = info.WorldToMap(player.transform.position);
            arrow.anchoredPosition = new Vector2(uv.x * size.x, uv.y * size.y);
            arrow.localRotation = Quaternion.Euler(0f, 0f, -player.transform.eulerAngles.y);
        }
        foreach (var (marker, dot, label) in labels)
        {
            if (marker == null) continue;
            bool visible = marker.Known || info.Seen(marker.transform.position);
            dot.gameObject.SetActive(visible);
            Vector2 uv = info.WorldToMap(marker.transform.position);
            dot.rectTransform.anchoredPosition = new Vector2(uv.x * size.x, uv.y * size.y);
        }
    }

    class MapDrag : MonoBehaviour, UnityEngine.EventSystems.IDragHandler, UnityEngine.EventSystems.IScrollHandler
    {
        public MapWindow window;
        public void OnDrag(UnityEngine.EventSystems.PointerEventData e) => window.Pan(e.delta);
        public void OnScroll(UnityEngine.EventSystems.PointerEventData e)
        {
            RectTransformUtility.ScreenPointToLocalPointInRectangle((RectTransform)transform, e.position, e.pressEventCamera, out var local);
            window.Zoom(e.scrollDelta.y, local);
        }
    }
}
