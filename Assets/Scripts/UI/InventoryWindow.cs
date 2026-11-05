using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

// Окно инвентаря [I]. Слева 40 клеток с вещами, посередине что надето,
// справа открытый ящик (шкаф, холодильник, тело) или вещи на земле рядом.
// ЛКМ по вещи - выбрать её (справа описание и кнопки), ПКМ - сразу использовать.
// Клик по вещи в ящике или на земле - забрать её.
public class InventoryWindow : GameWindows.Window
{
    // клетки рюкзака
    InventorySlot[] cells = new InventorySlot[40];
    // клетки надетого
    string[] slotNames = { "weapon", "head", "body", "face", "back", "light" };
    string[] slotLabels = { "Оружие", "Голова", "Тело", "Лицо", "Рюкзак", "Свет" };
    InventorySlot[] slotCells = new InventorySlot[6];
    // клетки ящика или земли
    InventorySlot[] boxCells = new InventorySlot[20];

    // какой ящик сейчас открыт (null - ящика нет, показываем землю)
    static SearchContainer openBox;
    // предметы на земле рядом и их объекты, чтобы можно было подобрать
    List<Collectible> groundObjects = new List<Collectible>();

    Text weightText;
    Text boxTitle;
    Text boxHint;
    Button takeAllButton;
    Text infoTitle;
    Text infoText;
    Image infoIcon;
    RectTransform infoButtons;

    ItemStack selected;

    // это вызывает ящик, когда его открывают
    public static void OpenWith(SearchContainer container)
    {
        openBox = container;
        GameWindows.Open("inventory");
    }

    public override void Build(Transform canvas)
    {
        RectTransform box = UIFactory.Window(canvas, "Инвентарь", new Vector2(1860f, 820f), out root, GameWindows.Close);

        // рюкзак 8 x 5
        int n = 0;
        for (int row = 0; row < 5; row++)
        {
            for (int col = 0; col < 8; col++)
            {
                cells[n] = InventorySlot.Create(box, new Vector2(30f + col * 100f, -90f - row * 100f), this, null, false);
                n++;
            }
        }

        // надетое
        Text equipTitle = UIFactory.Text("Надето", box, "Надето", 26, TextAnchor.UpperLeft);
        UIFactory.Place(equipTitle.rectTransform, new Vector2(0f, 1f), new Vector2(850f, -86f), new Vector2(300f, 34f));
        for (int i = 0; i < 6; i++)
        {
            float x = 850f;
            if (i % 2 == 1)
                x = 1000f;
            float y = -126f - (i / 2) * 124f;
            slotCells[i] = InventorySlot.Create(box, new Vector2(x, y), this, slotNames[i], false);
            Text label = UIFactory.Text("Подпись", box, slotLabels[i], 18, TextAnchor.UpperCenter);
            UIFactory.Place(label.rectTransform, new Vector2(0f, 1f), new Vector2(x - 2f, y - 96f), new Vector2(100f, 24f));
        }

        // ящик или земля 4 x 5
        boxTitle = UIFactory.Text("Контейнер", box, "", 26, TextAnchor.UpperLeft);
        boxTitle.color = UIFactory.AccentColor;
        UIFactory.Place(boxTitle.rectTransform, new Vector2(0f, 1f), new Vector2(1170f, -86f), new Vector2(400f, 34f));
        n = 0;
        for (int row = 0; row < 5; row++)
        {
            for (int col = 0; col < 4; col++)
            {
                boxCells[n] = InventorySlot.Create(box, new Vector2(1170f + col * 100f, -126f - row * 100f), this, null, true);
                n++;
            }
        }
        boxHint = UIFactory.Text("Подсказка контейнера", box, "", 17, TextAnchor.UpperLeft);
        boxHint.color = new Color(1f, 1f, 1f, 0.55f);
        UIFactory.Place(boxHint.rectTransform, new Vector2(0f, 1f), new Vector2(1170f, -630f), new Vector2(400f, 60f));
        takeAllButton = UIFactory.SmallButton(box, "Взять всё", TakeAll, 390f);
        UIFactory.Place((RectTransform)takeAllButton.transform, new Vector2(0f, 1f), new Vector2(1170f, -690f), new Vector2(390f, 44f));

        // вес
        weightText = UIFactory.Text("Вес, кг", box, "", 22, TextAnchor.LowerLeft);
        weightText.supportRichText = true;
        UIFactory.Place(weightText.rectTransform, new Vector2(0f, 0f), new Vector2(30f, 50f), new Vector2(790f, 30f));

        Text hint = UIFactory.Text("Подсказка", box, "ЛКМ - выбрать   ПКМ - использовать   Клик по надетому - снять   Клик по вещи справа - забрать", 18, TextAnchor.LowerLeft);
        hint.color = new Color(1f, 1f, 1f, 0.5f);
        UIFactory.Place(hint.rectTransform, new Vector2(0f, 0f), new Vector2(30f, 12f), new Vector2(1300f, 26f));

        // описание выбранной вещи
        infoIcon = UIFactory.Image("Иконка", box, Color.white);
        infoIcon.preserveAspect = true;
        UIFactory.Place(infoIcon.rectTransform, new Vector2(1f, 1f), new Vector2(-30f, -86f), new Vector2(110f, 110f));
        infoTitle = UIFactory.Text("Название", box, "", 24, TextAnchor.UpperLeft);
        infoTitle.color = UIFactory.AccentColor;
        UIFactory.Place(infoTitle.rectTransform, new Vector2(1f, 1f), new Vector2(-30f, -200f), new Vector2(250f, 64f));
        infoText = UIFactory.Text("Описание", box, "", 18, TextAnchor.UpperLeft);
        UIFactory.Place(infoText.rectTransform, new Vector2(1f, 1f), new Vector2(-30f, -268f), new Vector2(250f, 330f));
        infoButtons = UIFactory.Column("Кнопки", box, 8f);
        UIFactory.Place(infoButtons, new Vector2(1f, 0f), new Vector2(-30f, 100f), Vector2.zero);
    }

