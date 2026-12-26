using UnityEngine;

public class PetCombatSystem : MonoBehaviour
{
    public float attackRange = 15f;
    public float baseDamage = 5f;
    public float baseFireRate = 2f;
    public GameObject magicProjectilePrefab;
    public Transform firePoint;
    public float spreadAngle = 30f;
    public float projectileSpeed = 12f;
    public float turnSpeed = 8f;
    public LayerMask enemyLayer;

    public Collider Target { get; private set; }
    private readonly Collider[] nearby = new Collider[24];
    private float nextScan, nextFireTime;
    private const int World = 1 | (1 << 6);

    private void Update()
    {
        if (Time.timeScale <= 0f || !firePoint || !magicProjectilePrefab ||
            (GameRoundManager.Instance && !GameRoundManager.Instance.IsFighting))
        {
            Target = null;
            return;
        }

        if (Time.time >= nextScan)
        {
            nextScan = Time.time + 0.18f;
            FindTarget();
        }
        if (!Target || !Target.enabled || Time.time < nextFireTime) return;
        Vector3 direction = Target.bounds.center - firePoint.position;
        if (direction.sqrMagnitude < 0.0001f || Physics.Linecast(firePoint.position, Target.bounds.center,
            World, QueryTriggerInteraction.Ignore)) return;

        var stats = PlayerUpgradeHandler.Instance;
        int count = stats ? Mathf.Clamp(stats.petProjectileCount, 1, 3) : 1;
        float damage = baseDamage * (stats ? stats.PetDamage : 1f);
        float rate = stats ? stats.PetRate : 1f;
        nextFireTime = Time.time + Mathf.Max(0.25f, baseFireRate / Mathf.Max(0.1f, rate));

        // 射向目标中心，不使用带有模型朝向补偿的精灵骨骼轴。
        var aim = Quaternion.LookRotation(direction);
        for (int i = 0; i < count; i++)
        {
            float angle = (i - (count - 1) * 0.5f) * spreadAngle;
            var rotation = aim * Quaternion.Euler(0f, angle, 0f);
            var ball = Instantiate(magicProjectilePrefab, firePoint.position, rotation);
            if (!ball.TryGetComponent(out PetProjectile shot)) shot = ball.AddComponent<PetProjectile>();
            shot.Initialize(Target, projectileSpeed, damage, turnSpeed, World | enemyLayer.value);
        }
        if (Random.value < 0.2f && PetVoiceSystem.Instance && !PetVoiceSystem.Instance.IsSpeaking)
            PetVoiceSystem.Instance.PlayVoice("Attack");
    }

    private void FindTarget()
    {
        int count = Physics.OverlapSphereNonAlloc(firePoint.position, attackRange, nearby, enemyLayer,
            QueryTriggerInteraction.Ignore);
        float best = float.MaxValue;
        Target = null;
        for (int i = 0; i < count; i++)
        {
            var hit = nearby[i];
            if (!hit || !hit.GetComponentInParent<SnowmanHealth>()) continue;
            float distance = (hit.bounds.center - firePoint.position).sqrMagnitude;
            if (distance >= best || Physics.Linecast(firePoint.position, hit.bounds.center, World,
                QueryTriggerInteraction.Ignore)) continue;
            best = distance;
            Target = hit;
        }
    }
}

public class PetProjectile : MonoBehaviour
{
    private Collider target;
    private float speed, damage, turnSpeed;
    private int mask;

    public void Initialize(Collider destination, float velocity, float amount, float turn, int hitMask)
    {
        target = destination;
        speed = velocity;
        damage = amount;
        turnSpeed = turn;
        mask = hitMask;
        // 旧预制件的静态碰撞球会挡住玩家和其他投射物。移动由扫掠检测统一负责。
        if (TryGetComponent(out Collider own)) own.enabled = false;
        Destroy(gameObject, 5f);
    }

    private void Update()
    {
        if (Time.timeScale <= 0f) return;
        if (!target || !target.enabled || !target.gameObject.activeInHierarchy)
        {
            Destroy(gameObject);
            return;
        }
        Vector3 dir = target.bounds.center - transform.position;
        if (dir.sqrMagnitude > 0.001f)
            transform.rotation = Quaternion.RotateTowards(transform.rotation, Quaternion.LookRotation(dir),
                turnSpeed * Mathf.Rad2Deg * Time.deltaTime);
        float step = speed * Time.deltaTime;
        if (Physics.SphereCast(transform.position, 0.055f, transform.forward, out var hit,
            step, mask, QueryTriggerInteraction.Ignore))
        {
            if (hit.collider.GetComponentInParent<SnowmanHealth>() is SnowmanHealth enemy)
            {
                Snowfall.Impact(hit.point, hit.normal, false);
                enemy.TakeDamage(damage);
            }
            Destroy(gameObject);
            return;
        }
        transform.position += transform.forward * step;
    }
}
