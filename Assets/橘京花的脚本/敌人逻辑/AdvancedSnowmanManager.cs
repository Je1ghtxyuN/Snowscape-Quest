using UnityEngine;
using System.Collections.Generic;

public class AdvancedSnowmanManager : MonoBehaviour
{
    [Header("雪人预制体")]
    public GameObject snowmanPrefab;

    [Header("生成参数")]
    public float minDistanceFromPlayer = 8f;
    public float minDistanceBetweenSnowmen = 3f;
    [Tooltip("从区域顶部再抬高多少米向下探测地面")]
    public float spawnHeightOffset = 2.0f;

    [Header("区域设置")]
    public List<string> allowedAreas = new List<string>();

    [Header("🎨 雪人外观多样性设置")]
    [Tooltip("雪人模型里帽子的物体名称 (一定要和Hierarchy里的一致)")]
    public string hatObjectName = "Hat";
    [Tooltip("帽子出现的概率 (0-1)，1表示必定有帽子")]
    [Range(0f, 1f)] public float hatChance = 0.8f;
    [Tooltip("帽子可能出现的颜色")]
    public Color[] hatColors = new Color[] { Color.red, Color.blue, Color.green, Color.black };

    [Space(10)]
    [Tooltip("雪人模型里围巾的物体名称")]
    public string scarfObjectName = "Scarf";
    [Tooltip("围巾出现的概率 (0-1)")]
    [Range(0f, 1f)] public float scarfChance = 0.8f;
    [Tooltip("围巾可能出现的颜色")]
    public Color[] scarfColors = new Color[] { Color.yellow, Color.cyan, Color.magenta, Color.white };

    private AdvancedGameAreaManager areaManager;
    private Transform player;
    private Camera view;
    private readonly List<AdvancedEnemyAI> living = new List<AdvancedEnemyAI>();
    private readonly List<GameObject> fading = new List<GameObject>();
    private MaterialPropertyBlock colors;
    private int pending, limit, failedBatches;
    private float nextSpawn, nextWindup, pressure, nextRecovery;
    private float radius, height;
    private int groundMask;

    public int LiveCount => living.Count;
    internal float Damage { get; private set; }

    private void Awake()
    {
        colors = new MaterialPropertyBlock();
        areaManager = FindObjectOfType<AdvancedGameAreaManager>();
    }

    public void SpawnEnemies(int count)
    {
        ClearAllSnowmen();
        var round = GameRoundManager.Instance;
        int index = round ? Mathf.Max(0, round.currentRoundIndex) : 0;
        var difficulty = round ? round.Difficulty : DifficultyLevel.Normal;
        switch (difficulty)
        {
            case DifficultyLevel.Easy:
                pressure = 0f;
                Damage = 8;
                break;
            case DifficultyLevel.Hard:
                pressure = 0.8f + 0.2f * Mathf.Clamp01(index / 4f);
                Damage = 15;
                break;
            case DifficultyLevel.Endless:
                pressure = Mathf.Lerp(0.25f, 1f, index / 12f);
                Damage = Mathf.Lerp(10, 16, index / 12f);
                break;
            default:
                pressure = 0.4f + 0.2f * Mathf.Clamp01(index / 4f);
                Damage = 12;
                break;
        }

        limit = 3 + Mathf.RoundToInt(pressure * 3f);
        pending = Mathf.Max(0, count);
        view = Camera.main;
        var health = FindObjectOfType<PlayerHealth>();
        player = health ? health.transform : null;
        if (!player)
        {
            var tagged = GameObject.FindGameObjectWithTag("Player");
            if (tagged) player = tagged.transform;
        }
        if (areaManager) areaManager.UpdateAllAreaPoints();

        // 回合开始时只排队，战斗期间分帧实例化。
        if (!snowmanPrefab || !snowmanPrefab.TryGetComponent(out AdvancedEnemyAI ai) ||
            !snowmanPrefab.TryGetComponent(out CapsuleCollider capsule) ||
            !snowmanPrefab.GetComponent<SnowmanHealth>() || !areaManager || !player)
        {
            pending = 0;
            Debug.LogWarning("无法生成雪人，请检查玩家、预制体及区域管理器。", this);
            if (round) round.OnSpawnFailed();
            return;
        }

        Vector3 scale = snowmanPrefab.transform.lossyScale;
        radius = capsule.radius * Mathf.Max(scale.x, scale.z);
        height = Mathf.Max(2f * radius, capsule.height * scale.y);
        groundMask = ai.obstacleLayer | 1 | LayerMask.GetMask("Water");
    }