    public override void OnClosed()
    {
        if (openBox != null)
            openBox.Closed();
        openBox = null;
    }

    public override void Refresh()
    {
        // рюкзак
        List<ItemStack> items = GameSession.Data.items;
        for (int i = 0; i < cells.Length; i++)
        {
            if (i < items.Count)
                cells[i].Show(items[i]);
            else
                cells[i].Show(null);
        }

        // надетое
        for (int i = 0; i < slotCells.Length; i++)
            slotCells[i].Show(GameSession.Equipped(slotNames[i]));

        // ящик или земля
        List<ItemStack> boxItems = GetBoxItems();
        for (int i = 0; i < boxCells.Length; i++)
        {
            if (i < boxItems.Count)
                boxCells[i].Show(boxItems[i]);
            else
                boxCells[i].Show(null);
        }

        if (openBox != null)
        {
            string title = openBox.Title;
            if (title.Length > 0)
                title = title.Substring(0, 1).ToUpper() + title.Substring(1);
            boxTitle.text = title;
            if (boxItems.Count == 0)
                boxHint.text = "Пусто. Сюда можно положить свои вещи: выбери вещь и нажми «Положить».";
            else
                boxHint.text = "Клик - забрать.";
        }
        else
        {
            boxTitle.text = "На земле рядом";
            if (boxItems.Count == 0)
                boxHint.text = "Рядом ничего не лежит.";
            else
                boxHint.text = "Клик - подобрать.";
        }
        takeAllButton.gameObject.SetActive(boxItems.Count > 0);

        // вес
        float weight = GameSession.Weight();
        float limit = GameSession.CarryLimit();
        weightText.text = "Вес: " + weight.ToString("0.0") + " / " + limit.ToString("0.0") + " кг";
        if (weight > limit)
            weightText.text = weightText.text + "  <color=#e07050>перегруз - идёшь медленнее</color>";

        // если выбранной вещи больше нет, снимаем выбор
        if (selected != null)
        {
            bool stillHere = false;
            if (items.Contains(selected)) stillHere = true;
            if (ItemActions.IsEquipped(selected)) stillHere = true;
            if (boxItems.Contains(selected)) stillHere = true;
            if (stillHere == false)
                selected = null;
        }
        ShowInfo(selected);
    }

    // вещи в открытом ящике, а если ящика нет - вещи на земле в 2.5 метрах от героя
    List<ItemStack> GetBoxItems()
    {
        if (openBox != null)
            return openBox.Stored;

        groundObjects.Clear();
        List<ItemStack> list = new List<ItemStack>();
        GameObject player = GameObject.FindWithTag("Player");
        if (player == null)
            return list;
        Collectible[] all = Object.FindObjectsByType<Collectible>();
        for (int i = 0; i < all.Length; i++)
        {
            if (all[i] == null)
                continue;
            float dist = Vector3.Distance(all[i].transform.position, player.transform.position);
            if (dist < 2.5f)
            {
                groundObjects.Add(all[i]);
                list.Add(all[i].AsStack());
            }
        }
        return list;
    }

    // ---------------------------------------------------------------- клики

    public void CellLeftClick(InventorySlot cell)
    {
        if (cell.isContainer)
        {
            Take(cell.stack);
            return;
        }
        if (cell.slotName != null)
        {
            // клик по надетому - снимаем
            GameSession.Unequip(cell.slotName);
            return;
        }
        selected = cell.stack;
        ShowInfo(selected);
    }

    public void CellRightClick(InventorySlot cell)
    {
        if (cell.isContainer)
        {
            Take(cell.stack);
            return;
        }
        PlayerNeeds needs = Object.FindAnyObjectByType<PlayerNeeds>();
        ItemActions.Use(cell.stack, needs);
    }

    void Take(ItemStack stack)
    {
        if (openBox != null)
        {
            openBox.Stored.Remove(stack);
            GameSession.AddStack(stack);
            string name = stack.id;
            if (stack.Def != null)
                name = stack.Def.name;
            if (stack.count > 1)
                GameMessages.Show("Взял: " + name + " x" + stack.count);
            else
                GameMessages.Show("Взял: " + name);
            return;
        }

        // с земли: ищем объект этой вещи и подбираем
        List<ItemStack> list = GetBoxItems();
        for (int i = 0; i < list.Count; i++)
        {
            if (list[i].id == stack.id && list[i].count == stack.count && i < groundObjects.Count)
            {
                groundObjects[i].PickUpNow();
                return;
            }
        }
    }

