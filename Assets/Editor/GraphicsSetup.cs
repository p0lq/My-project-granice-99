using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

// Постобработка и общие настройки картинки. Профиль под каждую сцену:
//   степь — выгоревшие тёплые цвета, мягкое свечение огня и ламп, лёгкая виньетка;
//   бункер — холодный зеленоватый свет, сильнее виньетка и зерно, яркие лампы светятся;
//   меню — тёплый закат.
// Дымку (туман) над степью днём и ночью перекрашивает WorldClock.
public static class GraphicsSetup
{
    public enum Look { Steppe, Bunker, Menu }

    const string Folder = "Assets/Settings/Looks";

    public static void Apply(Look look)
    {
        ConfigurePipeline();
        var volume = new GameObject("Постобработка").AddComponent<Volume>();
        volume.isGlobal = true;
        volume.sharedProfile = Profile(look);

        RenderSettings.fog = true;
        RenderSettings.fogMode = FogMode.Exponential;
        RenderSettings.fogColor = look == Look.Bunker ? new Color(0.02f, 0.025f, 0.03f) : new Color(0.78f, 0.7f, 0.56f);
        RenderSettings.fogDensity = look == Look.Bunker ? 0.035f : 0.008f;
    }

    // Камера: включить постобработку и сглаживание (иначе профиль не виден).
    public static void SetupCamera(Camera camera)
    {
        var data = camera.GetUniversalAdditionalCameraData();
        data.renderPostProcessing = true;
        data.antialiasing = AntialiasingMode.SubpixelMorphologicalAntiAliasing;
        data.antialiasingQuality = AntialiasingQuality.High;
        data.renderShadows = true;
    }

    // Сглаживание краёв и дальность теней в ассете URP для ПК.
    static void ConfigurePipeline()
    {
        var asset = AssetDatabase.LoadAssetAtPath<UniversalRenderPipelineAsset>("Assets/Settings/PC_RPAsset.asset");
        if (asset == null)
            return;
        asset.msaaSampleCount = 4;
        // Камера висит в 14 м над игроком: 60 м хватает на весь экран, дальше тени не видны.
        asset.shadowDistance = 60f;
        asset.supportsHDR = true;
        EditorUtility.SetDirty(asset);
    }

    static VolumeProfile Profile(Look look)
    {
        if (!AssetDatabase.IsValidFolder(Folder))
            AssetDatabase.CreateFolder("Assets/Settings", "Looks");
        string path = $"{Folder}/{look}.asset";
        // Профиль очищаем, а не удаляем: на него ссылаются уже собранные сцены.
        var profile = AssetDatabase.LoadAssetAtPath<VolumeProfile>(path);
        if (profile == null)
        {
            profile = ScriptableObject.CreateInstance<VolumeProfile>();
            AssetDatabase.CreateAsset(profile, path);
        }
        foreach (var c in profile.components.ToArray())
        {
            profile.components.Remove(c);
            Object.DestroyImmediate(c, true);
        }

        var tone = Add<Tonemapping>(profile);
        tone.mode.Override(TonemappingMode.ACES);

        var bloom = Add<Bloom>(profile);
        bloom.threshold.Override(look == Look.Bunker ? 0.8f : 1.1f);
        bloom.intensity.Override(look == Look.Bunker ? 1.2f : 0.5f);
        bloom.scatter.Override(0.65f);

        var color = Add<ColorAdjustments>(profile);
        var white = Add<WhiteBalance>(profile);
        var vignette = Add<Vignette>(profile);
        var grain = Add<FilmGrain>(profile);
        var lgg = Add<LiftGammaGain>(profile);

        switch (look)
        {
            case Look.Steppe:
                // Выгоревшая на солнце степь: чуть меньше насыщенности, теплее, мягкий контраст.
                color.postExposure.Override(0.15f);
                color.contrast.Override(12f);
                color.saturation.Override(-12f);
                white.temperature.Override(12f);
                white.tint.Override(3f);
                vignette.intensity.Override(0.25f);
                grain.intensity.Override(0.12f);
                lgg.lift.Override(new Vector4(1f, 0.97f, 0.92f, 0.02f));
                break;
            case Look.Bunker:
                color.postExposure.Override(0.35f);
                color.contrast.Override(20f);
                color.saturation.Override(-30f);
                white.temperature.Override(-14f);
                white.tint.Override(-8f);
                vignette.intensity.Override(0.42f);
                grain.intensity.Override(0.3f);
                lgg.lift.Override(new Vector4(0.92f, 1f, 0.96f, -0.02f));
                break;
            case Look.Menu:
                color.contrast.Override(10f);
                color.saturation.Override(-5f);
                white.temperature.Override(25f);
                vignette.intensity.Override(0.35f);
                grain.intensity.Override(0.15f);
                break;
        }
        grain.type.Override(FilmGrainLookup.Thin1);
        vignette.smoothness.Override(0.5f);
        AssetDatabase.SaveAssets();
        return profile;
    }

    // Эффект профиля хранится внутри файла профиля, иначе после перезапуска Unity он пропадёт.
    static T Add<T>(VolumeProfile profile) where T : VolumeComponent
    {
        var component = profile.Add<T>(true);
        component.name = typeof(T).Name;
        AssetDatabase.AddObjectToAsset(component, profile);
        return component;
    }
}
