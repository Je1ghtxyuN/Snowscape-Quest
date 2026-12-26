using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using UnityEngine.TextCore.LowLevel;
using UnityEngine.UI;
using UnityEngine.XR.Interaction.Toolkit.Locomotion;
using UnityEngine.XR.Interaction.Toolkit.Locomotion.Movement;
using UnityEngine.XR.Interaction.Toolkit.Locomotion.Turning;
using UnityEngine.XR.Interaction.Toolkit.UI;
using UnityEngine.XR.Interaction.Toolkit.Samples.StarterAssets;

/// <summary>每个场景共享一个世界空间菜单。只有最初暂停的一层可以恢复时钟。</summary>
public sealed class SnowMenu : MonoBehaviour
{
    public enum Screen { None, Home, Difficulty, Guide, Pause, Upgrade, Result, Confirm }
    private static SnowMenu instance;
    public static bool BlocksGameplay => instance && (instance.Page != Screen.None || instance.outgoing);
    public bool Ready => Page != Screen.None && !loading && entry && entry.blocksRaycasts && Time.unscaledTime >= readyAt;
    internal static bool CanPress => instance && instance.Ready && !instance.HoldingButton();
    internal static Screen Current => instance ? instance.Page : Screen.None;
    public Screen Page { get; private set; }
    internal Transform Content => board.transform;
    public Action Back { get; set; }
    internal Action PauseRequested { get; set; }
    internal InputAction PauseAction { get; set; }

    public static readonly Color Ice = new Color32(196, 230, 246, 255);
    private const float EnterDuration = .25f;
    private const float ExitDuration = .125f;
    private CanvasGroup entry, outgoing;
    private float openedAt, retiredAt, retiredAlpha;
    private bool switching;
    private LazyFollow follow;
    private AudioSource sounds;
    private SnowMenuSounds clips;
    private readonly List<ControllerInputActionManager> teleportHands = new List<ControllerInputActionManager>();
    private readonly List<SnowPlate> buttons = new List<SnowPlate>();
    private readonly List<LocomotionProvider> suspended = new List<LocomotionProvider>();
    private TMP_FontAsset font, runtimeFont;
    private Canvas canvas;
    private SnowPlate board;
    private int focus;
    private float readyAt;
    private bool paused, loading, stickHeld, adjustingHeight;
    private float originalScale, offScreenTime;
    private InputAction stick, submit, cancel;

    public static SnowMenu Get(TMP_FontAsset preferred = null)
    {
        if (!instance) instance = new GameObject("雪境菜单", typeof(RectTransform)).AddComponent<SnowMenu>();
        if (!instance.font && preferred)
        {
            // 直接从场景所引用的 TTF 创建运行时字库。原 SDF 的单张图集接近满载，
            // 也不应因游戏过程中显示的新字而写回项目资源。
            if (preferred.sourceFontFile)
            {
                instance.runtimeFont = TMP_FontAsset.CreateFontAsset(preferred.sourceFontFile,
                    64, 7, GlyphRenderMode.SDFAA, 2048, 2048, AtlasPopulationMode.Dynamic, true);
            }
            instance.font = instance.runtimeFont ? instance.runtimeFont : preferred;
        }
        return instance;
    }

