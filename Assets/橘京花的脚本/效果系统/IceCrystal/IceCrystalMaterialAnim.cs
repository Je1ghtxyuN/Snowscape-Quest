using UnityEngine;

public class IceCrystalMaterialAnim : MonoBehaviour
{
    [SerializeField] private float glowSpeed = 2f;
    private static readonly int Glow = Shader.PropertyToID("_GlowIntensity");
    private Renderer target;
    private MaterialPropertyBlock properties;

    private void Start()
    {
        target = GetComponentInChildren<Renderer>();
        if (!target || !target.sharedMaterial || !target.sharedMaterial.HasProperty(Glow) ||
            (ExperimentVisualControl.Instance && !ExperimentVisualControl.Instance.ShouldShowVisuals()))
        {
            enabled = false;
            return;
        }
        properties = new MaterialPropertyBlock();
        target.GetPropertyBlock(properties);
    }

    private void Update()
    {
        properties.SetFloat(Glow, (Mathf.Sin(Time.time * glowSpeed) + 1f) * 0.5f);
        target.SetPropertyBlock(properties);
    }
}
