using System.Collections.Generic;
using UnityEngine;

// Иконки предметов: Resources/Icons/<id>.png. Их рисует меню редактора
// «Граница-99 → Нарисовать иконки предметов» снимком модели предмета на прозрачном фоне.
public static class ItemIcons
{
    static readonly Dictionary<string, Sprite> cache = new();

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetOnPlay() => cache.Clear();

    public static Sprite Get(string id)
    {
        if (string.IsNullOrEmpty(id))
            return null;
        if (cache.TryGetValue(id, out var sprite))
            return sprite;
        var tex = Resources.Load<Texture2D>("Icons/" + id);
        sprite = tex != null ? Sprite.Create(tex, new Rect(0, 0, tex.width, tex.height), new Vector2(0.5f, 0.5f)) : null;
        cache[id] = sprite;
        return sprite;
    }
}
