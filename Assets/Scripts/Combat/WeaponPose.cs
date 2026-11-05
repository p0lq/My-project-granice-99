using UnityEngine;

// Как персонаж держит оружие (герой и бандиты). Работает поверх анимаций, в LateUpdate,
// своим решателем IK на две кости руки (плечо — локоть — кисть):
//   огнестрел — правая рука на рукояти, левая на цевье карабина или под рукоятью пистолета,
//     карабин упирается прикладом в плечо, пистолет вытянут на уровне глаз; ствол смотрит
//     в цель, голова поворачивается за ним. В покое (давно не стрелял, бежит) оружие
//     опущено стволом вниз, «на изготовку». Выстрел — отдача, вспышка, гильза.
//     Перезарядка — оружие наклоняется, левая рука уходит к магазину, у карабина ещё к затвору;
//   тяжёлое холодное (кувалда, топор, лопата) — вторая рука на черенке, пока нет удара;
//   нож, монтировка — одной рукой, поза из анимации как есть.
public class WeaponPose : MonoBehaviour
{
    [SerializeField] Material flashMaterial;

    Animator animator;
    Transform rUpper, rLower, rHand, lUpper, lLower, lHand, chest, head;
    WeaponRig rig;
    float gunWeight, supportWeight, raise;
    float recoil;
    float reloadStart, reloadTime = -1f;
    float strikeUntil, lastShot = -10f;
    ParticleSystem flash;
    Light flashLight;
    float flashUntil;
    Material shellMaterial;

    // Куда целиться (мир). Пусто — прямо перед собой.
    public Vector3? AimPoint { get; set; }
    // Готов стрелять: оружие поднято. Иначе опущено.
    public bool Alert { get; set; }

    void Awake()
    {
        animator = GetComponentInChildren<Animator>();
        if (animator == null || !animator.isHuman)
        {
            enabled = false;
            return;
        }
        rUpper = animator.GetBoneTransform(HumanBodyBones.RightUpperArm);
        rLower = animator.GetBoneTransform(HumanBodyBones.RightLowerArm);
        rHand = animator.GetBoneTransform(HumanBodyBones.RightHand);
        lUpper = animator.GetBoneTransform(HumanBodyBones.LeftUpperArm);
        lLower = animator.GetBoneTransform(HumanBodyBones.LeftLowerArm);
        lHand = animator.GetBoneTransform(HumanBodyBones.LeftHand);
        chest = animator.GetBoneTransform(HumanBodyBones.UpperChest) ?? animator.GetBoneTransform(HumanBodyBones.Chest);
        head = animator.GetBoneTransform(HumanBodyBones.Head);

        var combat = GetComponent<PlayerCombat>();
        if (combat != null)
        {
            combat.Attacked += () => { if (rig == null || !rig.IsGun) strikeUntil = Time.time + PlayerCombat.AttackDuration * 1.3f; };
            combat.Shot += (_, _) => Fire();
            combat.Reloading += Reload;
        }
        var enemy = GetComponent<EnemyAI>();
        if (enemy != null)
        {
            enemy.Fired += (_, _) => Fire();
            enemy.Attacked += () => { if (rig == null || !rig.IsGun) strikeUntil = Time.time + 0.9f; };
        }
    }

    public Transform Hand => rHand;

    public void SetWeapon(WeaponRig weapon) => rig = weapon;

    public void Reload(float seconds)
    {
        reloadStart = Time.time;
        reloadTime = seconds;
    }

    // ---------------------------------------------------------------- выстрел

    public void Fire()
    {
        lastShot = Time.time;
        recoil = 1f;
        if (rig == null || rig.Muzzle == null)
            return;
        EnsureFlash();
        flash.transform.SetPositionAndRotation(rig.Muzzle.position, Quaternion.LookRotation(rig.Muzzle.forward == Vector3.zero ? transform.forward : rig.transform.forward));
        flash.Emit(rig.LongGun ? 12 : 7);
        flashLight.transform.position = rig.Muzzle.position;
        flashLight.enabled = true;
        flashUntil = Time.time + 0.05f;
        EjectShell();
    }