    private void Awake()
    {
        canvas = CreateCanvas(gameObject, 100);
        clips = Resources.Load<SnowMenuSounds>("SnowMenuSounds");
        sounds = gameObject.AddComponent<AudioSource>();
        sounds.playOnAwake = false;
        sounds.ignoreListenerPause = true;
        // 与原 XR 模板相同的 LazyFollow。面板锚定在世界坐标，仅调整朝向。
        follow = gameObject.AddComponent<LazyFollow>();
        follow.enabled = false;
        follow.positionFollowMode = LazyFollow.PositionFollowMode.None;
        follow.rotationFollowMode = LazyFollow.RotationFollowMode.LookAtWithWorldUp;
        follow.targetOffset = Vector3.zero;
        follow.movementSpeed = 6f;
        follow.movementSpeedVariancePercentage = .25f;
        follow.minAngleAllowed = .1f;
        follow.maxAngleAllowed = 5f;
        follow.timeUntilThresholdReachesMaxAngle = 3f;
        var events = EventSystem.current;
        if (!events) events = FindObjectOfType<EventSystem>();
        if (!events) events = new GameObject("EventSystem").AddComponent<EventSystem>();
        if (!events.TryGetComponent(out XRUIInputModule xr)) xr = events.gameObject.AddComponent<XRUIInputModule>();
        xr.enableXRInput = true;
        xr.enableMouseInput = true;
        xr.enabled = true;
        gameObject.AddComponent<TrackedDeviceGraphicRaycaster>().checkFor3DOcclusion = false;
        gameObject.AddComponent<GraphicRaycaster>();

        stick = new InputAction("Menu axis", InputActionType.Value, "<XRController>{LeftHand}/thumbstick");
        submit = new InputAction("Menu confirm", InputActionType.Button, "<XRController>{RightHand}/primaryButton");
        submit.AddBinding("<Keyboard>/enter");
        submit.AddBinding("<Keyboard>/numpadEnter");
        cancel = new InputAction("Menu back", InputActionType.Button, "<Keyboard>/escape");
        cancel.AddBinding("<XRController>{LeftHand}/menuButton");
        stick.Enable();
        submit.Enable();
        cancel.Enable();
    }

    internal static Canvas CreateCanvas(GameObject root, int order)
    {
        root.layer = 5;
        var result = root.AddComponent<Canvas>();
        result.renderMode = RenderMode.WorldSpace;
        result.worldCamera = Camera.main;
        result.sortingOrder = order;
        result.additionalShaderChannels |= AdditionalCanvasShaderChannels.TexCoord1 |
            AdditionalCanvasShaderChannels.TexCoord2 | AdditionalCanvasShaderChannels.Normal | AdditionalCanvasShaderChannels.Tangent;
        ((RectTransform)root.transform).sizeDelta = new Vector2(1120, 640);
        return result;
    }

    internal static T Element<T>(Transform parent, string name, float x, float y, float w, float h) where T : Graphic
    {
        var obj = new GameObject(name, typeof(RectTransform), typeof(CanvasRenderer)) { layer = 5 };
        var rect = (RectTransform)obj.transform;
        rect.SetParent(parent, false);
        rect.sizeDelta = new Vector2(w, h);
        rect.anchoredPosition = new Vector2(x, y);
        var graphic = obj.AddComponent<T>();
        graphic.raycastTarget = false;
        return graphic;
    }

    internal TextMeshProUGUI Label(Transform parent, string text, float x, float y, float width, float height,
        float size, Color tint, bool wrap = false)
    {
        var label = Element<TextMeshProUGUI>(parent, "文字", x, y, width, height);
        if (font) label.font = font;
        label.alignment = TextAlignmentOptions.Center;
        label.fontSize = label.fontSizeMax = size;
        label.fontSizeMin = size * .77f;
        label.enableAutoSizing = true;
        label.enableWordWrapping = wrap;
        label.color = tint;
        label.text = text;
        return label;
    }

