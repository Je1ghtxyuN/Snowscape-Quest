using System.Collections.Generic;
using UnityEngine;

public class PlayerHealth : MonoBehaviour
{
    [Header("UI 引用")]
    [SerializeField] private GameObject fixedHealthBarPrefab;
    [SerializeField] private GameObject deathUIPrefab;
    [SerializeField] private float deathTimeScale = 0.3f;
    [Header("受击保护")]
    [Min(0)] public float hitGracePeriod = 0.65f;
    public bool isInvincible;
    public float CurrentHealth => healthSystem.GetCurrentHealth();
    public float MaxHealth => healthSystem.GetMaxHealth();
    public bool IsDead => healthSystem.IsDead();
    public bool IsProtected => isInvincible || shields.Count > 0;

    private readonly Health healthSystem = new Health(100f);
    private readonly HashSet<Component> shields = new HashSet<Component>();
    private float nextHitTime, nextRescueTime;
    private VRLensEffectManager lensEffectManager;
    private IceArmorVisuals armor;

    private void Awake()
    {
        healthSystem.OnDeath += Die;
        healthSystem.OnHealthChanged += OnHealthChanged;
    }

    private void Start()
    {
        lensEffectManager = FindObjectOfType<VRLensEffectManager>();
        armor = GetComponentInChildren<IceArmorVisuals>(true);
        var camera = Camera.main;
        if (!camera || !fixedHealthBarPrefab) return;
        var bar = Instantiate(fixedHealthBarPrefab, camera.transform);
        bar.transform.localPosition = new Vector3(0f, -0.2f, 1.5f);
        bar.transform.localRotation = Quaternion.identity;
        bar.transform.localScale = Vector3.one * 0.002f;
        if (bar.TryGetComponent(out FixedHealthUI healthUI)) healthUI.Initialize(healthSystem);
    }

    // 离开水域与离开冰屋的倒计时相互独立，任一来源有效时保留护盾。
    public void SetShield(Component source, bool active, IceArmorVisuals visuals)
    {
        if (!armor && visuals) armor = visuals;
        if (active) shields.Add(source);
        else shields.Remove(source);
        if (!armor) return;
        if (shields.Count > 0) armor.EnableArmor();
        else armor.DisableArmor();
    }

    private void OnHealthChanged()
    {
        if (lensEffectManager) lensEffectManager.UpdateHealthEffect(healthSystem.GetHealthPercentage());
    }

    public void TakeDamage(float amount)
    {
        var game = GameRoundManager.Instance;
        if (!(amount > 0f) || IsDead || IsProtected || Time.timeScale <= 0f || Time.time < nextHitTime ||
            (game && !game.IsFighting)) return;
        nextHitTime = Time.time + hitGracePeriod;
        if (PlayerUpgradeHandler.Instance) amount = PlayerUpgradeHandler.Instance.AbsorbDamage(amount);
        if (amount <= 0f) return;
        healthSystem.TakeDamage(amount);
        // 救援不依赖镜片材质或语音，且不能在生命值归零的事件中复活玩家。
        if (!IsDead && healthSystem.GetHealthPercentage() < 0.2f && Time.time >= nextRescueTime)
        {
            nextRescueTime = Time.time + 60f;
            if (PetVoiceSystem.Instance) PetVoiceSystem.Instance.PlayVoice("Player_LowHealth");
            Heal(50f);
        }
    }

    public void Heal(float amount) => healthSystem.Heal(amount);
    public void IncreaseMaxHealth(float amount) => healthSystem.IncreaseMaxHealth(amount);

    private void Die()
    {
        var game = GameRoundManager.Instance;
        if (game)
        {
            game.EndRun(false);
            if (game.upgradeUI) return;
        }
        var camera = Camera.main;
        if (camera && deathUIPrefab)
        {
            Instantiate(deathUIPrefab, camera.transform.position + camera.transform.forward * 1.5f,
                camera.transform.rotation);
            Time.timeScale = deathTimeScale;
        }
    }

    private void OnDestroy()
    {
        healthSystem.OnHealthChanged -= OnHealthChanged;
        healthSystem.OnDeath -= Die;
    }
}