    private void Update()
    {
        var round = GameRoundManager.Instance;
        if (Time.timeScale <= 0f || (round && !round.IsFighting)) return;
        for (int i = living.Count - 1; i >= 0; --i)
        {
            var enemy = living[i];
            if (enemy && enemy.isActiveAndEnabled && !enemy.isDead) continue;
            // 异常卸载不能冒充击杀，补回尚未完成的名额。
            if (enemy) Destroy(enemy.gameObject);
            living.RemoveAt(i);
            pending++;
        }
        if (pending == 0 || living.Count >= limit || Time.time < nextSpawn) return;

        if (player && areaManager && snowmanPrefab && TryGetPosition(out var point))
        {
            var facing = Vector3.ProjectOnPlane(player.position - point, Vector3.up);
            var snowman = Instantiate(snowmanPrefab, point, Quaternion.LookRotation(facing));
            ApplyRandomAccessory(snowman, hatObjectName, hatChance, hatColors);
            ApplyRandomAccessory(snowman, scarfObjectName, scarfChance, scarfColors);
            var ai = snowman.GetComponent<AdvancedEnemyAI>();
            ai.Initialize(this, player, areaManager, pressure);
            living.Add(ai);
            pending--;
            failedBatches = 0;
            nextSpawn = Time.time + Mathf.Lerp(1.7f, 0.95f, pressure);
            return;
        }

        nextSpawn = Time.time + 0.5f;
        if (living.Count > 0 || ++failedBatches < 10) return;
        pending = 0;
        Debug.LogWarning("未找到安全的雪人出生点，请检查玩家、预制体及活动区域。", this);
        if (round) round.OnSpawnFailed();
    }

    // 脱离战斗超过 15 秒且被遮挡或在视野后方，才允许重选落点，保留血量和任务进度。
    internal bool TryRecover(Vector3 position, out Vector3 point)
    {
        point = default;
        if (!view || !player || !areaManager || Time.time < nextRecovery) return false;
        var eye = view.transform;
        var target = position + Vector3.up * 1.5f;
        if ((target - eye.position).sqrMagnitude < 10f * 10f) return false;
        if (Vector3.Dot(eye.forward, target - eye.position) > 0f &&
            !Physics.Linecast(eye.position, target, groundMask, QueryTriggerInteraction.Ignore)) return false;
        nextRecovery = Time.time + 3f;
        return TryGetPosition(out point) && (point - player.position).sqrMagnitude <= 25f * 25f;
    }

    private bool TryGetPosition(out Vector3 best)
    {
        best = default;
        float bestCost = float.PositiveInfinity;
        Vector3 origin = player.position;
        foreach (var area in areaManager.gameAreas)
        {
            if (!area.isActive || area.boundaryPoints.Count < 3 ||
                (allowedAreas.Count > 0 && !allowedAreas.Contains(area.areaName))) continue;

            // 玩家出生在多边形外。围绕最近边界采样，避免在整张地图上寻找最后一只。
            Vector3 center = areaManager.ClampPointToArea(origin, area);
            for (int i = 0; i < 32; ++i)
            {
                Vector2 disk = Random.insideUnitCircle * (i < 24 ? 23f : 45f);
                var point = center + new Vector3(disk.x, 0, disk.y);
                if (!areaManager.IsPointInArea(point, area)) continue;
                var delta = point - origin;
                delta.y = 0;
                float distance = delta.magnitude;
                if (distance < Mathf.Max(4f, minDistanceFromPlayer)) continue;

                // 优先满足原场景的 20m 分散距离；狭窄地形允许缩短，绝不重叠。
                float spacing = Mathf.Max(2f * radius + 1f, minDistanceBetweenSnowmen);
                float nearest = spacing;
                foreach (var other in living)
                {
                    Vector3 separation = other.transform.position - point;
                    separation.y = 0;
                    nearest = Mathf.Min(nearest, separation.magnitude);
                }
                if (nearest < Mathf.Min(5f, spacing)) continue;
                float cost = distance + 0.8f * (spacing - nearest);
                if (view && Vector3.Dot(view.transform.forward, delta) < 0f) cost += 8f;
                if (cost >= bestCost) continue;

                float top = area.maxY + Mathf.Max(0.5f, spawnHeightOffset);
                point.y = top;
                if (!Physics.Raycast(point, Vector3.down, out var ground, top - area.minY,
                    groundMask, QueryTriggerInteraction.Ignore)) continue;
                if (ground.normal.y < 0.84f || ground.rigidbody ||
                    (!ground.collider.CompareTag("snow") && !ground.collider.CompareTag("rock") &&
                     !ground.collider.CompareTag("Untagged"))) continue;

                point = ground.point + Vector3.up * 0.16f;
                if (Physics.CheckCapsule(point + Vector3.up * radius,
                    point + Vector3.up * (height - radius), radius, groundMask, QueryTriggerInteraction.Ignore)) continue;
                if (Physics.Linecast(point + Vector3.up * 1.4f, origin + Vector3.up, groundMask,
                    QueryTriggerInteraction.Ignore)) cost += 16f;
                if (cost >= bestCost) continue;
                best = point;
                bestCost = cost;
            }
        }
        return bestCost < float.PositiveInfinity;
    }

