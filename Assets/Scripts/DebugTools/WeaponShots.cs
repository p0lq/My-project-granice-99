using System.Collections;
using System.Collections.Generic;
using System.IO;
using UnityEngine;
using UnityEngine.InputSystem;

// Проверка хвата оружия без скриншотов вручную: F8 в игре по очереди даёт герою каждое
// оружие с моделью и снимает его сбоку и спереди (у огнестрела ещё середину перезарядки),
// потом бандитов с оружием. Снимки ложатся в <проект>/Screenshots/Weapons.
public class WeaponShots : MonoBehaviour
{
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void Install()
    {
        if (FindAnyObjectByType<WeaponShots>() != null)
            return;
        var go = new GameObject("Снимки оружия") { hideFlags = HideFlags.HideInHierarchy };
        DontDestroyOnLoad(go);
        go.AddComponent<WeaponShots>();
    }

    bool busy;

    void Update()
    {
        if (!busy && Keyboard.current != null && Keyboard.current.f8Key.wasPressedThisFrame)
            StartCoroutine(Run());
    }

    IEnumerator Run()
    {
        var player = GameObject.FindWithTag("Player");
        if (player == null)
            yield break;
        busy = true;
        string dir = Path.Combine(Path.GetDirectoryName(Application.dataPath), "Screenshots", "Weapons");
        Directory.CreateDirectory(dir);
        GameMessages.Show("Снимаю оружие в руках, не трогай управление");

        var original = GameSession.Equipped("weapon");
        var made = new List<ItemStack>();
        var pose = player.GetComponent<WeaponPose>();
        foreach (var pair in GameData.Items)
        {
            if (pair.Value.type != "weapon" && pair.Value.type != "gun")
                continue;
            if (!PropModels.HasItemModel(pair.Key))
                continue;
            var stack = GameSession.MakeStack(pair.Key);
            made.Add(stack);
            GameSession.Data.items.Add(stack);
            GameSession.Equip(stack);
            yield return new WaitForSeconds(0.5f);
            Shoot(player.transform, dir, pair.Key);
            if (pair.Value.type == "gun" && pose != null)
            {
                pose.Reload(1.6f);
                yield return new WaitForSeconds(0.55f);
                Snap(player.transform, dir, pair.Key + "_reload", 1.5f, 0.4f);
                yield return new WaitForSeconds(1.2f);
            }
        }

        if (original != null)
            GameSession.Equip(original);
        else
            GameSession.Unequip("weapon");
        foreach (var s in made)
            GameSession.Data.items.Remove(s);

        int n = 0;
        foreach (var bandit in FindObjectsByType<EnemyWeapon>())
        {
            if (n++ >= 3)
                break;
            Shoot(bandit.transform, dir, "bandit_" + n);
        }
        GameMessages.Show($"Снимки оружия сохранены: {dir}");
        busy = false;
    }

    void Shoot(Transform who, string dir, string name)
    {
        Snap(who, dir, name + "_side", 1.7f, 90f);
        Snap(who, dir, name + "_front", 1.9f, 15f);
        Snap(who, dir, name + "_back", 1.9f, 160f);
    }

    // Камера на высоте груди, повёрнута вокруг персонажа на angle градусов от лица вправо.
    static void Snap(Transform who, string dir, string name, float distance, float angle)
    {
        Vector3 target = who.position + Vector3.up * 1.15f;
        Vector3 offset = Quaternion.AngleAxis(angle, Vector3.up) * who.forward * distance;
        var go = new GameObject("Камера снимка");
        var cam = go.AddComponent<Camera>();
        cam.fieldOfView = 40f;
        cam.nearClipPlane = 0.05f;
        cam.transform.position = target + offset + Vector3.up * 0.25f;
        cam.transform.LookAt(target);
        var light = go.AddComponent<Light>();
        light.type = LightType.Point;
        light.range = 6f;
        light.intensity = 2f;

        var rt = new RenderTexture(900, 900, 24);
        cam.targetTexture = rt;
        cam.Render();
        RenderTexture.active = rt;
        var image = new Texture2D(rt.width, rt.height, TextureFormat.RGB24, false);
        image.ReadPixels(new Rect(0, 0, rt.width, rt.height), 0, 0);
        image.Apply();
        RenderTexture.active = null;
        cam.targetTexture = null;
        File.WriteAllBytes(Path.Combine(dir, name + ".png"), image.EncodeToPNG());
        Destroy(image);
        Destroy(rt);
        Destroy(go);
    }
}
