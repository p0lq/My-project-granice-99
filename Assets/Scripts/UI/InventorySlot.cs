using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

// Одна клетка инвентаря. Показывает картинку предмета и сколько их.
// Когда по клетке кликают, она говорит об этом окну инвентаря.
public class InventorySlot : MonoBehaviour, IPointerClickHandler
{
    public ItemStack stack;          // что лежит в клетке (null - пусто)
    public string slotName;          // если это клетка надетого: "weapon", "head"... иначе null
    public bool isContainer;         // клетка справа (ящик или земля)
    public InventoryWindow window;

    public Image back;
    public Image icon;
    public Text nameText;
    public Text countText;

    public static InventorySlot Create(Transform parent, Vector2 position, InventoryWindow window, string slotName, bool isContainer)
    {
        Image img = UIFactory.Image("Ячейка", parent, new Color(0.18f, 0.16f, 0.14f));
        UIFactory.Place(img.rectTransform, new Vector2(0f, 1f), position, new Vector2(96f, 96f));

        InventorySlot cell = img.gameObject.AddComponent<InventorySlot>();
        cell.window = window;
        cell.slotName = slotName;
        cell.isContainer = isContainer;
        cell.back = img;

        cell.icon = UIFactory.Image("Иконка", img.transform, Color.white);
        cell.icon.preserveAspect = true;
        cell.icon.raycastTarget = false;
        RectTransform r1 = UIFactory.Stretch(cell.icon.rectTransform);
        r1.offsetMin = new Vector2(6f, 8f);
        r1.offsetMax = new Vector2(-6f, -6f);

        cell.nameText = UIFactory.Text("Имя", img.transform, "", 15, TextAnchor.MiddleCenter);
        RectTransform r2 = UIFactory.Stretch(cell.nameText.rectTransform);
        r2.offsetMin = new Vector2(4f, 14f);
        r2.offsetMax = new Vector2(-4f, -4f);

        cell.countText = UIFactory.Text("Количество", img.transform, "", 17, TextAnchor.LowerRight);
        cell.countText.gameObject.AddComponent<Outline>().effectColor = Color.black;
        UIFactory.Stretch(cell.countText.rectTransform).offsetMax = new Vector2(-6f, 0f);
        return cell;
    }

    public void Show(ItemStack newStack)
    {
        stack = newStack;

        if (stack == null)
        {
            icon.enabled = false;
            nameText.text = "";
            countText.text = "";
            back.color = new Color(0.18f, 0.16f, 0.14f);
            return;
        }

        Sprite picture = ItemIcons.Get(stack.id);
        if (picture != null)
        {
            icon.sprite = picture;
            icon.enabled = true;
            nameText.text = "";
        }
        else
        {
            // картинки нет - пишем название
            icon.enabled = false;
            nameText.text = InventoryWindow.ShortName(stack);
        }

        if (stack.count > 1)
            countText.text = "x" + stack.count;
        else
            countText.text = "";

        // цвет клетки чтобы было видно где еда где лекарства
        string type = "";
        if (stack.Def != null)
            type = stack.Def.type;
        if (type == "food" || type == "drink")
            back.color = new Color(0.24f, 0.3f, 0.18f);
        else if (type == "medical")
            back.color = new Color(0.32f, 0.16f, 0.16f);
        else if (type == "weapon" || type == "gun" || type == "ammo")
            back.color = new Color(0.26f, 0.26f, 0.3f);
        else if (type == "clothing")
            back.color = new Color(0.22f, 0.24f, 0.32f);
        else if (type == "book" || type == "note")
            back.color = new Color(0.3f, 0.26f, 0.16f);
        else
            back.color = new Color(0.24f, 0.22f, 0.2f);
    }

    public void OnPointerClick(PointerEventData e)
    {
        if (stack == null)
            return;

        if (e.button == PointerEventData.InputButton.Right)
            window.CellRightClick(this);
        else
            window.CellLeftClick(this);
    }
}
