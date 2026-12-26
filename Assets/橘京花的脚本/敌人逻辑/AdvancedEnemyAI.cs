using UnityEngine;


[RequireComponent(typeof(Rigidbody))]
[RequireComponent(typeof(Collider))]
public class AdvancedEnemyAI : MonoBehaviour
{
    [Header("移动速度设置")]
    public float patrolSpeed = 2f; // 巡逻慢一点
    public float chaseSpeed = 5f;
    public float rotationSpeed = 15f; // 转向速度

    [Header("巡逻设置 (随机游荡)")]
    public float patrolRadius = 10f;
    public float waitTime = 2f;

    [Header("防卡死设置")]
    public float stuckCheckInterval = 0.5f;
    public float minMoveDistance = 0.1f;
    public float changeDirectionCooldown = 1.0f;

    [Header("防穿模保护")]
    [Tooltip("如果Y轴低于这个值，视为掉出地图，将强制重置位置")]
    public float minimumY = -10f;

    [Header("玩家检测")]
    public float detectionRange = 10f;
    public float attackRange = 7f;
    public float losePlayerRange = 25f;
    [Tooltip("失去视线后的记忆时间")]
    public float memoryDuration = 3f;
    public LayerMask playerLayer;
    public LayerMask obstacleLayer;

    [Header("攻击设置")]
    public GameObject snowballPrefab;
    public Transform firePoint;
    public float attackCooldown = 2f;
    public float launchAngle = 25f;

    [Header("动画")]
    public Animator animator;
    public string walkAnimParam = "isWalking";
    public string attackAnimParam = "Attack";
    public string dieAnimParam = "die";

    public bool isDead;
    private AdvancedSnowmanManager owner;
    private AdvancedGameAreaManager areas;
    private Transform player;
    private Rigidbody body;
    private Collider shell, playerBody;
    private SnowmanHealth health;
    private int worldMask;
    private float pressure = 0.4f;
    private Vector3 home, waypoint, lastSeen, aim, samplePosition;
    private float nextScan, lastVisible, waitUntil, nextShot, releaseAt, windup;
    private float checkAt, sidestepUntil, nextTurn, side;
    private bool chasing, visible, charging, walking, waiting, swingStarted;
    private float nextRecovery;

    internal void Initialize(AdvancedSnowmanManager spawner, Transform target, AdvancedGameAreaManager map, float level)
    {
        owner = spawner;
        player = target;
        areas = map;
        pressure = level;
    }

    private void Start()
    {
        Snowscape.Models.SnowmanRig.Apply(gameObject);
        body = GetComponent<Rigidbody>();
        shell = GetComponent<Collider>();
        health = GetComponent<SnowmanHealth>();
        if (!animator) animator = GetComponent<Animator>();
        if (!player)
        {
            var target = GameObject.FindGameObjectWithTag("Player");
            if (target) player = target.transform;
        }
        if (player) playerBody = player.GetComponent<Collider>();
        if (!areas) areas = FindObjectOfType<AdvancedGameAreaManager>();

        body.isKinematic = false;
        body.useGravity = true;
        body.constraints = RigidbodyConstraints.FreezeRotation;
        body.interpolation = RigidbodyInterpolation.Interpolate;
        body.collisionDetectionMode = CollisionDetectionMode.Continuous;
        worldMask = obstacleLayer | 1; // 障碍层和默认层的空气墙
        home = samplePosition = body.position;
        side = Random.value < 0.5f ? -1f : 1f;
        nextScan = Time.time + Random.Range(0f, 0.18f);
        nextShot = Time.time + 1.8f;
        nextRecovery = Time.time + 15f;
        checkAt = Time.time + stuckCheckInterval;
        PickWaypoint();
    }

    private Vector3 TargetCenter => playerBody && playerBody.enabled
        ? playerBody.bounds.center : player.position + Vector3.up;

