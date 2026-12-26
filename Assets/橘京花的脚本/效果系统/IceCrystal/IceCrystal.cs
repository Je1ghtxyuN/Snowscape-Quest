using UnityEngine;

[RequireComponent(typeof(Collider), typeof(Rigidbody))]
public class IceCrystal : MonoBehaviour
{
    [Header("吸附设置")]
    [SerializeField] private float attractRange = 5f;
    [SerializeField] private float attractSpeed = 8f;
    [SerializeField] private float minHeight = 0.5f;
    [SerializeField] private float floatAmplitude = 0.2f;
    [SerializeField] private float floatFrequency = 2f;

    private IceCrystalEffectSystem collector;
    private Collider shell;
    private Vector3 start, resting;
    private float elapsed;
    private bool attracting, collected;
    private const float DropTime = 0.5f;

    private void Awake()
    {
        shell = GetComponent<Collider>();
        shell.isTrigger = true;
        shell.enabled = false;
        // 旧冰晶预制件早于 RequireComponent，升级项目不会自动补上刚体。
        if (!TryGetComponent(out Rigidbody body)) body = gameObject.AddComponent<Rigidbody>();
        body.useGravity = false;
        body.isKinematic = true;
    }

    private void Start()
    {
        var hero = PlayerUpgradeHandler.Instance;
        if (hero) collector = hero.GetComponent<IceCrystalEffectSystem>();
        if (!collector) collector = FindObjectOfType<IceCrystalEffectSystem>();
        start = transform.position;
        Vector2 spread = Random.insideUnitCircle * 0.5f;
        resting = start + new Vector3(spread.x, 0f, spread.y);
        if (Physics.Raycast(resting + Vector3.up * 0.8f, Vector3.down, out var hit, 12f,
            1 | (1 << 6) | (1 << 4), QueryTriggerInteraction.Ignore))
            resting.y = hit.point.y + Mathf.Clamp(minHeight, 0.45f, 1.15f);
        Destroy(gameObject, 90f);
    }

    private void Update()
    {
        if (collected || Time.timeScale <= 0f) return;
        elapsed += Time.deltaTime;
        transform.Rotate(Vector3.up, 48f * Time.deltaTime);
        if (elapsed < DropTime)
        {
            float t = elapsed / DropTime;
            transform.position = Vector3.Lerp(start, resting, t) + Vector3.up * (Mathf.Sin(t * Mathf.PI) * 0.7f);
            return;
        }
        if (!shell.enabled) shell.enabled = true;
        if (!attracting)
        {
            transform.position = resting + Vector3.up * (Mathf.Sin(elapsed * floatFrequency) * floatAmplitude);
            if (!collector) return;
            var stats = PlayerUpgradeHandler.Instance;
            float range = attractRange + (stats ? stats.MagnetLevel * 3f : 0f);
            if ((Target - transform.position).sqrMagnitude > range * range) return;
            attracting = true;
        }
        if (!collector) return;
        // 吸附和到达判定统一使用胸前坐标。无身体碰撞器时也能正常吸收。
        Vector3 destination = Target;
        transform.position = Vector3.MoveTowards(transform.position, destination,
            Mathf.Max(1f, attractSpeed) * Time.deltaTime);
        if ((destination - transform.position).sqrMagnitude < 0.04f) Collect();
    }

    private Vector3 Target => collector.transform.position + Vector3.up;

    private void OnTriggerEnter(Collider other)
    {
        if (collector && other.GetComponentInParent<IceCrystalEffectSystem>() == collector) Collect();
    }

    private void Collect()
    {
        if (collected || !collector) return;
        collected = true;
        shell.enabled = false;
        collector.CollectIceCrystal();
        Destroy(gameObject);
    }
}
