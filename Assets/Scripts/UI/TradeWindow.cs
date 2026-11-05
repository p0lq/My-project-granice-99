using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

// Обмен с торговцем (Галя, Ким). Денег нет, меняемся вещами по цене (value в items.json).
// Слева мои вещи, посередине товар торговца, справа сделка.
// Клик по вещи кладёт одну штуку в сделку, клик по строке сделки убирает её.
// Обменяться можно, если то, что отдаю, стоит не меньше того, что беру.
public class TradeWindow : GameWindows.Window
{
    public static string Trader;

    RectTransform myList;
    RectTransform traderList;
    RectTransform dealList;
    Text balanceText;
    Button tradeButton;

    // что я отдаю и что беру: по одной записи на каждую штуку
    List<string> give = new List<string>();
    List<string> take = new List<string>();

    public override void Build(Transform canvas)
    {
        RectTransform box = UIFactory.Window(canvas, "Обмен", new Vector2(1500f, 820f), out root, GameWindows.Close);

        Text t1 = UIFactory.Text("Заголовок", box, "Твои вещи (клик - отдать)", 22, TextAnchor.UpperLeft);
        UIFactory.Place(t1.rectTransform, new Vector2(0f, 1f), new Vector2(30f, -90f), new Vector2(480f, 34f));
        Text t2 = UIFactory.Text("Заголовок", box, "Товар (клик - взять)", 22, TextAnchor.UpperLeft);
        UIFactory.Place(t2.rectTransform, new Vector2(0f, 1f), new Vector2(540f, -90f), new Vector2(480f, 34f));
        Text t3 = UIFactory.Text("Заголовок", box, "Сделка", 22, TextAnchor.UpperLeft);
        UIFactory.Place(t3.rectTransform, new Vector2(0f, 1f), new Vector2(1050f, -90f), new Vector2(480f, 34f));

        myList = UIFactory.ScrollList(box, new Vector2(0f, 1f), new Vector2(30f, -130f), new Vector2(480f, 600f), 4f);
        traderList = UIFactory.ScrollList(box, new Vector2(0f, 1f), new Vector2(540f, -130f), new Vector2(480f, 600f), 4f);
        dealList = UIFactory.ScrollList(box, new Vector2(0f, 1f), new Vector2(1050f, -130f), new Vector2(420f, 470f), 4f);

        balanceText = UIFactory.Text("Баланс", box, "", 22, TextAnchor.UpperLeft);
        balanceText.supportRichText = true;
        UIFactory.Place(balanceText.rectTransform, new Vector2(0f, 1f), new Vector2(1050f, -610f), new Vector2(420f, 60f));

        tradeButton = UIFactory.Button(box, "Обменять", DoTrade);
        UIFactory.Place((RectTransform)tradeButton.transform, new Vector2(0f, 1f), new Vector2(1050f, -680f), new Vector2(420f, 60f));
    }

    // товар торговца. Первый раз берём из npcs.json, потом он хранится в сохранении
    Dictionary<string, int> GetStock()
    {
        string key = Trader;
        if (key == null)
            key = "";
        if (GameSession.Data.traderStock.ContainsKey(key) == false)
            GameSession.Data.traderStock[key] = GameData.NpcStock(Trader);
        return GameSession.Data.traderStock[key];
    }

    // моя вещь стоит у торговца дешевле. Навык торговли помогает
    float MyPrice(string id)
    {
        GameData.ItemDef def = GameData.Item(id);
        if (def == null)
            return 0f;
        float k = 0.6f + 0.05f * GameSession.Skill("trade");
        if (k > 1f)
            k = 1f;
        return def.value * k;
    }

    float TraderPrice(string id)
    {
        GameData.ItemDef def = GameData.Item(id);
        if (def == null)
            return 0f;
        return def.value;
    }

    // сколько раз id встречается в списке
    int HowMany(List<string> list, string id)
    {
        int n = 0;
        for (int i = 0; i < list.Count; i++)
        {
            if (list[i] == id)
                n++;
        }
        return n;
    }

