using UnityEngine;

/// <summary>场景切换时保留雪地的三色环境光与雾设置，只在天空盒丢失时重建环境反射。</summary>
public class FixLighting : MonoBehaviour
{
    public Material fallbackSkybox;

    private void Start()
    {
        if (!fallbackSkybox || RenderSettings.skybox == fallbackSkybox) return;
        RenderSettings.skybox = fallbackSkybox;
        DynamicGI.UpdateEnvironment();
    }
}