    private void FixedUpdate()
    {
        if (isDead) return;
        var round = GameRoundManager.Instance;
        if (!player || (owner && round && !round.IsFighting))
        {
            CancelThrow();
            Move(Vector3.zero);
            return;
        }

        if (body.position.y < minimumY)
        {
            Relocate(home);
            return;
        }

        if (charging)
        {
            Move(Vector3.zero);
            Face(aim);
            // 场景的 Attack 动画约 0.93 秒，挥臂在中段完成，后段收手。
            if (!swingStarted && animator && Time.time >= releaseAt - 0.53f)
            {
                animator.Play(attackAnimParam, 0, 0f);
                swingStarted = true;
            }
            if (health) health.Warn(1f - (releaseAt - Time.time) / windup);
            if (Time.time >= releaseAt)
            {
                CancelThrow();
                Throw();
                nextShot = Time.time + Mathf.Max(1f, attackCooldown) *
                    Mathf.Lerp(1.55f, 0.95f, pressure) + Random.Range(0f, 0.45f);
                side = -side;
            }
            return;
        }

        if (Time.time >= nextScan) Scan();
        if (owner && !chasing && Time.time >= nextRecovery)
        {
            nextRecovery = Time.time + 8f;
            if (owner.TryRecover(body.position, out var safePoint)) Relocate(safePoint);
        }
        if (chasing) Engage();
        else Patrol();
    }

    private void Relocate(Vector3 point)
    {
        CancelThrow();
        body.velocity = Vector3.zero;
        body.position = home = samplePosition = point;
        chasing = visible = false;
        nextShot = Time.time + 2f;
        nextRecovery = Time.time + 15f;
        PickWaypoint();
    }

    private void Scan()
    {
        nextScan = Time.time + (chasing ? 0.12f : 0.24f);
        float range = chasing ? losePlayerRange : detectionRange;
        Vector3 target = TargetCenter;
        Vector3 eye = body.position + Vector3.up * 1.5f;
        visible = (target - eye).sqrMagnitude <= range * range &&
            !Physics.Linecast(eye, target, worldMask, QueryTriggerInteraction.Ignore);
        if (visible)
        {
            if (!chasing)
            {
                if (PetVoiceSystem.Instance) PetVoiceSystem.Instance.TryPlayEnemySpottedVoice();
                nextShot = Mathf.Max(nextShot, Time.time + 0.8f);
            }
            lastSeen = target;
            lastVisible = Time.time;
            nextRecovery = Time.time + 15f;
            chasing = true;
        }
        else if (chasing && Time.time - lastVisible > memoryDuration)
        {
            chasing = false;
            PickWaypoint();
        }
    }

    private void Engage()
    {
        Vector3 delta = Flat(lastSeen - body.position);
        float distance = delta.magnitude;
        Face(lastSeen);
        if (visible && distance <= attackRange && distance > 2.4f && Time.time >= nextShot &&
            firePoint && snowballPrefab && (!owner || owner.TryBeginThrow(body.position + Vector3.up * 1.5f)))
        {
            // 前摇开始即锁定落点。此后不再修正瞄准，横移即可闪避。
            aim = TargetCenter;
            windup = Mathf.Lerp(1.12f, 0.8f, pressure);
            releaseAt = Time.time + windup;
            charging = true;
            swingStarted = false;
            Move(Vector3.zero);
            if (health) health.Warn(0f);
            return;
        }

        Vector3 direction = delta.normalized;
        float speed = chaseSpeed * Mathf.Lerp(0.52f, 0.83f, pressure);
        if (visible && distance < attackRange * 0.86f)
        {
            // 近身后让出空间，冷却时沿弧线换位。
            float retreat = Mathf.Clamp01((4.5f - distance) * 0.8f);
            Vector3 tangent = Vector3.Cross(Vector3.up, direction) * side;
            direction = (tangent * 0.6f - direction * retreat).normalized;
            speed *= 0.43f;
        }
        Steer(direction, speed);
    }

    private void PickWaypoint()
    {
        waiting = false;
        Vector2 offset = Random.insideUnitCircle * patrolRadius;
        waypoint = home + new Vector3(offset.x, 0, offset.y);
        // 远处巡逻偏向玩家所在的区域边缘。
        if (owner && player)
        {
            Vector3 center = areas ? areas.ClampPointToNearestArea(player.position) : player.position;
            waypoint = center + new Vector3(offset.x, 0, offset.y) * 0.55f;
        }
        if (areas) waypoint = areas.ClampPointToNearestArea(waypoint);
    }

    private void Patrol()
    {
        Vector3 delta = Flat(waypoint - body.position);
        if (waiting || delta.sqrMagnitude < 0.36f)
        {
            Move(Vector3.zero);
            if (!waiting)
            {
                waiting = true;
                waitUntil = Time.time + waitTime;
            }
            if (Time.time >= waitUntil) PickWaypoint();
            return;
        }
        Face(waypoint);
        Steer(delta.normalized, patrolSpeed * 0.72f);
    }