    public override void Refresh()
    {
        Text header = root.GetComponentInChildren<Text>();
        if (header != null)
        {
            if (Trader == "galya")
                header.text = "Обмен: Тётя Галя";
            else if (Trader == "kim")
                header.text = "Обмен: Виктор Ким";
            else
                header.text = "Обмен: торговец";
        }

        // мои вещи (одинаковые складываем в одну строку)
        UIFactory.Clear(myList);
        List<string> myIds = new List<string>();
        List<int> myCounts = new List<int>();
        List<ItemStack> items = GameSession.Data.items;
        for (int i = 0; i < items.Count; i++)
        {
            int index = myIds.IndexOf(items[i].id);
            if (index == -1)
            {
                myIds.Add(items[i].id);
                myCounts.Add(items[i].count);
            }
            else
            {
                myCounts[index] = myCounts[index] + items[i].count;
            }
        }
        for (int i = 0; i < myIds.Count; i++)
        {
            string id = myIds[i];
            GameData.ItemDef def = GameData.Item(id);
            if (def == null)
                continue;
            if (def.B("quest"))
                continue;
            if (def.value <= 0)
                continue;
            int left = myCounts[i] - HowMany(give, id);
            if (left <= 0)
                continue;
            AddRow(myList, def.name + " x" + left + "   цена " + MyPrice(id).ToString("0"), () => { give.Add(id); Refresh(); });
        }

        // товар торговца
        UIFactory.Clear(traderList);
        foreach (KeyValuePair<string, int> pair in GetStock())
        {
            string id = pair.Key;
            if (GameData.Item(id) == null)
                continue;
            int left = pair.Value - HowMany(take, id);
            if (left <= 0)
                continue;
            AddRow(traderList, Items.Name(id) + " x" + left + "   цена " + TraderPrice(id).ToString("0"), () => { take.Add(id); Refresh(); });
        }

        // сделка: каждую штуку отдельной строкой
        UIFactory.Clear(dealList);
        for (int i = 0; i < give.Count; i++)
        {
            int index = i;
            AddRow(dealList, "Отдаю: " + Items.Name(give[i]), () => { give.RemoveAt(index); Refresh(); });
        }
        for (int i = 0; i < take.Count; i++)
        {
            int index = i;
            AddRow(dealList, "Беру: " + Items.Name(take[i]), () => { take.RemoveAt(index); Refresh(); });
        }

        // считаем баланс
        float giveSum = 0f;
        for (int i = 0; i < give.Count; i++)
            giveSum = giveSum + MyPrice(give[i]);
        float takeSum = 0f;
        for (int i = 0; i < take.Count; i++)
            takeSum = takeSum + TraderPrice(take[i]);
        float balance = giveSum - takeSum;

        if (balance >= 0f)
            balanceText.text = "Баланс: <color=#a0d080>+" + balance.ToString("0") + "</color>";
        else
            balanceText.text = "Баланс: <color=#e06050>" + balance.ToString("0") + "</color> - добавь своих вещей";

        if (balance >= 0f && (give.Count > 0 || take.Count > 0))
            tradeButton.interactable = true;
        else
            tradeButton.interactable = false;
    }

    void AddRow(Transform list, string text, UnityEngine.Events.UnityAction onClick)
    {
        Button b = UIFactory.SmallButton(list, text, onClick, 440f);
        Text label = b.GetComponentInChildren<Text>();
        label.alignment = TextAnchor.MiddleLeft;
        label.fontSize = 19;
        label.rectTransform.offsetMin = new Vector2(10f, 0f);
    }

    void DoTrade()
    {
        Dictionary<string, int> stock = GetStock();

        // отдаём свои вещи торговцу
        for (int i = 0; i < give.Count; i++)
        {
            string id = give[i];
            GameSession.Remove(id, 1);
            if (stock.ContainsKey(id))
                stock[id] = stock[id] + 1;
            else
                stock[id] = 1;
        }

        // забираем его вещи
        for (int i = 0; i < take.Count; i++)
        {
            string id = take[i];
            GameSession.Add(id, 1);
            stock[id] = stock[id] - 1;
            if (stock[id] <= 0)
                stock.Remove(id);
        }

        GameSession.AddXp("trade", 15f);
        give.Clear();
        take.Clear();
        GameMessages.Show("Честный обмен");
        Sfx.PlayUI(SoundId.Pickup, 0.3f);
        Refresh();
    }
}