    public void Open(Screen page, string title, string caption = null, Action back = null, bool pause = false,
        float height = 500f, float width = 1040f)
    {
        bool place = Page == Screen.None;
        // 单按钮教程保留移动练习。多选菜单暂借摇杆，不改变头部和手柄追踪。
        if (page != Screen.Guide && (place || Page == Screen.Guide) && Camera.main)
        {
            var rig = Camera.main.transform.root;
            // 禁用传送模式切换，避免右摇杆上推时 NearFarInteractor 被替换成传送射线。
            foreach (var hand in rig.GetComponentsInChildren<ControllerInputActionManager>())
            {
                if (!hand.enabled || hand.smoothMotionEnabled) continue;
                teleportHands.Add(hand);
                hand.smoothMotionEnabled = true;
            }
            foreach (var provider in rig.GetComponentsInChildren<LocomotionProvider>())
            {
                if (!provider.enabled || !(provider is ContinuousMoveProvider || provider is SnapTurnProvider ||
                    provider is ContinuousTurnProvider)) continue;
                suspended.Add(provider);
                provider.enabled = false;
            }
        }
        RetireBoard();
        Page = page;
        Back = back;
        if (pause && !paused)
        {
            paused = true;
            originalScale = Time.timeScale;
            Time.timeScale = 0f;
        }
        board = Element<SnowPlate>(transform, title, 0, 0, width, height);
        entry = board.gameObject.AddComponent<CanvasGroup>();
        entry.alpha = 0f;
        entry.blocksRaycasts = false;
        board.raycastTarget = true;
        switching = outgoing;
        openedAt = Time.unscaledTime;
        float titleY = height * .5f - 83;
        Label(board.transform, title, 0, titleY, 650, 108, page == Screen.Home ? 78 : 61, Color.white);
        if (!string.IsNullOrWhiteSpace(caption))
            Label(board.transform, caption, 0, titleY - 96, 1020, 60, 36, Ice);
        if (place) Recenter();
        readyAt = openedAt + EnterDuration;
        stickHeld = true;
    }

    public SnowPlate Button(string title, float x, float y, float width, float height, Action onClick, int size = 42)
    {
        int index = buttons.Count;
        var item = Element<SnowPlate>(board.transform, title, x, y, width, height);
        item.raycastTarget = true;
        item.hover = () => { if (CanPress && item.raycastTarget) Focus(index); };
        item.activate = () =>
        {
            if (!CanPress || !item.raycastTarget) return;
            readyAt = Time.unscaledTime + ExitDuration;
            if (clips && clips.click) sounds.PlayOneShot(clips.click, .48f);
            onClick();
        };
        if (!string.IsNullOrEmpty(title)) Label(item.transform, title, 0, 0, width - 24, height - 8, size, Color.white);
        buttons.Add(item);
        return item;
    }

    public TextMeshProUGUI Note(string text, float y, float size = 36) =>
        Label(board.transform, text, 0, y, 1040, 76, size, Ice);

    private void Focus(int index)
    {
        if (focus == index || index >= buttons.Count) return;
        focus = index;
        if (clips && clips.hover) sounds.PlayOneShot(clips.hover, .28f);
    }

    private bool HoldingButton()
    {
        foreach (var button in buttons)
            if (button.Held) return true;
        return false;
    }

    private void MoveFocus(Vector2 direction)
    {
        Vector2 origin = buttons[focus].rectTransform.anchoredPosition;
        int best = focus;
        float score = float.NegativeInfinity;
        for (int i = 0; i < buttons.Count; i++)
        {
            Vector2 offset = buttons[i].rectTransform.anchoredPosition - origin;
            float projection = Vector2.Dot(direction, offset);
            if (projection <= 0) continue;
            float weight = projection / offset.sqrMagnitude;
            if (weight <= score) continue;
            best = i;
            score = weight;
        }
        if (best != focus) Focus(best);
    }