    void EnsureFlash()
    {
        if (flash != null)
            return;
        var go = new GameObject("Вспышка выстрела");
        flash = go.AddComponent<ParticleSystem>();
        flash.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
        var main = flash.main;
        main.loop = false;
        main.playOnAwake = false;
        main.startLifetime = new ParticleSystem.MinMaxCurve(0.03f, 0.07f);
        main.startSpeed = new ParticleSystem.MinMaxCurve(2f, 6f);
        main.startSize = new ParticleSystem.MinMaxCurve(0.08f, 0.22f);
        main.startColor = new Color(1f, 0.75f, 0.35f, 1f);
        main.simulationSpace = ParticleSystemSimulationSpace.World;
        var emission = flash.emission;
        emission.rateOverTime = 0f;
        var shape = flash.shape;
        shape.shapeType = ParticleSystemShapeType.Cone;
        shape.angle = 12f;
        shape.radius = 0.01f;
        var r = go.GetComponent<ParticleSystemRenderer>();
        if (flashMaterial != null) r.sharedMaterial = flashMaterial;
        r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        flashLight = new GameObject("Свет выстрела").AddComponent<Light>();
        flashLight.type = LightType.Point;
        flashLight.color = new Color(1f, 0.75f, 0.4f);
        flashLight.range = 6f;
        flashLight.intensity = 6f;
        flashLight.enabled = false;
    }

    // Гильза вылетает вправо-вверх и падает (у пистолета и карабина; дробовик переламывается).
    void EjectShell()
    {
        if (rig == null || !rig.IsGun)
            return;
        var shell = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
        shell.name = "Гильза";
        Destroy(shell.GetComponent<Collider>());
        shell.AddComponent<CapsuleCollider>().radius = 0.5f;
        shell.transform.position = rig.transform.position + rig.transform.up * 0.06f + rig.transform.forward * 0.05f;
        shell.transform.localScale = rig.LongGun ? new Vector3(0.012f, 0.028f, 0.012f) : new Vector3(0.01f, 0.01f, 0.01f);
        shellMaterial ??= new Material(Shader.Find("Universal Render Pipeline/Lit")) { color = new Color(0.8f, 0.6f, 0.25f) };
        shellMaterial.SetFloat("_Metallic", 0.8f);
        shell.GetComponent<Renderer>().sharedMaterial = shellMaterial;
        var body = shell.AddComponent<Rigidbody>();
        body.mass = 0.01f;
        body.linearVelocity = rig.transform.right * Random.Range(1.5f, 2.5f) + Vector3.up * Random.Range(1.5f, 2.5f);
        body.angularVelocity = Random.insideUnitSphere * 20f;
        Destroy(shell, 4f);
    }

    // ---------------------------------------------------------------- поза

    void LateUpdate()
    {
        if (flashLight != null && flashLight.enabled && Time.time > flashUntil)
            flashLight.enabled = false;
        recoil = Mathf.MoveTowards(recoil, 0f, Time.deltaTime * 7f);
        float dt = Time.deltaTime;
        bool gun = rig != null && rig.IsGun && rig.gameObject.activeInHierarchy;
        bool heavy = rig != null && rig.TwoHandMelee && rig.gameObject.activeInHierarchy;
        gunWeight = Mathf.MoveTowards(gunWeight, gun ? 1f : 0f, dt * 5f);
        bool supportOn = gun || (heavy && Time.time > strikeUntil);
        supportWeight = Mathf.MoveTowards(supportWeight, supportOn ? 1f : 0f, dt * (supportOn ? 4f : 12f));
        // Поднято, если недавно стрелял или по команде (бандит видит героя, герой целится).
        bool up = Alert || Time.time - lastShot < 2.5f;
        raise = Mathf.MoveTowards(raise, up ? 1f : 0f, dt * 4f);

        if (gunWeight > 0.001f && rig != null)
            PoseGun();
        else if (supportWeight > 0.001f && rig != null)
            SolveArm(lUpper, lLower, lHand, rig.Support.position, SideHint(-1f), supportWeight);
    }

    Vector3 SideHint(float side)
    {
        // Локоть вниз и в сторону от тела.
        return chest.position + transform.right * side * 0.45f - Vector3.up * 0.45f - transform.forward * 0.1f;
    }