    internal bool TryBeginThrow(Vector3 position)
    {
        if (Time.time < nextWindup) return false;
        // 头显后方的敌人先走位，避免背后连续挨打。
        if (view && Vector3.Dot(view.transform.forward, (position - view.transform.position).normalized) < 0.55f)
            return false;
        nextWindup = Time.time + Mathf.Lerp(2.25f, 1.18f, pressure);
        return true;
    }

    internal void Defeated(AdvancedEnemyAI enemy)
    {
        if (!living.Remove(enemy)) return;
        for (int i = fading.Count - 1; i >= 0; --i)
            if (!fading[i]) fading.RemoveAt(i);
        fading.Add(enemy.gameObject);
        var round = GameRoundManager.Instance;
        if (round && round.IsFighting) round.OnEnemyKilled();
    }

    public Transform GetNearestEnemy(Vector3 from)
    {
        Transform nearest = null;
        float best = float.PositiveInfinity;
        foreach (var enemy in living)
        {
            if (!enemy || enemy.isDead || !enemy.isActiveAndEnabled) continue;
            float distance = (enemy.transform.position - from).sqrMagnitude;
            if (distance >= best) continue;
            nearest = enemy.transform;
            best = distance;
        }
        return nearest;
    }

    public void ClearAllSnowmen()
    {
        pending = failedBatches = 0;
        nextSpawn = nextWindup = nextRecovery = 0;
        foreach (var enemy in living)
        {
            if (!enemy) continue;
            enemy.gameObject.SetActive(false);
            Destroy(enemy.gameObject);
        }
        living.Clear();
        foreach (var snowman in fading)
        {
            if (!snowman) continue;
            snowman.SetActive(false);
            Destroy(snowman);
        }
        fading.Clear();
    }

    private void ApplyRandomAccessory(GameObject snowman, string partName, float chance, Color[] palette)
    {
        Transform part = FindDeepChild(snowman.transform, partName);
        if (!part) return;
        bool visible = Random.value < chance;
        part.gameObject.SetActive(visible);
        if (!visible || palette == null || palette.Length == 0 ||
            !part.TryGetComponent(out Renderer mesh) || !mesh.sharedMaterial) return;
        Color tint = palette[Random.Range(0, palette.Length)];
        // 旧场景保留纯 RGB 调色板。限制针织物的饱和度和明度，保留低饱和自定义配色。
        Color.RGBToHSV(tint, out float hue, out float saturation, out float value);
        if (saturation > 0.8f) tint = Color.HSVToRGB(hue, 0.68f, Mathf.Min(0.68f, value));
        mesh.GetPropertyBlock(colors);
        colors.SetColor(mesh.sharedMaterial.HasProperty("_BaseColor") ? "_BaseColor" : "_Color", tint);
        mesh.SetPropertyBlock(colors);
    }

    private Transform FindDeepChild(Transform parent, string name)
    {
        for (int i = 0; i < parent.childCount; ++i)
        {
            Transform child = parent.GetChild(i);
            if (child.name == name) return child;
            Transform result = FindDeepChild(child, name);
            if (result) return result;
        }
        return null;
    }
}
