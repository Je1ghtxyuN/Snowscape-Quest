using UnityEngine;
using UnityEngine.UI;

public class HealthUI : MonoBehaviour
{
    [Header("血条")]
    [SerializeField] private Image healthFillImage;
    [SerializeField] private GameObject healthBarObject;
    [SerializeField] private Vector3 offset = new Vector3(0, 1.5f, 0);

    private Transform targetTransform;
    private Camera view;
    private Health healthSystem;
    private Image warning;
    private RectTransform countdown;
    private Canvas canvas;
    private bool charging;

    public void Initialize(Transform target, Health health)
    {
        Unsubscribe();
        targetTransform = target;
        healthSystem = health;
        canvas = GetComponent<Canvas>();
        view = Camera.main;
        healthSystem.OnHealthChanged += UpdateHealthBar;
        healthSystem.OnDeath += HideHealthBar;
        if (TryGetComponent(out GraphicRaycaster raycaster)) raycaster.enabled = false;
        if (healthFillImage)
        {
            healthFillImage.raycastTarget = false;
            healthFillImage.color = new Color32(49, 187, 195, 255);
        }
        UpdateHealthBar();
        LateUpdate();
    }

    private void LateUpdate()
    {
        if (!targetTransform) return;
        if (!view || !view.isActiveAndEnabled) view = Camera.main;
        Vector3 position = targetTransform.position + offset;
        if (canvas)
        {
            // Keep the skyline clear until an enemy approaches, takes damage or winds up.
            bool close = view && (position - view.transform.position).sqrMagnitude < 14f * 14f;
            bool show = charging || close || healthSystem.GetHealthPercentage() < 1f;
            if (canvas.enabled != show) canvas.enabled = show;
            if (!show) return;
        }
        transform.SetPositionAndRotation(position, view ? view.transform.rotation : Quaternion.identity);
    }

    // 蓄力条在血条下方由中心向两边延伸，不依赖颜色区分，也不闪屏。
    public void SetWarning(float progress)
    {
        charging = progress >= 0f;
        if (progress < 0f)
        {
            if (warning) warning.gameObject.SetActive(false);
            return;
        }
        if (!warning)
        {
            warning = MakeBar("Windup", transform, new Color32(68, 40, 29, 255), 112f, 14f);
            warning.rectTransform.anchoredPosition = new Vector2(0, -23f);
            countdown = MakeBar("Charge", warning.transform, new Color32(255, 178, 63, 255), 106f, 9f).rectTransform;
        }
        if (!warning.gameObject.activeSelf) warning.gameObject.SetActive(true);
        countdown.localScale = new Vector3(Mathf.Lerp(0.1f, 1f, progress), 1f, 1f);
    }

    private static Image MakeBar(string title, Transform parent, Color tint, float width, float height)
    {
        var obj = new GameObject(title, typeof(RectTransform), typeof(Image));
        obj.layer = parent.gameObject.layer;
        obj.transform.SetParent(parent, false);
        var image = obj.GetComponent<Image>();
        image.color = tint;
        image.raycastTarget = false;
        image.rectTransform.sizeDelta = new Vector2(width, height);
        return image;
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
