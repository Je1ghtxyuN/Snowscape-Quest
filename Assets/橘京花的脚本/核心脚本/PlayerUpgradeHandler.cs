using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit.Samples.StarterAssets;

public class PlayerUpgradeHandler : MonoBehaviour
{
    public static PlayerUpgradeHandler Instance { get; private set; }
    [SerializeField] private PlayerHealth playerHealth;
    [SerializeField] private PlayerWeaponController weaponController;
    [SerializeField] private DynamicMoveProvider moveProvider;

    [Header("武器与移动")]
    public float damageMultiplier = 1f;
    public float speedMultiplier = 1f;
    [Header("精灵")]
    public int petProjectileCount = 1;
    public float petFireRateMultiplier = 1f;
    public float petDamageMultiplier = 1f;
    private float initialMoveSpeed;
    private int hitStreak, healOnKill, parryHealing, blocks, guard;
    private bool rhythm, focus, bond, petEcho, hasPet;
    private float echoUntil;
    public int BurstLevel { get; private set; }
    public int MagnetLevel { get; private set; }
    public float WeaponDamage => damageMultiplier * (focus ? 1.6f : 1f);
    public float PetDamage => petDamageMultiplier * (bond ? 2f : 1f);
    public float PetRate => petFireRateMultiplier * (Time.time < echoUntil ? 2f : 1f);

    private void Awake()
    {
        if (Instance && Instance != this) { Destroy(this); return; }
        Instance = this;
    }

    private void Start()
    {
        if (!playerHealth) playerHealth = GetComponent<PlayerHealth>();
        if (!weaponController) weaponController = GetComponentInChildren<PlayerWeaponController>(true);
        if (!moveProvider) moveProvider = GetComponentInChildren<DynamicMoveProvider>(true);
        if (moveProvider) initialMoveSpeed = moveProvider.moveSpeed;
        var companion = FindObjectOfType<PetCombatSystem>();
        hasPet = companion && companion.isActiveAndEnabled && companion.firePoint && companion.magicProjectilePrefab;
    }

    public bool CanOffer(string id)
    {
        switch (id)
        {
            case "HEAL": return playerHealth && playerHealth.CurrentHealth < playerHealth.MaxHealth;
            case "VITALITY": case "GUARD": case "MEND": case "SHELTER": return playerHealth;
            case "SPEED": return moveProvider && initialMoveSpeed > 0f;
            case "SWORD": return weaponController && weaponController.iceSwordObject && !IsSwordUnlocked();
            case "RIPOSTE": return IsSwordUnlocked() && playerHealth;
            case "PET_RATE": case "PET_MULTI": case "PET_DMG": case "BOND": case "PET_ECHO": return hasPet;
            default: return true;
        }
    }

    public bool Apply(RunUpgrade card)
    {
        if (card == null || !CanOffer(card.Id)) return false;
        switch (card.Id)
        {
            case "HEAL": UpgradeHeal(40f); break;
            case "DAMAGE": UpgradeDamage(0.25f); break;
            case "BURST": BurstLevel = card.Level; break;
            case "RHYTHM": rhythm = true; hitStreak = 0; break;
            case "SWORD": UnlockSword(); break;
            case "RIPOSTE": parryHealing = card.Level * 5; break;
            case "SPEED": UpgradeSpeed(0.1f); break;
            case "PET_MULTI": UpgradePetMultishot(); break;
            case "PET_RATE": UpgradePetFireRate(0.25f); break;
            case "PET_DMG": UpgradePetDamage(0.3f); break;
            case "PET_ECHO": petEcho = true; break;
            case "MEND": healOnKill = card.Level * 3; break;
            case "VITALITY": playerHealth.IncreaseMaxHealth(20f); break;
            case "GUARD": guard = card.Level; break;
            case "MAGNET": MagnetLevel = card.Level; break;
            case "FOCUS": focus = true; break;
            case "BOND": bond = true; break;
            case "SHELTER": blocks = 3; break;
            default: return false;
        }
        return true;
    }

    public void ExpireWaveBonuses()
    {
        blocks = 0;
        focus = bond = false;
        echoUntil = 0f;
    }

    public float OnSnowballHit()
    {
        if (petEcho) echoUntil = Time.time + 4f;
        return rhythm && ++hitStreak % 3 == 0 ? 2f : 1f;
    }

    public float AbsorbDamage(float damage)
    {
        if (blocks <= 0) return damage * (1f - guard * 0.1f);
        blocks--;
        return 0f;
    }

    public void OnParry() => UpgradeHeal(parryHealing);
    public void OnKill() => UpgradeHeal(healOnKill);
    public void UpgradeHeal(float amount) { if (playerHealth && amount > 0f) playerHealth.Heal(amount); }
    public void UpgradeDamage(float percentage) => damageMultiplier += percentage;
    public void UpgradeSpeed(float percentage)
    {
        speedMultiplier = Mathf.Clamp(speedMultiplier + percentage, 1f, 1.2f);
        if (moveProvider) moveProvider.moveSpeed = initialMoveSpeed * speedMultiplier;
    }
    public void UnlockSword() { if (weaponController) weaponController.UnlockSword(); }
    public bool IsSwordUnlocked() => weaponController && weaponController.hasUnlockedSword;
    public void UpgradePetMultishot() => petProjectileCount = Mathf.Min(3, petProjectileCount + 1);
    public void UpgradePetFireRate(float amount) => petFireRateMultiplier += amount;
    public void UpgradePetDamage(float amount) => petDamageMultiplier += amount;

    private void OnDestroy()
    {
        if (Instance == this) Instance = null;
    }
}
