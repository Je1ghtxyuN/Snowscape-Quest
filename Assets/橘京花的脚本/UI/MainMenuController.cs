using UnityEngine;
using TMPro;

public class MainMenuController : MonoBehaviour
{
    public GameObject mainPanel;
    public GameObject difficultyPanel;
    public string gameSceneName = "1";
    private SnowMenu menu;

    private void Start()
    {
        Time.timeScale = 1f;
        var title = mainPanel ? mainPanel.GetComponentInChildren<TMP_Text>(true) : null;
        menu = SnowMenu.Get(title ? title.font : null);
        // 旧面板的根节点同时包含跟随组件、碰撞盒及可抓取的背景。
        if (mainPanel && mainPanel.transform.root.name == "主菜单UI")
            mainPanel.transform.root.gameObject.SetActive(false);
        else
        {
            if (mainPanel) mainPanel.SetActive(false);
            if (difficultyPanel) difficultyPanel.SetActive(false);
        }
        ShowMainPanel();
    }

    public void ShowMainPanel()
    {
        menu.Open(SnowMenu.Screen.Home, "雪 境 奇 遇", back: ExitGame, width: 826);
        menu.Button("开始冒险", 0, 2, 568, 118, ShowDifficultyPanel, 49);
        menu.Button("退出游戏", 0, -142, 568, 102, ExitGame, 39);
    }

    public void ShowDifficultyPanel()
    {
        menu.Open(SnowMenu.Screen.Difficulty, "选择难度", back: ShowMainPanel, height: 552);
        AddMode(0, "简单", -238, 33);
        AddMode(1, "普通", 238, 33);
        AddMode(2, "困难", -238, -75);
        AddMode(3, "无尽挑战", 238, -75);
        menu.Button("返回", 0, -187, 310, 82, ShowMainPanel, 35);
    }

    private void AddMode(int index, string name, float x, float y)
    {
        menu.Button(name, x, y, 446, 92, () => SelectDifficultyAndStart(index), 39);
    }

    public void SelectDifficultyAndStart(int difficultyIndex)
    {
        if (!GameSettings.Instance || difficultyIndex < 0 || difficultyIndex > 3)
        {
            Debug.LogError("请检查 GameSettings 与难度设置。");
            return;
        }
        GameSettings.Instance.currentDifficulty = (DifficultyLevel)difficultyIndex;
        menu.Load(gameSceneName);
    }

    public void ExitGame()
    {
        menu.Confirm("退出游戏？", () =>
        {
#if UNITY_EDITOR
            UnityEditor.EditorApplication.isPlaying = false;
#else
            Application.Quit();
#endif
        }, ShowMainPanel);
    }
}