    void TakeAll()
    {
        List<ItemStack> list = new List<ItemStack>(GetBoxItems());
        for (int i = 0; i < list.Count; i++)
            Take(list[i]);
        GameSession.NotifyChanged();
    }

    void Put(ItemStack stack)
    {
        if (openBox == null)
            return;
        if (stack.Def != null && stack.Def.B("quest"))
        {
            GameMessages.Show("Это нужно для дела, лучше оставить при себе");
            return;
        }
        for (int i = 0; i < slotNames.Length; i++)
        {
            if (GameSession.Equipped(slotNames[i]) == stack)
                GameSession.Unequip(slotNames[i]);
        }
        GameSession.Data.items.Remove(stack);
        openBox.Put(stack);
        GameSession.NotifyChanged();
    }

    void Drop(ItemStack stack)
    {
        GameObject player = GameObject.FindWithTag("Player");
        if (player == null)
            return;
        ItemActions.Drop(stack, player.transform.position + player.transform.forward * 0.8f);
        selected = null;
    }

    // ---------------------------------------------------------------- описание

    void ShowInfo(ItemStack stack)
    {
        UIFactory.Clear(infoButtons);
        if (stack == null || stack.Def == null)
        {
            infoIcon.enabled = false;
            infoTitle.text = "";
            infoText.text = "Выбери предмет, чтобы посмотреть, что это.";
            return;
        }

        Sprite picture = ItemIcons.Get(stack.id);
        infoIcon.sprite = picture;
        infoIcon.enabled = picture != null;
        if (stack.count > 1)
            infoTitle.text = stack.Def.name + " x" + stack.count;
        else
            infoTitle.text = stack.Def.name;
        infoText.text = Describe(stack);

        bool mine = false;
        if (GameSession.Data.items.Contains(stack)) mine = true;
        if (ItemActions.IsEquipped(stack)) mine = true;

        if (mine == false)
        {
            string takeText = "Подобрать";
            if (openBox != null)
                takeText = "Забрать";
            UIFactory.SmallButton(infoButtons, takeText, () => Take(stack), 250f);
            return;
        }

        string useText = ItemActions.UseLabel(stack);
        if (useText != null)
            UIFactory.SmallButton(infoButtons, useText, () => ItemActions.Use(stack, Object.FindAnyObjectByType<PlayerNeeds>()), 250f);
        if (openBox != null)
            UIFactory.SmallButton(infoButtons, "Положить", () => Put(stack), 250f);
        UIFactory.SmallButton(infoButtons, "Выбросить", () => Drop(stack), 250f);
    }

    public static string Describe(ItemStack stack)
    {
        GameData.ItemDef def = stack.Def;
        string text = def.desc + "\n\n";
        text = text + "Вес: " + def.weight.ToString("0.##") + " кг\n";
        if (def.Has("hunger"))
            text = text + "Голод " + (-def.F("hunger")).ToString("+0;-0") + "\n";
        if (def.Has("thirst"))
            text = text + "Жажда " + (-def.F("thirst")).ToString("+0;-0") + "\n";
        if (def.Has("heal"))
            text = text + "Здоровье +" + def.F("heal").ToString("0") + "\n";
        if (def.Has("poison"))
            text = text + "Можно заболеть\n";
        if (def.Has("dmg"))
            text = text + "Урон " + (def.F("dmg") * 2.2f).ToString("0") + ", дальность " + def.F("range").ToString("0.#") + " м\n";
        if (stack.dur >= 0f)
            text = text + "Прочность " + stack.dur.ToString("0") + " / " + def.F("dur").ToString("0") + "\n";
        if (def.type == "gun")
        {
            float bullets = stack.charge;
            if (bullets < 0f)
                bullets = 0f;
            text = text + "Заряжено " + bullets.ToString("0") + " / " + def.F("mag").ToString("0") + ", патроны: " + Items.Name(def.S("ammo")) + "\n";
        }
        if (def.Has("protect"))
            text = text + "Защита " + (def.F("protect") * 100f).ToString("0") + "%\n";
        if (def.Has("capacity"))
            text = text + "Вместимость +" + def.F("capacity").ToString("0") + " кг\n";
        if (def.Has("filter"))
        {
            float filter = stack.charge;
            if (filter < 0f)
                filter = 0f;
            text = text + "Фильтр: " + (filter / 60f).ToString("0.#") + " ч\n";
        }
        return text;
    }

    // короткое имя для клетки без картинки
    public static string ShortName(ItemStack stack)
    {
        string name = stack.id;
        if (stack.Def != null)
            name = stack.Def.name;
        int cut = name.IndexOf('(');
        if (cut < 0)
            cut = name.IndexOf('«');
        if (cut > 3)
            name = name.Substring(0, cut).Trim();
        if (name.Length > 22)
            name = name.Substring(0, 21) + "...";
        return name;
    }
}
