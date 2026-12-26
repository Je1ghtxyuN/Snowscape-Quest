using UnityEngine;

// 普通雪人和暴风雪人保留不同组件类型，避免旧武器一次命中两次扣血。
public class EnemyHealth : SnowmanHealth { }

public abstract class SnowmanHealth : MonoBehaviour
{
    [Header("血量")]
    [SerializeField] private float initialHealth = 100f;
    [SerializeField] private GameObject healthBarPrefab;
    [Header("死亡特效")]
    [SerializeField] private GameObject explosionParticlePrefab;
    [SerializeField] private AudioClip deathSound;
    [Header("冰晶掉落")]
    [SerializeField] private GameObject iceCrystalPrefab;
    [SerializeField, Range(0f, 1f)] private float crystalDropChance = 0.7f;

    private Health health;
    private HealthUI bar;
    private AdvancedEnemyAI ai;
    private bool dead;

    protected void Awake()
    {
        health = new Health(Mathf.Max(1f, initialHealth));
        health.OnDeath += Die;
        ai = GetComponent<AdvancedEnemyAI>();
    }

    protected void Start()
    {
        if (!healthBarPrefab || dead) return;
        var instance = Instantiate(healthBarPrefab, transform.position, Quaternion.identity);
        // 保留世界缩放，随敌人禁用或销毁，清场无需扫描所有血条。
        instance.transform.SetParent(transform, true);
        if (instance.TryGetComponent(out bar)) bar.Initialize(transform, health);
    }

    internal void Warn(float progress)
    {
        if (bar) bar.SetWarning(progress);
    }

    public void TakeDamage(float amount)
    {
        if (!isActiveAndEnabled || dead || !(amount > 0f) || float.IsInfinity(amount) ||
            Time.timeScale <= 0f || (ai && ai.isDead)) return;
        var round = GameRoundManager.Instance;
        if (ai && round && !round.IsFighting) return;
        health.TakeDamage(amount);
    }

    private void Die()
    {
        if (dead) return;
        dead = true;
        health.OnDeath -= Die;
        if (ai) ai.MarkAsDead();
        if (TryGetComponent(out EnemyAI legacy) && legacy.enabled)
        {
            legacy.MarkAsDead();
            legacy.StopAllCoroutines();
            legacy.enabled = false;
        }
        if (TryGetComponent(out Collider shell)) shell.enabled = false;
        if (TryGetComponent(out Rigidbody body))
        {
            body.collisionDetectionMode = CollisionDetectionMode.Discrete;
            body.isKinematic = true;
        }

        if (iceCrystalPrefab && Random.value < crystalDropChance)
        {
            Instantiate(iceCrystalPrefab, transform.position + Vector3.up * 0.8f, Quaternion.identity);
            if (PetVoiceSystem.Instance) PetVoiceSystem.Instance.TryPlayFirstDropVoice();
        }

        if (explosionParticlePrefab && (!ExperimentVisualControl.Instance || ExperimentVisualControl.Instance.ShouldShowVisuals()))
        {
            var effect = Instantiate(explosionParticlePrefab, transform.position, Quaternion.identity);
            Destroy(effect, 2f);
        }

        if (deathSound) Snowfall.PlayImpact(deathSound, transform.position, 0.7f);
        if (TryGetComponent(out Animator animator) && animator.runtimeAnimatorController)
        {
            // 从挥臂中也能直接进入死亡动画，避免永久等待不存在的 DeathState。
            animator.Play(ai ? ai.dieAnimParam : "die", 0, 0f);
            Destroy(gameObject, 1.9f);
        }
        else
        {
            gameObject.SetActive(false);
            Destroy(gameObject);
        }

        // 完成掉落/失活后再报告，最后一次击杀可能同步触发清场。
        if (ai) ai.ReportDefeat();
    }

    protected void OnDestroy()
    {
        if (health != null) health.OnDeath -= Die;
    }
}
