using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.UI;

// Окно разговора внизу экрана, как в Fallout 2: слева портрет собеседника
// (Resources/Portraits/<диалог>.png, его снимает сборщик сцены), имя и кто он,
// реплика печатается по буквам и звучит его голосом (Resources/Voice/<диалог>/<узел>),
// варианты ответа кнопками или клавишами 1–6. Пробел или клик по реплике — показать сразу.
// Пока окно открыто, игра стоит.
public class DialogueUI : MonoBehaviour
{
    public static DialogueUI Instance { get; private set; }
    public static bool IsOpen => Instance != null && Instance.panel != null && Instance.panel.activeSelf;

    const float LettersPerSecond = 45f;

    GameObject panel;
    Image portrait;
    Text portraitFallback;
    Text speakerText;
    Text titleText;
    Text lineText;
    RectTransform optionColumn;
    readonly List<Button> buttons = new();
    readonly List<Story.OptionDef> visibleOptions = new();
    AudioSource voice;

    Npc npc;
    Story.DialogueDef dialogue;
    string fullLine = "";
    float lineStarted;
    float lineDuration;

    void Awake()
    {
        Instance = this;
    }

    void OnDestroy()
    {
        if (Instance == this)
            Instance = null;
    }

    void Start()
    {
        Build();
        voice = gameObject.AddComponent<AudioSource>();
        voice.playOnAwake = false;
        voice.spatialBlend = 0f;
        voice.ignoreListenerPause = true;
    }

    void Build()
    {
        var canvas = UIFactory.Canvas("Диалог", 5).transform;
        var box = UIFactory.Image("Окно диалога", canvas, UIFactory.PanelColor);
        UIFactory.Place(box.rectTransform, new Vector2(0.5f, 0f), new Vector2(0f, 30f), new Vector2(1500f, 480f));
        panel = box.gameObject;

        var frame = UIFactory.Image("Рамка портрета", box.transform, new Color(0.35f, 0.28f, 0.18f));
        UIFactory.Place(frame.rectTransform, new Vector2(0f, 1f), new Vector2(28f, -28f), new Vector2(236f, 236f));
        portrait = UIFactory.Image("Портрет", frame.transform, Color.white);
        portrait.preserveAspect = true;
        var pr = UIFactory.Stretch(portrait.rectTransform);
        pr.offsetMin = new Vector2(6f, 6f);
        pr.offsetMax = new Vector2(-6f, -6f);
        portraitFallback = UIFactory.Text("Инициал", frame.transform, "", 120, TextAnchor.MiddleCenter);
        portraitFallback.color = UIFactory.AccentColor;
        UIFactory.Stretch(portraitFallback.rectTransform);

        speakerText = UIFactory.Text("Имя", box.transform, "", 32, TextAnchor.UpperCenter);
        speakerText.color = UIFactory.AccentColor;
        UIFactory.Place(speakerText.rectTransform, new Vector2(0f, 1f), new Vector2(18f, -272f), new Vector2(256f, 40f));
        titleText = UIFactory.Text("Кто", box.transform, "", 21, TextAnchor.UpperCenter);
        titleText.color = new Color(1f, 1f, 1f, 0.6f);
        UIFactory.Place(titleText.rectTransform, new Vector2(0f, 1f), new Vector2(18f, -312f), new Vector2(256f, 30f));

        lineText = UIFactory.Text("Реплика", box.transform, "", 26, TextAnchor.UpperLeft);
        lineText.supportRichText = true;
        UIFactory.Place(lineText.rectTransform, new Vector2(0f, 1f), new Vector2(296f, -30f), new Vector2(1170f, 190f));
        var skip = lineText.gameObject.AddComponent<Button>();
        skip.transition = Selectable.Transition.None;
        skip.onClick.AddListener(Reveal);

        optionColumn = UIFactory.Rect("Ответы", box.transform);
        UIFactory.Place(optionColumn, new Vector2(0f, 0f), new Vector2(296f, 24f), new Vector2(1170f, 230f));
        var layout = optionColumn.gameObject.AddComponent<VerticalLayoutGroup>();
        layout.childAlignment = TextAnchor.LowerLeft;
        layout.spacing = 6f;
        layout.childControlHeight = true;
        layout.childControlWidth = true;
        layout.childForceExpandHeight = false;
        layout.childForceExpandWidth = true;

        panel.SetActive(false);
    }

