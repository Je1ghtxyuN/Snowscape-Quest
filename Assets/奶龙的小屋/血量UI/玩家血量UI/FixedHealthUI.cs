using UnityEngine;
using UnityEngine.UI;

public class FixedHealthUI : MonoBehaviour
{
    [Header("UI Components")]
    [SerializeField] private Image healthFillImage;
    [SerializeField] private Image healthBackground;

    [Header("Color Settings")]
    [SerializeField] private Color fullHealthColor = Color.red;
    [SerializeField] private Color lowHealthColor = Color.blue;
    [SerializeField] private float criticalThreshold = .2f;

    private Health healthSystem;
    private Canvas healthCanvas;

    public void Initialize(Health health)
    {
        Unsubscribe();
        healthSystem = health;
        if (health == null) return;
        healthCanvas = GetComponent<Canvas>();
        if (healthBackground) healthBackground.raycastTarget = false;
        if (healthFillImage) healthFillImage.raycastTarget = false;
        healthSystem.OnHealthChanged += UpdateHealthBar;
        healthSystem.OnDeath += HandleDeath;
        UpdateHealthBar();
    }

    private void LateUpdate()
    {
        // 只让出弹窗显示空间，血量事件和脚本本身保持启用。
        if (healthCanvas && healthCanvas.enabled == SnowMenu.BlocksGameplay)
            healthCanvas.enabled = !SnowMenu.BlocksGameplay;
    }

    private void UpdateHealthBar()
    {
        if (!healthFillImage || healthSystem == null) return;
        float amount = Mathf.Clamp01(healthSystem.GetHealthPercentage());
        healthFillImage.fillAmount = amount;
        healthFillImage.color = amount <= criticalThreshold ? lowHealthColor : Color.Lerp(lowHealthColor, fullHealthColor, amount);
    }

    private void HandleDeath()
    {
        if (!healthFillImage) return;
        healthFillImage.fillAmount = 0f;
        healthFillImage.color = Color.gray;
    }

    private void Unsubscribe()
    {
        if (healthSystem == null) return;
        healthSystem.OnHealthChanged -= UpdateHealthBar;
        healthSystem.OnDeath -= HandleDeath;
    }

    private void OnDestroy() => Unsubscribe();
}
