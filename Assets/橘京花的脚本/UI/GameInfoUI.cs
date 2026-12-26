using TMPro;
using UnityEngine;

public class GameInfoUI : MonoBehaviour
{
    [Header("UI设置")]
    [SerializeField] private GameObject uiPrefab;
    [SerializeField] private Vector3 uiOffset = new Vector3(0, .28f, 0);
    [SerializeField] private float uiScale = .001f;

    private Camera vrCamera;
    private GameObject uiInstance;
    private TextMeshProUGUI infoText;
    private string roundText;
    private SnowMenu menu;
    private TextMeshProUGUI countdown;
    private int seconds = -1;

    private void Start()
    {
        var text = uiPrefab ? uiPrefab.GetComponentInChildren<TMP_Text>(true) : null;
        menu = SnowMenu.Get(text ? text.font : null);
        CreateUI();
    }

    private void CreateUI()
    {
        vrCamera = Camera.main;
        if (!vrCamera || !uiPrefab) return;
        uiInstance = Instantiate(uiPrefab, vrCamera.transform.position, Quaternion.identity, vrCamera.transform);
        uiInstance.transform.localScale = Vector3.one * uiScale;
        infoText = uiInstance.GetComponentInChildren<TextMeshProUGUI>(true);
        if (infoText)
        {
            infoText.raycastTarget = false;
            if (roundText != null) infoText.text = roundText;
        }
    }

    private void LateUpdate()
    {
        if (!uiInstance && uiPrefab) CreateUI();
        if (!uiInstance || !vrCamera) return;

        // 复用原场景的相机偏移和预制体排版，弹窗关闭后回到原位。
        bool visible = !SnowMenu.BlocksGameplay;
        if (uiInstance.activeSelf != visible) uiInstance.SetActive(visible);
        if (!visible) return;
        Vector3 offset = vrCamera.transform.TransformVector(uiOffset);
        uiInstance.transform.position = vrCamera.transform.position + offset;
        uiInstance.transform.rotation = Quaternion.LookRotation(offset);
    }

    public void UpdateInfo(string roundStr, int enemiesLeft)
    {
        var game = GameRoundManager.Instance;
        roundText = game && game.isGameComplete
            ? "<color=green>Mission Compelete！\nGo to the gate</color>"
            : $"round: {roundStr}\nenemiesLeft: {enemiesLeft}";
        if (infoText) infoText.text = roundText;
        if (menu && menu.Page == SnowMenu.Screen.Guide) menu.Close();
    }

    private void Update()
    {
        var game = GameRoundManager.Instance;
        if (!game || !menu || !game.IsWaiting || game.IntroSecondsRemaining <= 0f) return;
        if (!SnowMenu.BlocksGameplay) ShowGuide(game);
        if (menu.Page != SnowMenu.Screen.Guide || !countdown) return;
        int remaining = Mathf.CeilToInt(game.IntroSecondsRemaining);
        if (seconds == remaining) return;
        seconds = remaining;
        countdown.text = $"{remaining} 秒后出发";
    }

    private void ShowGuide(GameRoundManager game)
    {
        menu.Open(SnowMenu.Screen.Guide, "抵达雪原", height: 416, width: 790);
        seconds = -1;
        countdown = menu.Note("", 20, 36);
        menu.Button("跳过引导", 0, -101, 490, 102, game.SkipIntro);
    }

    private void OnDestroy()
    {
        if (uiInstance) Destroy(uiInstance);
    }
}
