using UnityEngine;

// Огонь костра: языки пламени, искры и дым частицами. Материалы мягких пятен задаёт
// сборщик сцены (TextureKit.Particle), цвет пламени меняется от жёлтого к красному.
public class CampfireFire : MonoBehaviour
{
    [SerializeField] Material flameMaterial;
    [SerializeField] Material smokeMaterial;

    void Start()
    {
        Make("Пламя", flameMaterial, 0.55f, 1.2f, 0.25f, 0.55f, 45f, new Gradient
        {
            colorKeys = new[] { new GradientColorKey(new Color(1f, 0.85f, 0.4f), 0f), new GradientColorKey(new Color(1f, 0.45f, 0.1f), 0.5f), new GradientColorKey(new Color(0.6f, 0.1f, 0.05f), 1f) },
            alphaKeys = new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(0.9f, 0.15f), new GradientAlphaKey(0f, 1f) },
        }, 0.12f, true);
        Make("Искры", flameMaterial, 1.2f, 2.5f, 0.03f, 0.06f, 6f, new Gradient
        {
            colorKeys = new[] { new GradientColorKey(new Color(1f, 0.8f, 0.3f), 0f), new GradientColorKey(new Color(1f, 0.3f, 0.05f), 1f) },
            alphaKeys = new[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(0f, 1f) },
        }, 0.15f, true);
        Make("Дым", smokeMaterial, 3f, 5f, 0.4f, 1.4f, 8f, new Gradient
        {
            colorKeys = new[] { new GradientColorKey(new Color(0.4f, 0.38f, 0.35f), 0f), new GradientColorKey(new Color(0.6f, 0.58f, 0.55f), 1f) },
            alphaKeys = new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(0.35f, 0.2f), new GradientAlphaKey(0f, 1f) },
        }, 0.2f, false);
    }

    void Make(string name, Material mat, float lifeMin, float lifeMax, float sizeMin, float sizeMax, float rate, Gradient color, float radius, bool additive)
    {
        if (mat == null)
            return;
        var go = new GameObject(name);
        go.transform.SetParent(transform, false);
        go.transform.localPosition = Vector3.up * 0.15f;
        go.transform.localRotation = Quaternion.Euler(-90f, 0f, 0f);
        var ps = go.AddComponent<ParticleSystem>();
        ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
        var main = ps.main;
        main.startLifetime = new ParticleSystem.MinMaxCurve(lifeMin * 0.6f, lifeMax * 0.6f);
        main.startSpeed = new ParticleSystem.MinMaxCurve(name == "Искры" ? 1.5f : 0.4f, name == "Искры" ? 3f : 0.9f);
        main.startSize = new ParticleSystem.MinMaxCurve(sizeMin, sizeMax);
        main.maxParticles = 200;
        main.simulationSpace = ParticleSystemSimulationSpace.World;
        main.gravityModifier = name == "Дым" ? -0.05f : name == "Искры" ? -0.1f : -0.25f;
        var emission = ps.emission;
        emission.rateOverTime = rate;
        var shape = ps.shape;
        shape.shapeType = ParticleSystemShapeType.Circle;
        shape.radius = radius;
        var col = ps.colorOverLifetime;
        col.enabled = true;
        col.color = color;
        var size = ps.sizeOverLifetime;
        size.enabled = true;
        size.size = new ParticleSystem.MinMaxCurve(1f, name == "Дым" ? AnimationCurve.Linear(0f, 0.6f, 1f, 2.2f) : AnimationCurve.Linear(0f, 1f, 1f, 0.2f));
        var noise = ps.noise;
        noise.enabled = true;
        noise.strength = name == "Дым" ? 0.4f : 0.25f;
        noise.frequency = 1.2f;
        var renderer = go.GetComponent<ParticleSystemRenderer>();
        renderer.sharedMaterial = mat;
        renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        ps.Play();
    }
}