    private void Update()
    {
        if (loading || (Page == Screen.None ? outgoing != null : !Ready || HoldingButton())) return;
        if (cancel.WasPressedThisFrame() || (PauseAction != null && PauseAction.WasPressedThisFrame()))
        {
            if (Page == Screen.None || Page == Screen.Guide) PauseRequested?.Invoke();
            else if (Back != null) Back();
            else Recenter();
            return;
        }
        if (Page == Screen.None) return;
        var axis = stick.ReadValue<Vector2>();
        Vector2 direction = Vector2.zero;
        if (axis.sqrMagnitude < .1f) stickHeld = false;
        if (!stickHeld && axis.sqrMagnitude > .45f)
        {
            stickHeld = true;
            direction = Math.Abs(axis.x) > Math.Abs(axis.y) ? Vector2.right * Math.Sign(axis.x) : Vector2.up * Math.Sign(axis.y);
        }
        var keys = Keyboard.current;
        if (keys != null)
        {
            if (keys.leftArrowKey.wasPressedThisFrame) direction = Vector2.left;
            if (keys.rightArrowKey.wasPressedThisFrame) direction = Vector2.right;
            if (keys.upArrowKey.wasPressedThisFrame) direction = Vector2.up;
            if (keys.downArrowKey.wasPressedThisFrame) direction = Vector2.down;
        }
        if (buttons.Count == 0) return;
        if (direction != Vector2.zero) MoveFocus(direction);
        if (submit.WasPressedThisFrame()) buttons[focus].activate();
    }

    // 在首次定位、玩家离开舒适区域或长时间转身时重新放置，避免菜单紧追头部。
    private void LateUpdate()
    {
        UpdateTransition();
        if (Page == Screen.None) return;
        bool held = HoldingButton();
        for (int i = 0; i < buttons.Count; i++)
            buttons[i].Animate(i == focus, Time.unscaledDeltaTime);
        follow.rotationFollowMode = held ? LazyFollow.RotationFollowMode.None : LazyFollow.RotationFollowMode.LookAtWithWorldUp;
        if (held) return;
        if (!canvas.worldCamera) { Recenter(); return; }
        Transform head = canvas.worldCamera.transform;
        var delta = transform.position - head.position;
        // XR 初次定位和坐站切换会修正相机高度。小幅头动不跟随，按压期间不移动。
        float distance = Vector3.ProjectOnPlane(delta, Vector3.up).magnitude;
        float heightError = delta.y + distance * .08f;
        if (Mathf.Abs(heightError) > .18f) adjustingHeight = true;
        if (adjustingHeight)
        {
            float t = 1f - Mathf.Exp(-13f * Time.unscaledDeltaTime);
            transform.position -= Vector3.up * (heightError * t);
            adjustingHeight = Mathf.Abs(heightError) > .005f;
        }
        if (delta.sqrMagnitude < .64f || delta.sqrMagnitude > 10f ||
            Vector3.Angle(head.forward, delta) > 62f)
        {
            offScreenTime += Time.unscaledDeltaTime;
            if (offScreenTime > .85f) Recenter();
        }
        else offScreenTime = 0f;
    }

    private void Recenter()
    {
        var camera = Camera.main;
        if (!camera) return;
        canvas.worldCamera = camera;
        var head = camera.transform;
        var forward = Vector3.ProjectOnPlane(head.forward, Vector3.up).normalized;
        if (forward.sqrMagnitude < .01f) forward = Vector3.forward;
        Vector3 best = forward;
        float distance = 0f;
        // 从眼睛向面板边角测量可用深度。等宽盒体会在起点撞到玩家或身旁的墙。
        foreach (float yaw in new[] { 0f, 12f, -12f, 28f, -28f })
        {
            Vector3 dir = Quaternion.AngleAxis(yaw, Vector3.up) * forward;
            Vector3 right = Vector3.Cross(Vector3.up, dir);
            float free = 2f;
            for (int x = -1; x <= 1; x++)
            for (int y = -1; y <= 1; y++)
            {
                Vector3 ray = dir + .47f * x * right + (.28f * y - .08f) * Vector3.up;
                if (!Physics.Raycast(head.position, ray, out var hit, free * ray.magnitude + .1f,
                        Physics.DefaultRaycastLayers & ~(1 << 5) & ~(1 << 7), QueryTriggerInteraction.Ignore)) continue;
                if (hit.transform.root == head.root || hit.collider.GetComponentInParent<PetController>()) continue;
                free = Mathf.Min(free, Vector3.Dot(hit.point - head.position, dir) - .08f);
            }
            if (free > distance) { best = dir; distance = free; }
            if (distance > 1.1f) break;
        }
        distance = Mathf.Clamp(distance, 1f, 2f);
        follow.enabled = false;
        transform.SetPositionAndRotation(head.position + distance * (best - Vector3.up * .08f), Quaternion.LookRotation(best));
        transform.localScale = Vector3.one * (.00083f * distance);
        follow.target = head;
        follow.enabled = true;
        adjustingHeight = false;
        offScreenTime = 0f;
    }

