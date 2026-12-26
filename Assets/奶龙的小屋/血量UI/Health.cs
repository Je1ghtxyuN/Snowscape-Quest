using UnityEngine;
using System;

public class Health
{
    private float currentHealth;
    private float maxHealth;
    public event Action OnHealthChanged;
    public event Action OnDeath;

    public Health(float maxHealth)
    {
        this.maxHealth = Mathf.Max(1f, maxHealth);
        currentHealth = this.maxHealth;
    }

    public void TakeDamage(float amount)
    {
        if (!(amount > 0f) || IsDead()) return;
        currentHealth = Mathf.Max(0f, currentHealth - amount);
        OnHealthChanged?.Invoke();
        if (IsDead()) OnDeath?.Invoke();
    }

    public void Heal(float amount)
    {
        if (amount > 0f && !IsDead() && currentHealth < maxHealth)
            SetHealth(currentHealth + amount);
    }

    public float GetCurrentHealth() => currentHealth;
    public float GetMaxHealth() => maxHealth;
    public bool IsDead() => currentHealth <= 0f;
    public float GetHealthPercentage() => currentHealth / maxHealth;

    public void SetHealth(float newHealth)
    {
        if (float.IsNaN(newHealth)) return;
        currentHealth = Mathf.Clamp(newHealth, 0f, maxHealth);
        OnHealthChanged?.Invoke();
    }

    public void IncreaseMaxHealth(float amount)
    {
        if (!(amount > 0f) || IsDead()) return;
        maxHealth += amount;
        currentHealth += amount;
        OnHealthChanged?.Invoke();
    }

    public void ForceUpdate() => OnHealthChanged?.Invoke();
}