    private void Steer(Vector3 direction, float speed)
    {
        if (Time.time >= checkAt)
        {
            if (Flat(body.position - samplePosition).sqrMagnitude < minMoveDistance * minMoveDistance &&
                Time.time >= nextTurn)
            {
                if (!chasing) PickWaypoint();
                side = -side;
                sidestepUntil = Time.time + 0.85f;
                nextTurn = Time.time + changeDirectionCooldown;
            }
            samplePosition = body.position;
            checkAt = Time.time + Mathf.Max(0.2f, stuckCheckInterval);
        }

        if (Time.time < sidestepUntil || !CanStep(direction))
        {
            direction = Vector3.Cross(Vector3.up, direction) * side;
            if (!CanStep(direction)) direction = CanStep(-direction) ? -direction : Vector3.zero;
        }
        Move(direction * speed);
    }

    private bool CanStep(Vector3 direction)
    {
        if (direction.sqrMagnitude < 0.01f) return false;
        Vector3 origin = body.position + Vector3.up * 0.85f;
        if (Physics.SphereCast(origin, 0.46f, direction, out _, 0.55f, worldMask,
            QueryTriggerInteraction.Ignore)) return false;
        return Physics.Raycast(origin + direction * 0.85f, Vector3.down, out var floor, 1.65f,
            worldMask, QueryTriggerInteraction.Ignore) && floor.normal.y > 0.65f &&
            !floor.collider.CompareTag("water");
    }

    private void Move(Vector3 velocity)
    {
        bool moving = velocity.sqrMagnitude > 0.01f;
        if (walking != moving && animator) animator.SetBool(walkAnimParam, moving);
        walking = moving;
        velocity.y = body.velocity.y;
        body.velocity = velocity;
    }

    private void Face(Vector3 target)
    {
        var forward = Flat(target - body.position);
        if (forward.sqrMagnitude < 0.001f) return;
        body.MoveRotation(Quaternion.Slerp(body.rotation, Quaternion.LookRotation(forward),
            Time.fixedDeltaTime * rotationSpeed));
    }

    private static Vector3 Flat(Vector3 value)
    {
        value.y = 0f;
        return value;
    }

    private void Throw()
    {
        if (!firePoint || !snowballPrefab) return;
        Vector3 start = firePoint.position;
        // 发射点在身前约 1.2 米。身体到手部以及手部到目标均不能隔墙。
        if (Physics.Linecast(body.position + Vector3.up * 1.5f, start, worldMask, QueryTriggerInteraction.Ignore) ||
            Physics.Linecast(start, aim, worldMask, QueryTriggerInteraction.Ignore) ||
            Physics.Linecast(start, TargetCenter, worldMask, QueryTriggerInteraction.Ignore)) return;

        Vector3 delta = aim - start;
        float rise = Flat(delta).magnitude * Mathf.Tan(Mathf.Clamp(launchAngle, 5f, 55f) * Mathf.Deg2Rad) - delta.y;
        float duration = Mathf.Clamp(Mathf.Sqrt(2f * Mathf.Max(0f, rise) / Mathf.Max(0.1f, -Physics.gravity.y)), 0.68f, 1.16f);
        Vector3 velocity = delta / duration - 0.5f * Physics.gravity * duration;
        var ball = Instantiate(snowballPrefab, start, Quaternion.identity);
        if (ball.TryGetComponent(out SnowballCollision collision)) collision.LaunchEnemy(owner ? owner.Damage : 12f);
        if (ball.TryGetComponent(out Collider ballCollider)) Physics.IgnoreCollision(ballCollider, shell);
        if (ball.TryGetComponent(out Rigidbody projectile))
        {
            projectile.velocity = velocity;
            projectile.angularVelocity = Random.insideUnitSphere * 6f;
        }
        if (!collision) Destroy(ball, 5f);
    }

    private void CancelThrow()
    {
        if (charging && health) health.Warn(-1f);
        charging = false;
    }

    public void MarkAsDead()
    {
        CancelThrow();
        isDead = true;
    }

    internal void ReportDefeat()
    {
        if (owner) owner.Defeated(this);
    }

    private void OnDrawGizmosSelected()
    {
        Gizmos.color = Color.yellow;
        Gizmos.DrawWireSphere(transform.position, detectionRange);
        Gizmos.color = Color.cyan;
        Gizmos.DrawWireSphere(transform.position, losePlayerRange);
        Gizmos.color = Color.green;
        Gizmos.DrawWireSphere(Application.isPlaying ? home : transform.position, patrolRadius);
    }
}