    public void Confirm(string question, Action accept, Action returnTo)
    {
        Open(Screen.Confirm, question, paused ? "本局进度将不会保留" : null, returnTo,
            height: paused ? 438 : 350);
        float y = paused ? -90 : -48;
        Button("取消", -218, y, 392, 122, returnTo);
        Button("确定", 218, y, 392, 122, accept);
    }

    public void Load(string scene)
    {
        if (loading) return;
        if (!Application.CanStreamedLevelBeLoaded(scene))
        {
            Debug.LogError($"场景未加入构建列表：{scene}");
            return;
        }
        loading = true;
        paused = false;
        Time.timeScale = 1f;
        SceneManager.LoadScene(scene);
    }

    private void RetireBoard()
    {
        if (entry)
        {
            if (outgoing) Destroy(outgoing.gameObject);
            entry.blocksRaycasts = false;
            board.raycastTarget = false;
            foreach (var button in buttons) button.raycastTarget = false;
            outgoing = entry;
            retiredAlpha = entry.alpha;
            retiredAt = Time.unscaledTime;
            board = null;
            entry = null;
        }
        focus = 0;
        buttons.Clear();
        Back = null;
    }

    private void UpdateTransition()
    {
        // 旧页从第一帧起不再参与射线检测。暂停时也要完整执行淡入、淡出和输入恢复。
        float now = Time.unscaledTime;
        if (outgoing)
        {
            float t = Mathf.SmoothStep(0f, 1f, (now - retiredAt) / ExitDuration);
            outgoing.alpha = retiredAlpha * (1f - t);
            outgoing.transform.localScale = Vector3.one * (1f - .03f * t);
            if (t >= 1f)
            {
                outgoing.gameObject.SetActive(false);
                Destroy(outgoing.gameObject);
                outgoing = null;
                if (Page == Screen.None) Resume();
            }
        }
        if (!entry || entry.blocksRaycasts) return;
        float delay = switching ? .085f : 0f;
        float progress = Mathf.SmoothStep(0f, 1f, (now - openedAt - delay) / (EnterDuration - delay));
        entry.alpha = progress;
        entry.transform.localScale = Vector3.one * Mathf.Lerp(.955f, 1f, progress);
        if (progress >= 1f) entry.blocksRaycasts = true;
    }

    public void Close()
    {
        if (Page == Screen.None) return;
        RetireBoard();
        Page = Screen.None;
        follow.enabled = false;
    }

    private void Resume()
    {
        RestoreLocomotion();
        if (paused) Time.timeScale = originalScale;
        paused = false;
    }

    private void RestoreLocomotion()
    {
        foreach (var hand in teleportHands)
            if (hand) hand.smoothMotionEnabled = false;
        teleportHands.Clear();
        foreach (var provider in suspended)
            if (provider) provider.enabled = true;
        suspended.Clear();
    }

    private void OnDestroy()
    {
        stick?.Dispose();
        submit?.Dispose();
        cancel?.Dispose();
        if (runtimeFont)
        {
            foreach (var atlas in runtimeFont.atlasTextures)
                if (atlas) Destroy(atlas);
            Destroy(runtimeFont.material);
            Destroy(runtimeFont);
        }
        if (!loading) RestoreLocomotion();
        if (paused) Time.timeScale = originalScale;
        if (instance == this) instance = null;
    }
}
