using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;

public class XRUIToggle : MonoBehaviour
{
    [SerializeField] private InputActionReference menuAction;
    [SerializeField] private GameObject uiCanvas;
    [SerializeField] private bool pauseGameWhenOpen = true;
    private SnowMenu menu;
    private bool enabledHere;

    private void Start()
    {
        if (uiCanvas) uiCanvas.SetActive(false);
        menu = SnowMenu.Get();
        menu.PauseRequested = ShowPause;
        // 保留场景的左手 X 绑定，不在启用的共享 Action 上动态增加绑定。
        menu.PauseAction = menuAction ? menuAction.action : null;
        if (menu.PauseAction != null && !menu.PauseAction.enabled)
        {
            menu.PauseAction.Enable();
            enabledHere = true;
        }
    }

    private void ShowPause()
    {
        var game = GameRoundManager.Instance;
        if (game && (game.IsChoosingUpgrade || game.HasEnded && !game.isGameComplete)) return;
        menu.Open(SnowMenu.Screen.Pause, "暂停冒险", "握住雪球，挥臂松手投出   /   解锁后按 B 切换剑", menu.Close, pauseGameWhenOpen);
        menu.Button("继续游戏", 0, 7, 580, 112, menu.Close);
        menu.Button("重新开始", -237, -132, 442, 100, () =>
            menu.Confirm("重新开始？", () => menu.Load(SceneManager.GetActiveScene().name), ShowPause));
        menu.Button("返回主菜单", 237, -132, 442, 100, () =>
            menu.Confirm("返回主菜单？", () => menu.Load("主菜单"), ShowPause));
    }

    private void OnDestroy()
    {
        if (!menu) return;
        if (enabledHere) menu.PauseAction?.Disable();
        menu.PauseAction = null;
        menu.PauseRequested = null;
    }
}
