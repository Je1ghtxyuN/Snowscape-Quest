using UnityEngine;
using UnityEngine.UI;

public class HealthUI : MonoBehaviour
{
    [Header("UI Components")]
    [SerializeField] private Image healthFillImage;
    [SerializeField] private GameObject healthBarObject;

    [Header("Settings")]
    [SerializeField] private Vector3 offset = new Vector3(0, 1.5f, 0);

    private Transform targetTransform;
    private Camera view;
    private Health healthSystem;

    public void Initialize(Transform target, Health health)
    {
        Unsubscribe();
        targetTransform = target;
        healthSystem = health;
        view = Camera.main;
        healthSystem.OnHealthChanged += UpdateHealthBar;
        healthSystem.OnDeath += HideHealthBar;
        UpdateHealthBar();
    }

    private void Update()
    {
        if (!targetTransform) return;
        transform.position = targetTransform.position + offset;
        if (!view || !view.isActiveAndEnabled) view = Camera.main;
        if (view) transform.rotation = Quaternion.LookRotation(view.transform.forward, view.transform.up);
    }

    private void UpdateHealthBar()
    {
        if (healthFillImage) healthFillImage.fillAmount = healthSystem.GetHealthPercentage();
    }

    private void HideHealthBar()
    {
        if (healthBarObject) healthBarObject.SetActive(false);
        else gameObject.SetActive(false);
    }

    private void Unsubscribe()
    {
        if (healthSystem == null) return;
        healthSystem.OnHealthChanged -= UpdateHealthBar;
        healthSystem.OnDeath -= HideHealthBar;
    }

    private void OnDestroy() => Unsubscribe();
}
