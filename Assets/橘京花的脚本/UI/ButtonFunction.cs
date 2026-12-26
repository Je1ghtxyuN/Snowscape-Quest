using UnityEngine;
using UnityEngine.SceneManagement;

// 兼容旧预制体上的 UnityEvent。暂停和切换场景由同一处管理时钟。
public class ButtonFunction : MonoBehaviour
{
    [SerializeField] private string sceneToSwitch;
    [SerializeField] private GameObject menuUI;

    public void ClickDebug() => Debug.Log("Click!");
    public void SwitchScene() => SnowMenu.Get().Load(sceneToSwitch);
    public void ExitApplication() => Application.Quit();

    public void CloseMenu()
    {
        if (SnowMenu.Current == SnowMenu.Screen.Pause) SnowMenu.Get().Close();
        if (menuUI) menuUI.SetActive(false);
    }

    public void reLoadScene() => SnowMenu.Get().Load(string.IsNullOrEmpty(sceneToSwitch)
        ? SceneManager.GetActiveScene().name : sceneToSwitch);
}
