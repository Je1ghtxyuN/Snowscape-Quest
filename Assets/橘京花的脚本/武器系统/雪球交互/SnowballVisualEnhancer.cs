using UnityEngine;

[RequireComponent(typeof(TrailRenderer))]
public class SnowballVisualEnhancer : MonoBehaviour
{
    public Color startColorLevel0 = new Color(1f, 1f, 1f, 0.5f);
    [ColorUsage(true, true)] public Color startColorLevelMax = new Color(0f, 1f, 1f, 1f);
    public float widthLevel0 = 0.1f;
    public float widthLevelMax = 0.3f;
    private TrailRenderer trail;

    private void Awake()
    {
        trail = GetComponent<TrailRenderer>();
        trail.enabled = trail.emitting = false;
        trail.Clear();
    }

    public void BeginFlight()
    {
        if (!enabled || (ExperimentVisualControl.Instance && !ExperimentVisualControl.Instance.ShouldShowVisuals()))
            return;
        float t = BurnRecoverySystem.Instance ? Mathf.Clamp01(BurnRecoverySystem.Instance.GetRecoveryProgress()) : 0f;
        Color color = Color.Lerp(startColorLevel0, startColorLevelMax, t);
        trail.startColor = color;
        color.a = 0f;
        trail.endColor = color;
        trail.widthMultiplier = Mathf.Min(0.115f, Mathf.Lerp(widthLevel0, widthLevelMax, t) * 0.6f);
        trail.time = Mathf.Lerp(0.10f, 0.21f, t);
        trail.minVertexDistance = 0.06f;
        trail.Clear();
        trail.enabled = trail.emitting = true;
    }
}
