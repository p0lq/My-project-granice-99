using System.Collections.Generic;
using UnityEngine;

// Подпись на карте [M]: посёлок, колхоз, станция, колодец, лагерь бандитов.
// Видна, когда это место открыто (MapInfo), или сразу, если known (о нём рассказали).
public class MapMarker : MonoBehaviour
{
    public enum Kind { Place, Water, Danger, Bandits, People, Exit }

    static readonly List<MapMarker> all = new();
    public static IReadOnlyList<MapMarker> All => all;

    [SerializeField] string label = "Место";
    [SerializeField] Kind kind = Kind.Place;
    [SerializeField] bool known;

    public string Label => label;
    public Kind Type => kind;
    public bool Known => known;

    void OnEnable() => all.Add(this);
    void OnDisable() => all.Remove(this);
}
