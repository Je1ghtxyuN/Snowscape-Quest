using System.Collections;
using UnityEngine;
using UnityEngine.SceneManagement;

public class SceneSwitcher : MonoBehaviour
{
    [Header("场景切换")]
    [Tooltip("要进入的场景名称")]
    public string targetSceneName;
    public string playerTag = "Player";

    private bool isSwitching;

    private void OnTriggerEnter(Collider other)
    {
        if (isSwitching) return;
        var round = GameRoundManager.Instance;
        bool inGame = round && round.gameObject.scene == gameObject.scene;
        if (inGame && (!round.isGameComplete || SnowMenu.BlocksGameplay)) return;
        if (!other.CompareTag(playerTag))
        {
            var player = other.GetComponentInParent<PlayerHealth>();
            if (!player || !player.CompareTag(playerTag)) return;
        }
        isSwitching = true;
        StartCoroutine(SwitchSceneRoutine(inGame));
    }

    private IEnumerator SwitchSceneRoutine(bool inGame)
    {
        // 等本次物理回调结束，不依赖相机渲染或 Game 视图是否可见。
        yield return null;
        if (inGame)
        {
            SnowMenu.Get().Load(targetSceneName);
            yield break;
        }

        Time.timeScale = 1f;
        SceneManager.LoadScene(targetSceneName);
    }
}
