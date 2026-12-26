using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit.Interactables;

[RequireComponent(typeof(Rigidbody))]
public class SnowballCollision : MonoBehaviour
{
    public GameObject hitEffect;
    public AudioClip impactSound;
    [Range(0f, 1f)] public float soundVolume = 1f;
    [SerializeField] private float baseDamage = 20f;

    private enum Owner { Unassigned, Hand, Player, Enemy }
    private Owner owner;
    private bool spent;
    private float damage = 12f, gravityScale;
    private Rigidbody body;
    private XRGrabInteractable grab;
    private SnowballVisualEnhancer trail;
    private static readonly Collider[] SplashTargets = new Collider[24];
    private static readonly SnowmanHealth[] Damaged = new SnowmanHealth[24];

    private void Awake()
    {
        Snowscape.Models.SnowmanRig.ApplySnowball(gameObject);
        body = GetComponent<Rigidbody>();
        grab = GetComponent<XRGrabInteractable>();
        trail = GetComponent<SnowballVisualEnhancer>();
    }

    public void Hold() => owner = Owner.Hand;

    public void LaunchEnemy(float amount)
    {
        owner = Owner.Enemy;
        damage = amount;
        if (grab) grab.enabled = false;
        if (trail) trail.enabled = false;
        body.collisionDetectionMode = CollisionDetectionMode.ContinuousDynamic;
        Destroy(gameObject, 6f);
    }

    public void LaunchPlayer(float gravity)
    {
        owner = Owner.Player;
        gravityScale = Mathf.Clamp(gravity, 0f, 2f);
        if (grab) grab.enabled = false;
        if (trail) trail.BeginFlight();
        Destroy(gameObject, 8f);
    }

    private void FixedUpdate()
    {
        if (owner == Owner.Player && !spent) body.AddForce(Physics.gravity * gravityScale, ForceMode.Acceleration);
    }

    public bool Parry()
    {
        if (spent || owner != Owner.Enemy) return false;
        spent = true;
        Impact(transform.position, Vector3.up, true);
        return true;
    }

    private void OnCollisionEnter(Collision collision)
    {
        if (spent || owner == Owner.Hand || collision == null) return;
        spent = true;
        var target = collision.collider.GetComponentInParent<SnowmanHealth>();
        var player = collision.collider.GetComponentInParent<PlayerHealth>();
        var contact = collision.contactCount > 0 ? collision.GetContact(0) : default;
        Vector3 point = collision.contactCount > 0 ? contact.point : transform.position;
        Vector3 normal = collision.contactCount > 0 ? contact.normal : Vector3.up;
        bool friendlyHit = target && owner == Owner.Player;
        Impact(point, normal, friendlyHit);

        if (friendlyHit)
        {
            var stats = PlayerUpgradeHandler.Instance;
            float direct = baseDamage * (stats ? stats.WeaponDamage * stats.OnSnowballHit() : 1f);
            target.TakeDamage(direct);
            if (stats && stats.BurstLevel > 0) Splash(target, point, direct, stats.BurstLevel);
            if (!ExperimentVisualControl.Instance || ExperimentVisualControl.Instance.ShouldShowVisuals())
                SnowballThrower.Pulse(0.17f, 0.05f);
        }
        else if (player && (owner == Owner.Enemy || owner == Owner.Unassigned))
            player.TakeDamage(damage);
    }

    private static void Splash(SnowmanHealth target, Vector3 center, float direct, int level)
    {
        int count = Physics.OverlapSphereNonAlloc(center, 4f, SplashTargets, 1 << 11, QueryTriggerInteraction.Ignore);
        int hits = 0;
        for (int i = 0; i < count; i++)
        {
            if (GameRoundManager.Instance && !GameRoundManager.Instance.IsFighting) break;
            var col = SplashTargets[i];
            if (!col) continue;
            var other = col.GetComponentInParent<SnowmanHealth>();
            if (!other || other == target || System.Array.IndexOf(Damaged, other, 0, hits) >= 0) continue;
            if (Physics.Linecast(center, col.bounds.center, 1 << 6, QueryTriggerInteraction.Ignore)) continue;
            Damaged[hits++] = other;
            Snowfall.Impact(col.ClosestPoint(center), Vector3.up, true);
            other.TakeDamage(direct * 0.35f * level);
        }
        System.Array.Clear(SplashTargets, 0, count);
        System.Array.Clear(Damaged, 0, hits);
    }

    private void Impact(Vector3 point, Vector3 normal, bool burst)
    {
        bool show = !ExperimentVisualControl.Instance || ExperimentVisualControl.Instance.ShouldShowVisuals();
        if (show)
        {
            if (hitEffect) Destroy(Instantiate(hitEffect, point, Quaternion.FromToRotation(Vector3.up, normal)), 2f);
            else Snowfall.Impact(point, normal, burst);
        }
        if (impactSound) Snowfall.PlayImpact(impactSound, point, soundVolume);
        Destroy(gameObject);
    }

    public void Despawn()
    {
        spent = true;
        if (owner == Owner.Hand && grab && grab.firstInteractorSelecting is Component hand &&
            hand.TryGetComponent(out SnowballThrower thrower))
        {
            thrower.CancelHeld();
        }
        Destroy(gameObject);
    }
}