    void PoseGun()
    {
        Vector3 shoulder = rUpper.position;
        Vector3 aim = transform.forward;
        if (AimPoint.HasValue)
        {
            Vector3 d = AimPoint.Value - shoulder;
            if (d.sqrMagnitude > 0.5f)
            {
                d.Normalize();
                // Не задираем и не опускаем ствол больше чем на 25°.
                float pitch = Mathf.Clamp(Mathf.Asin(Mathf.Clamp(d.y, -1f, 1f)) * Mathf.Rad2Deg, -25f, 25f);
                Vector3 flat = new Vector3(d.x, 0f, d.z).normalized;
                if (flat.sqrMagnitude > 0.01f)
                    aim = Quaternion.AngleAxis(-pitch, Vector3.Cross(Vector3.up, flat)) * flat;
            }
        }
        Vector3 up = Vector3.up;
        Vector3 right = Vector3.Cross(up, aim).normalized;

        Vector3 grip;
        if (rig.LongGun)
            grip = shoulder + aim * (rig.Length * 0.28f + 0.02f) - up * 0.06f - right * 0.04f;
        else
            grip = chest.position + aim * 0.45f + up * 0.16f + right * 0.03f;
        Quaternion rot = Quaternion.LookRotation(aim, up);

        // «На изготовку»: ствол вниз, оружие ближе к телу.
        float low = 1f - raise;
        grip += -up * 0.22f * low - aim * 0.12f * low + right * 0.05f * low;
        rot = rot * Quaternion.Euler(38f * low, 0f, 0f);

        // Отдача: назад и стволом вверх.
        grip -= aim * 0.07f * recoil;
        rot = rot * Quaternion.Euler(-9f * recoil, 0f, 0f);

        // Перезарядка: оружие наклоняется к себе, левая рука — к магазину, у карабина к затвору.
        float t = reloadTime > 0f ? (Time.time - reloadStart) / reloadTime : 2f;
        Vector3 support = rig.Support.position;
        if (t >= 0f && t <= 1f)
        {
            float lower = Mathf.Sin(t * Mathf.PI);
            grip += -up * 0.12f * lower - aim * 0.08f * lower;
            rot = rot * Quaternion.Euler(30f * lower, 0f, -20f * lower);
        }

        Quaternion handRot = rot * Quaternion.Inverse(rig.transform.localRotation);
        Vector3 handPos = grip - handRot * Vector3.Scale(rig.transform.localPosition, rHand.lossyScale);
        SolveArm(rUpper, rLower, rHand, handPos, SideHint(1f), gunWeight);
        rHand.rotation = Quaternion.Slerp(rHand.rotation, handRot, gunWeight);

        // Левая рука после правой: точки на оружии уже на новом месте.
        support = rig.Support.position;
        if (t >= 0f && t <= 1f)
        {
            Vector3 mag = rig.Magazine.position;
            Vector3 pouch = chest.position - up * 0.35f - right * 0.15f + aim * 0.1f;
            Vector3 bolt = rig.transform.position + up * 0.08f + rig.transform.forward * 0.08f + right * 0.06f;
            if (t < 0.25f) support = Vector3.Lerp(support, mag, t / 0.25f);
            else if (t < 0.45f) support = Vector3.Lerp(mag, pouch, (t - 0.25f) / 0.2f);
            else if (t < 0.62f) support = Vector3.Lerp(pouch, mag, (t - 0.45f) / 0.17f);
            else if (rig.LongGun && t < 0.85f) support = Vector3.Lerp(mag, bolt, Mathf.Sin((t - 0.62f) / 0.23f * Mathf.PI));
            else support = Vector3.Lerp(mag, rig.Support.position, Mathf.Clamp01((t - 0.62f) / 0.38f));
        }
        SolveArm(lUpper, lLower, lHand, support, SideHint(-1f), gunWeight * supportWeight);

        // Голова за стволом.
        if (head != null && raise > 0.1f)
        {
            Vector3 face = transform.forward;
            var turn = Quaternion.FromToRotation(face, Vector3.Slerp(face, aim, 0.7f));
            head.rotation = Quaternion.Slerp(head.rotation, turn * head.rotation, raise * gunWeight);
        }
    }

    // Аналитический IK для двух костей: плечо a, локоть b, кисть c тянутся к target,
    // локоть сгибается в сторону hint.
    static void SolveArm(Transform a, Transform b, Transform c, Vector3 target, Vector3 hint, float weight)
    {
        if (a == null || b == null || c == null || weight <= 0f)
            return;
        Vector3 pa = a.position, pb = b.position, pc = c.position;
        float la = Vector3.Distance(pa, pb), lb = Vector3.Distance(pb, pc);
        Vector3 toTarget = target - pa;
        float dist = Mathf.Clamp(toTarget.magnitude, 0.01f, la + lb - 0.001f);
        Vector3 dir = toTarget.normalized;
        float cosA = Mathf.Clamp((la * la + dist * dist - lb * lb) / (2f * la * dist), -1f, 1f);
        float sinA = Mathf.Sqrt(1f - cosA * cosA);
        Vector3 bend = hint - pa;
        bend = (bend - dir * Vector3.Dot(bend, dir));
        if (bend.sqrMagnitude < 1e-6f) bend = Vector3.down;
        bend.Normalize();
        Vector3 elbow = pa + dir * cosA * la + bend * sinA * la;

        var aRot = Quaternion.FromToRotation(pb - pa, elbow - pa) * a.rotation;
        a.rotation = Quaternion.Slerp(a.rotation, aRot, weight);
        pb = b.position;
        pc = c.position;
        var bRot = Quaternion.FromToRotation(pc - pb, (pa + dir * dist) - pb) * b.rotation;
        b.rotation = Quaternion.Slerp(b.rotation, bRot, weight);
    }
}
