using System;
using System.Collections.Generic;
using Newtonsoft.Json;
using UnityEngine;

// Ящик, шкаф, холодильник, плита, тумбочка, тело врага. Как контейнеры старой игры:
// при первом открытии содержимое бросается по таблице добычи (loot.json) и дальше хранится
// в самом контейнере. Окно инвентаря показывает его рядом с рюкзаком: вещи можно забрать
// по одной, все сразу или положить свои на хранение. Первый обыск шумный.
public class SearchContainer : Interactable, ISaveable
{
    [Serializable]
    public struct Loot
    {
        [Tooltip("id предмета из items.json")]
        public string item;
        public int amount;
    }

    [SerializeField] string containerName = "ящик";
    [SerializeField] List<Loot> contents = new();
    [Tooltip("Таблица добычи из loot.json (home, kitchen, medical, crate…). Бросается при обыске")]
    [SerializeField] string lootTable = "";
    [Tooltip("Крышка или дверца, которая открывается, пока контейнер открыт (необязательно)")]
    [SerializeField] Transform lid;
    [Tooltip("Поворот крышки или дверцы в открытом положении, градусы в её осях")]
    [SerializeField] Vector3 lidOpen = new Vector3(-110f, 0f, 0f);
    [Tooltip("Что ещё случается после первого обыска, в формате последствий Story.json")]
    [SerializeField] string[] storyEffects = new string[0];

    bool rolled;
    List<ItemStack> items = new();
    Quaternion lidClosed;
    bool lidIsOpen;
    string saveKey;

    public string Title => containerName;
    public List<ItemStack> Stored => items;

    public string SaveKey => saveKey ??= SaveKeys.Of(this, transform.position);
    public string SaveState() => (rolled ? "1;" : "0;") + JsonConvert.SerializeObject(items);
    public void LoadState(string state)
    {
        if (string.IsNullOrEmpty(state))
            return;
        // Старые сохранения хранили только «1» — обыскан.
        rolled = state[0] == '1';
        int cut = state.IndexOf(';');
        items = cut >= 0 ? JsonConvert.DeserializeObject<List<ItemStack>>(state.Substring(cut + 1)) ?? new() : new();
    }

    void Awake()
    {
        if (lid != null)
            lidClosed = lid.localRotation;
    }

    // Тело врага, которое можно обыскать: создаётся при его смерти (EnemyAI).
    public void Setup(string name, string table, string key)
    {
        containerName = name;
        lootTable = table;
        saveKey = key;
    }

    public override string Prompt => !rolled ? $"Обыскать: {containerName}"
        : items.Count > 0 ? $"Открыть: {containerName}" : $"Положить в {containerName}";

    public override void Interact(PlayerInteractor player)
    {
        if (!rolled)
        {
            rolled = true;
            Sfx.Play(SoundId.Crate, transform.position + Vector3.up * 0.5f, 0.35f);
            player.GetComponent<PlayerCombat>()?.MakeNoise(6f);
            Story.Apply(storyEffects);
            foreach (var loot in contents)
                AddRolled(loot.item, loot.amount);
            if (!string.IsNullOrEmpty(lootTable))
                foreach (var (id, count) in GameData.RollLoot(lootTable, new System.Random()))
                    AddRolled(id, count);
        }
        SetLid(true);
        InventoryWindow.OpenWith(this);
    }

    void AddRolled(string id, int count)
    {
        var def = GameData.Item(id);
        if (def == null)
            return;
        if (def.Stackable)
        {
            var same = items.Find(s => s.id == id);
            if (same != null) same.count += count;
            else items.Add(GameSession.MakeStack(id, count));
        }
        else
            for (int i = 0; i < count; i++)
                items.Add(GameSession.MakeStack(id));
    }

    // Окно закрыли: дверца закрывается обратно (крышку ящика оставляем, пока он не пуст).
    public void Closed()
    {
        SetLid(false);
    }

    public void Put(ItemStack stack)
    {
        var def = stack.Def;
        if (def != null && def.Stackable)
        {
            var same = items.Find(s => s.id == stack.id);
            if (same != null) { same.count += stack.count; return; }
        }
        items.Add(stack);
    }

    void SetLid(bool open)
    {
        if (lid == null || lidIsOpen == open)
            return;
        lidIsOpen = open;
        StopAllCoroutines();
        StartCoroutine(MoveLid(open ? lidClosed * Quaternion.Euler(lidOpen) : lidClosed));
    }

    System.Collections.IEnumerator MoveLid(Quaternion target)
    {
        // Окно инвентаря ставит игру на паузу, поэтому время берём без масштаба.
        for (float t = 0f; t < 1f; t += Time.unscaledDeltaTime * 4f)
        {
            lid.localRotation = Quaternion.Slerp(lid.localRotation, target, t);
            yield return null;
        }
        lid.localRotation = target;
    }
}
