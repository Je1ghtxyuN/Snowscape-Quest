using TMPro;
using UnityEngine;
using UnityEngine.SceneManagement;

public class UpgradeUIManager : MonoBehaviour
{
    // 保留原有预制体和外部脚本使用的类型。实际抽取与生效逻辑统一由 UpgradeDeck 管理。
    [System.Serializable]
    public class UpgradeOption
    {
        public string id;
        public string displayText;
        [TextArea] public string description;
    }

    [SerializeField] private GameObject upgradePanel;
    [SerializeField] private TextMeshProUGUI leftButtonText;
    [SerializeField] private TextMeshProUGUI rightButtonText;
    [SerializeField] private GameObject levelUpEffectPrefab;
    [SerializeField] private float playerFeetOffset = -1.7f;
    private TextMeshProUGUI feedback;

    // 旧场景将此脚本挂在可抓取的面板本身。仅隐藏旧物体，
    // 新面板、输入及计时均由独立的 SnowMenu 承担。
    private void Start()
    {
        if (upgradePanel) upgradePanel.SetActive(false);
    }

    private SnowMenu Menu => SnowMenu.Get(leftButtonText ? leftButtonText.font :
        rightButtonText ? rightButtonText.font : null);

    public void ShowUpgradePanel()
    {
        var game = GameRoundManager.Instance;
        if (!game || !game.IsChoosingUpgrade) return;
        var menu = Menu;
        menu.Open(SnowMenu.Screen.Upgrade, "选择强化", pause: true, height: 576, width: 1120);
        int count = game.Choices.Count;
        for (int i = 0; i < count; i++)
        {
            int index = i;
            var card = game.Choices[i];
            float x = (i - (count - 1) * .5f) * 353f;
            var button = menu.Button("", x, 2, 334, 232, () => Choose(index));
            button.name = card.Title;
            string kind = card.Temporary ? "一次性" : $"等级 {card.Level}/{card.MaxLevel}";
            menu.Label(button.transform, $"{card.Category}   |   {kind}", 0, 85, 306, 43, 29, SnowMenu.Ice);
            menu.Label(button.transform, card.Title, 0, 32, 306, 60, 46, Color.white);
            menu.Label(button.transform, card.Description, 0, -52, 304, 109, 31, Color.white, true);
        }
        if (game.RerollsRemaining > 0)
            menu.Button($"重抽  |  剩余 {game.RerollsRemaining} 次", 0, -169, 411, 73, Reroll, 33);
        feedback = menu.Label(menu.Content, "", 0, -231, 970, 55, 30, SnowMenu.Ice);
    }

    private void Reroll()
    {
        var game = GameRoundManager.Instance;
        if (game && game.TryReroll()) ShowUpgradePanel();
        else if (feedback) feedback.text = "没有新选项，重抽次数已保留";
    }

    public void HideUpgradePanel()
    {
        if (SnowMenu.Current == SnowMenu.Screen.Upgrade) Menu.Close();
    }

    public void OnLeftButtonClicked() => Choose(0);
    public void OnRightButtonClicked() => Choose(1);

    private void Choose(int index)
    {
        var game = GameRoundManager.Instance;
        if (!game || !game.IsChoosingUpgrade || index < 0 || index >= game.Choices.Count) return;
        if (!game.TryChooseUpgrade(index))
        {
            if (feedback) feedback.text = "此强化暂不可用，请重新选择";
            return;
        }
        if (game.HasEnded) return;
        if (PlayerVoiceSystem.Instance) PlayerVoiceSystem.Instance.PlayVoice("Level_Up");
        if (ExperimentVisualControl.Instance && !ExperimentVisualControl.Instance.ShouldShowVisuals()) return;
        if (!levelUpEffectPrefab || !Camera.main) return;
        var effect = Instantiate(levelUpEffectPrefab, Camera.main.transform);
        effect.transform.localPosition = Vector3.up * playerFeetOffset;
        effect.transform.localRotation = Quaternion.identity;
        Destroy(effect, 6f);
    }

    public void ShowResult(bool victory)
    {
        var game = GameRoundManager.Instance;
        if (!game) return;
        var menu = Menu;
        string title = victory ? "雪境守护成功" : game.SpawnFailed ? "未找到安全刷新点" : "冒险结束";
        menu.Open(SnowMenu.Screen.Result, title,
            $"击败 {game.TotalKills} 名雪人", pause: true, height: victory ? 558 : 432);
        if (victory)
            menu.Button("继续探索", 0, -15, 672, 114, menu.Close, 41);
        float y = victory ? -160 : -97;
        menu.Button("再来一局", -237, y, 442, 108, () => menu.Load(SceneManager.GetActiveScene().name));
        menu.Button("返回主菜单", 237, y, 442, 108, () => menu.Load("主菜单"));
    }
}
