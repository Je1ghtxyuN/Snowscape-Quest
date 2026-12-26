using TMPro;
using UnityEngine;
using UnityEngine.UI;

public class GameInfoUI : MonoBehaviour
{
    [SerializeField] private GameObject uiPrefab;
    private Transform head;
    private SnowMenu menu;
    private GameObject hud;
    private TextMeshProUGUI wave, target, health, notice, countdown;
    private Image bar;
    private RectTransform arrow;
    private Transform gate;
    private float nextScan, hideNotice;
    private int seconds = -1;
    private string objective;
    private PlayerHealth player;
    private float previousHp = -1f, previousMax;
    private bool protectedPreviously;

    private void Start()
    {
        var text = uiPrefab ? uiPrefab.GetComponentInChildren<TMP_Text>(true) : null;
        menu = SnowMenu.Get(text ? text.font : null);
        player = GetComponent<PlayerHealth>();
        if (Camera.main) CreateHud(Camera.main);
    }

    private void CreateHud(Camera camera)
    {
        head = camera.transform;
        // 固定在视野下缘，所有 HUD 元素均不捕获射线。
        hud = new GameObject("雪境状态", typeof(RectTransform));
        SnowMenu.CreateCanvas(hud, 40);
        var root = hud.transform;
        root.SetParent(head, false);
        root.localScale = Vector3.one * .0011f;
        root.localPosition = new Vector3(0, -.49f, 1.55f);

        var panel = SnowMenu.Element<SnowPlate>(root, "状态栏", 0, 0, 772, 131);
        panel.color = SnowMenu.Ink;
        panel.edge = new Color32(84, 156, 187, 255);
        wave = menu.Label(root, objective ?? "", 0, 26, 735, 57, 41, Color.white);
        health = menu.Label(root, "", -250, -27, 242, 48, 33, SnowMenu.Ice);
        var track = SnowMenu.Element<Image>(root, "生命上限", -22, -27, 196, 15);
        track.color = new Color32(52, 84, 111, 255);
        bar = SnowMenu.Element<Image>(track.transform, "生命", 0, 0, 196, 15);
        bar.rectTransform.anchorMin = bar.rectTransform.anchorMax = bar.rectTransform.pivot = new Vector2(0, .5f);
        var bearing = SnowMenu.Element<SnowPlate>(root, "目标方向", 137, -27, 38, 38);
        bearing.arrow = true;
        bearing.color = SnowMenu.Gold;
        arrow = bearing.rectTransform;
        target = menu.Label(root, "", 267, -27, 207, 48, 33, SnowMenu.Gold);
        var toast = SnowMenu.Element<SnowPlate>(root, "短消息", 0, 122, 540, 75);
        toast.color = SnowMenu.Ink;
        toast.edge = SnowMenu.Gold;
        notice = menu.Label(toast.transform, "", 0, 0, 514, 61, 37, SnowMenu.Gold);
        toast.gameObject.SetActive(false);
        previousHp = -1f;
        RefreshHealth();
    }

    public void UpdateInfo(string roundStr, int enemiesLeft)
    {
        var game = GameRoundManager.Instance;
        objective = game && game.HasEnded ? roundStr : $"{roundStr}      剩余目标  {enemiesLeft}";
        if (wave) wave.text = objective;
        if (SnowMenu.Current == SnowMenu.Screen.Guide) menu.Close();
        nextScan = 0f;
    }

    public void Notify(string text)
    {
        if (!notice) return;
        notice.text = text;
        notice.transform.parent.gameObject.SetActive(true);
        hideNotice = Time.time + 2.2f;
    }

    private void Update()
    {
        var game = GameRoundManager.Instance;
        if (!game || !menu) return;
        if (!hud && Camera.main) CreateHud(Camera.main);
        if (game.IsWaiting && game.IntroSecondsRemaining > 0f)
        {
            if (menu.Page == SnowMenu.Screen.None) ShowGuide(game);
            int remaining = Mathf.CeilToInt(game.IntroSecondsRemaining);
            if (countdown && seconds != remaining)
            {
                seconds = remaining;
                countdown.text = $"{remaining} 秒后出发";
            }
        }
        if (!hud) return;
        bool show = menu.Page == SnowMenu.Screen.None && (game.IsFighting || game.isGameComplete);
        if (hud.activeSelf != show) hud.SetActive(show);
        if (!show) return;
        if (notice.transform.parent.gameObject.activeSelf && Time.time >= hideNotice)
            notice.transform.parent.gameObject.SetActive(false);
        RefreshHealth();
        if (Time.time >= nextScan)
        {
            nextScan = Time.time + .3f;
            UpdateBearing(game);
        }
    }

    private void ShowGuide(GameRoundManager game)
    {
        menu.Open(SnowMenu.Screen.Guide, "抵达雪原", "握住雪球，挥臂时松手投出，击退雪人");
        menu.Note("左摇杆移动    /    左手菜单键暂停", 39, 38);
        seconds = -1;
        countdown = menu.Note("", -51, 34);
        menu.Button("跳过引导", 0, -158, 490, 102, game.SkipIntro);
    }

    private void RefreshHealth()
    {
        if (!player) return;
        float hp = player.CurrentHealth;
        float max = player.MaxHealth;
        bool guard = player.IsProtected;
        if (previousHp == hp && previousMax == max && protectedPreviously == guard) return;
        previousHp = hp;
        previousMax = max;
        protectedPreviously = guard;
        float ratio = Mathf.Clamp01(hp / Mathf.Max(max, 1f));
        health.text = $"{(guard ? "护盾" : "生命")}  {Mathf.CeilToInt(hp)}/{Mathf.CeilToInt(max)}";
        bar.rectTransform.sizeDelta = new Vector2(196 * ratio, 15);
        bar.color = guard ? SnowMenu.Ice : ratio <= .25f ? new Color32(255, 133, 111, 255) : new Color32(91, 226, 202, 255);
        health.color = ratio <= .25f ? bar.color : SnowMenu.Ice;
    }

    private void UpdateBearing(GameRoundManager game)
    {
        Transform goal = null;
        if (game.isGameComplete)
        {
            if (!gate)
            {
                var castle = FindObjectOfType<CastleGate>();
                if (castle) gate = castle.triggerCollider ? castle.triggerCollider.transform : castle.transform;
            }
            goal = gate;
        }
        else if (game.spawner) goal = game.spawner.GetNearestEnemy(head.position);

        Vector3 delta = goal ? Vector3.ProjectOnPlane(goal.position - head.position, Vector3.up) : Vector3.zero;
        float angle = Vector3.SignedAngle(Vector3.ProjectOnPlane(head.forward, Vector3.up), delta, Vector3.up);
        bool guide = goal && (game.isGameComplete ? delta.magnitude > 4f : delta.magnitude > 10f || Mathf.Abs(angle) > 35f);
        arrow.gameObject.SetActive(guide);
        if (guide)
        {
            arrow.localRotation = Quaternion.Euler(0f, 0f, -angle);
            target.text = $"{(game.isGameComplete ? "城门" : "雪人")}  {Mathf.RoundToInt(delta.magnitude)} 米";
        }
        else target.text = $"击败  {game.TotalKills}";
    }

    private void OnDestroy()
    {
        if (hud) Destroy(hud);
    }
}
