using UnityEngine;
using UnityEngine.UI;

/// <summary>战斗 HUD 已合并生命值。保留独立血条用于未配置 GameInfoUI 的场景。</summary>
public class FixedHealthUI : MonoBehaviour
{
    [SerializeField] private Image healthFillImage;
    [SerializeField] private Image healthBackground;
    [SerializeField] private Color fullHealthColor = new Color32(91, 226, 202, 255);
    [SerializeField] private Color lowHealthColor = new Color32(255, 133, 111, 255);
    [SerializeField] private float criticalThreshold = .2f;
    private Health healthSystem;

    public void Initialize(Health health)
    {
        if (healthSystem != null) healthSystem.OnHealthChanged -= UpdateHealthBar;
        healthSystem = health;
        if (health == null) return;

        var game = GameRoundManager.Instance;
        var hud = game ? game.gameInfoUI : null;
        if (hud && hud.isActiveAndEnabled && hud.GetComponent<PlayerHealth>())
        {
            gameObject.SetActive(false);
            return;
        }

        if (healthBackground) healthBackground.raycastTarget = false;
        if (healthFillImage) healthFillImage.raycastTarget = false;
        healthSystem.OnHealthChanged += UpdateHealthBar;
        UpdateHealthBar();
    }

    private void UpdateHealthBar()
    {
        if (!healthFillImage || healthSystem == null) return;
        float amount = Mathf.Clamp01(healthSystem.GetHealthPercentage());
        healthFillImage.fillAmount = amount;
        healthFillImage.color = amount <= criticalThreshold ? lowHealthColor : Color.Lerp(lowHealthColor, fullHealthColor, amount);
    }

    private void OnDestroy()
    {
        if (healthSystem != null) healthSystem.OnHealthChanged -= UpdateHealthBar;
    }
}
