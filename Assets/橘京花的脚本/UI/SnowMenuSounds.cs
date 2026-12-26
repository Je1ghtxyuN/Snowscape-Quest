using UnityEngine;

// 引用 XR 模板原音频，避免复制文件或依赖旧面板的激活状态。
public sealed class SnowMenuSounds : ScriptableObject
{
    public AudioClip hover;
    public AudioClip click;
}
