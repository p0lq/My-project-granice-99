using UnityEngine;

// Оружие бандита в руках: модель ПМ или карабина на кисти (WeaponRig) и поза WeaponPose.
// Пока бандит бродит — ствол опущен; заметил героя — поднимает и целится ему в грудь.
[RequireComponent(typeof(EnemyAI))]
public class EnemyWeapon : MonoBehaviour
{
    [Tooltip("id оружия из items.json: pm, rifle, shotgun")]
    [SerializeField] string itemId = "pm";
    [SerializeField] Vector3 gripOffset = new Vector3(0f, 0.08f, 0.03f);
    [SerializeField] Vector3 gripRotation = new Vector3(0f, 0f, 90f);
    [SerializeField] Vector3 gunRotation = new Vector3(0f, -90f, 0f);

    EnemyAI ai;
    WeaponPose pose;
    Transform player;

    void Start()
    {
        ai = GetComponent<EnemyAI>();
        pose = GetComponent<WeaponPose>();
        var animator = GetComponentInChildren<Animator>();
        if (animator == null || !animator.isHuman)
            return;
        var hand = animator.GetBoneTransform(HumanBodyBones.RightHand);
        var rig = WeaponRig.Create(itemId, hand, gripOffset, gripRotation, 0.05f, gunRotation);
        if (pose != null)
            pose.SetWeapon(rig);
        var p = GameObject.FindWithTag("Player");
        player = p != null ? p.transform : null;
        GetComponent<Health>().Died += () =>
        {
            // Падая, бандит роняет оружие: оно лежит рядом с телом, его можно подобрать.
            if (pose != null) pose.SetWeapon(null);
            if (rig != null) Destroy(rig.gameObject);
            var stack = GameSession.MakeStack(itemId);
            if (stack != null)
            {
                stack.charge = Random.Range(0, (int)stack.Def.F("mag", 1f) + 1);
                Collectible.Spawn(stack, transform.position + transform.forward * 0.8f, 0.5f);
            }
        };
    }

    void Update()
    {
        if (pose == null || ai == null)
            return;
        bool hunting = ai.Current == EnemyAI.State.Chase || ai.Current == EnemyAI.State.Attack;
        pose.Alert = hunting;
        pose.AimPoint = hunting && player != null ? player.position + Vector3.up * 1.3f : (Vector3?)null;
    }
}
