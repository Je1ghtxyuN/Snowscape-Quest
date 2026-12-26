using UnityEngine;

/// <summary>
/// 实验总控制器：管理所有实验分组
/// </summary>
public class ExperimentVisualControl : MonoBehaviour
{
    public static ExperimentVisualControl Instance { get; private set; }

    public enum ExperimentGroup
    {
        GroupA_FullExperience, // Full：环境增强 + 自我身体/视角视觉线索
        GroupB_NoVisuals,      // Environment-only：环境增强，无自我身体/视角视觉线索
        GroupC_NoWaterEnv,     // Baseline：无环境增强，无自我身体/视角视觉线索
        GroupD_EgocentricOnly  // Egocentric-only：无环境增强，保留自我身体/视角视觉线索
    }

    [Header("当前实验分组")]
    [Tooltip("在运行前选择当前被试所属的组别")]
    public ExperimentGroup currentGroup = ExperimentGroup.GroupA_FullExperience;

    void Awake()
    {
        // 和 GameRoundManager 共用 GameManager。只让分组在当前场景生效，
        // 否则重开时会保留已卸载场景的生成器、空气墙和升级面板引用。
        if (Instance != null && Instance != this) { Destroy(this); return; }
        Instance = this;
    }

    private void OnDestroy()
    {
        if (Instance == this) Instance = null;
    }

    // --- 对外提供的判断接口 ---

    /// <summary>
    /// 是否应该显示魔法特效（光柱、发光、材质变化、粒子）
    /// </summary>
    public bool ShouldShowVisuals()
    {
        // A 组和 D 组显示自我身体/视角相关视觉反馈
        return currentGroup == ExperimentGroup.GroupA_FullExperience
            || currentGroup == ExperimentGroup.GroupD_EgocentricOnly;
    }

    /// <summary>
    /// 是否应该保留水体环境（瀑布、河流模型）
    /// </summary>
    public bool ShouldEnableWaterEnvironment()
    {
        // A 组和 B 组保留环境增强；C 组和 D 组关闭环境增强
        return currentGroup == ExperimentGroup.GroupA_FullExperience
            || currentGroup == ExperimentGroup.GroupB_NoVisuals;
    }
}