    public void Open(Npc speaker, string dialogueId)
    {
        dialogue = Story.Dialogue(dialogueId);
        if (dialogue == null || GameManager.Instance == null)
        {
            Debug.LogWarning($"Диалога «{dialogueId}» нет в Story.json");
            return;
        }
        npc = speaker;
        npc.Talking = true;
        GameManager.Instance.EnterDialogue();
        panel.SetActive(true);

        var tex = Resources.Load<Texture2D>("Portraits/" + dialogueId);
        portrait.sprite = tex != null ? Sprite.Create(tex, new Rect(0, 0, tex.width, tex.height), new Vector2(0.5f, 0.5f)) : null;
        portrait.enabled = tex != null;
        portraitFallback.text = tex == null && !string.IsNullOrEmpty(npc.NpcName) ? npc.NpcName.Substring(0, 1) : "";
        speakerText.text = npc.NpcName;
        titleText.text = npc.Title;
        Show(dialogue.start);
    }

    void Show(string nodeId)
    {
        var node = Story.Node(dialogue, nodeId);
        if (node == null)
        {
            Close();
            return;
        }
        Story.Apply(node.effects);

        fullLine = node.text;
        lineStarted = Time.unscaledTime;
        var clip = Resources.Load<AudioClip>($"Voice/{dialogue.id}/{nodeId}");
        voice.Stop();
        if (clip != null)
        {
            voice.clip = clip;
            voice.volume = 0.9f * Sfx.Volume;
            voice.Play();
        }
        // Текст печатается в темпе голоса, а без записи — 45 букв в секунду.
        lineDuration = clip != null ? Mathf.Max(0.5f, clip.length * 0.85f) : fullLine.Length / LettersPerSecond;
        lineText.text = "";

        foreach (var b in buttons)
            Destroy(b.gameObject);
        buttons.Clear();
        visibleOptions.Clear();

        if (node.options != null)
            foreach (var option in node.options)
                if (Story.Allowed(option))
                    visibleOptions.Add(option);

        for (int i = 0; i < visibleOptions.Count; i++)
        {
            var option = visibleOptions[i];
            var button = UIFactory.Button(optionColumn, $"{i + 1}. {option.text}", () => Choose(option));
            var label = button.GetComponentInChildren<Text>();
            label.alignment = TextAnchor.MiddleLeft;
            label.fontSize = 24;
            label.rectTransform.offsetMin = new Vector2(16f, 0f);
            var element = button.GetComponent<LayoutElement>();
            element.preferredHeight = 44f;
            buttons.Add(button);
        }
        if (buttons.Count > 0 && EventSystem.current != null)
            EventSystem.current.SetSelectedGameObject(buttons[0].gameObject);
    }

    void Reveal() => lineStarted = Time.unscaledTime - lineDuration;

    void Choose(Story.OptionDef option)
    {
        Story.Apply(option.effects);
        if (string.IsNullOrEmpty(option.next) || option.next == "end")
            Close();
        else
            Show(option.next);
    }

    void Close()
    {
        voice.Stop();
        panel.SetActive(false);
        if (npc != null)
            npc.Talking = false;
        npc = null;
        if (GameManager.Instance != null)
            GameManager.Instance.Resume();
    }

    void Update()
    {
        if (!panel.activeSelf || Keyboard.current == null)
            return;
        float t = lineDuration <= 0f ? 1f : Mathf.Clamp01((Time.unscaledTime - lineStarted) / lineDuration);
        int letters = Mathf.RoundToInt(fullLine.Length * t);
        if (lineText.text.Length != letters)
            lineText.text = fullLine.Substring(0, letters);
        if (Keyboard.current.spaceKey.wasPressedThisFrame)
            Reveal();
        for (int i = 0; i < buttons.Count && i < 6; i++)
            if (Keyboard.current[Key.Digit1 + i].wasPressedThisFrame)
            {
                buttons[i].onClick.Invoke();
                return;
            }
    }
}
