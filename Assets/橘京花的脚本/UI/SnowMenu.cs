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

/// <summary>每个场景共享一个世界空间菜单。只有最初暂停的一层可以恢复时钟。</summary>
public sealed class SnowMenu : MonoBehaviour
{
    public enum Screen { None, Home, Difficulty, Guide, Pause, Upgrade, Result, Confirm }
    private static SnowMenu instance;
    public static bool BlocksGameplay => instance && (instance.Page != Screen.None || Time.unscaledTime < instance.readyAt);
    internal static bool CanInteract => instance && instance.Page != Screen.None && Time.unscaledTime >= instance.readyAt;
    internal static Screen Current => instance ? instance.Page : Screen.None;
    public Screen Page { get; private set; }
    internal Transform Content => board.transform;
    public Action Back { get; set; }
    internal Action PauseRequested { get; set; }
    internal InputAction PauseAction { get; set; }

    public static readonly Color Ink = new Color32(11, 33, 58, 255);
    public static readonly Color Ice = new Color32(180, 232, 242, 255);
    public static readonly Color Gold = new Color32(255, 216, 137, 255);
    private static readonly Color Rest = new Color32(24, 61, 87, 255);
    private static readonly Color Selected = new Color32(31, 98, 126, 255);
    private static readonly Color Edge = new Color32(76, 134, 160, 255);
    private readonly List<SnowPlate> buttons = new List<SnowPlate>();
    private readonly List<LocomotionProvider> suspended = new List<LocomotionProvider>();
    private TMP_FontAsset font, runtimeFont;
    private Canvas canvas;
    private SnowPlate board;
    private int focus;
    private float readyAt;
    private bool paused, loading, stickHeld;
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

    public void Open(Screen page, string title, string caption, Action back = null, bool pause = false)
    {
        bool place = Page == Screen.None;
        // 单按钮教程保留移动练习。多选菜单暂借摇杆，不改变头部和手柄追踪。
        if (page != Screen.Guide && (place || Page == Screen.Guide) && Camera.main)
        {
            foreach (var provider in Camera.main.transform.root.GetComponentsInChildren<LocomotionProvider>())
            {
                if (!provider.enabled || !(provider is ContinuousMoveProvider || provider is SnapTurnProvider ||
                    provider is ContinuousTurnProvider)) continue;
                suspended.Add(provider);
                provider.enabled = false;
            }
        }
        ClearBoard();
        Page = page;
        Back = back;
        if (pause && !paused)
        {
            paused = true;
            originalScale = Time.timeScale;
            Time.timeScale = 0f;
        }
        board = Element<SnowPlate>(transform, title, 0, 0, 1120, 640);
        board.landscape = true;
        board.color = Ink;
        board.edge = Ice;
        Label(board.transform, title, 0, 237, 650, 108, page == Screen.Home ? 78 : 61, Color.white);
        Label(board.transform, caption, 0, 127, 1020, 60, 36, Ice);
        Label(board.transform, "射线指向并扣扳机    /    左摇杆选择，按 A 确认", 0, -266, 1050, 46, 29, Ice);
        if (place) Recenter();
        readyAt = Time.unscaledTime + .34f;
        stickHeld = true;
    }

    public SnowPlate Button(string title, float x, float y, float width, float height, Action onClick, int size = 42)
    {
        int index = buttons.Count;
        var item = Element<SnowPlate>(board.transform, title, x, y, width, height);
        item.raycastTarget = true;
        item.edge = index == 0 ? Gold : Edge;
        item.color = index == 0 ? Selected : Rest;
        item.hover = () => Focus(index);
        item.activate = () =>
        {
            if (!CanInteract || loading) return;
            readyAt = Time.unscaledTime + .28f;
            onClick();
        };
        if (!string.IsNullOrEmpty(title)) Label(item.transform, title, 0, 0, width - 24, height - 8, size, Color.white);
        buttons.Add(item);
        return item;
    }

    public TextMeshProUGUI Note(string text, float y, float size = 36) =>
        Label(board.transform, text, 0, y, 1040, 76, size, Gold);

    private void Focus(int index)
    {
        if (focus == index || index >= buttons.Count) return;
        buttons[focus].edge = Edge;
        buttons[focus].color = Rest;
        focus = index;
        buttons[focus].edge = Gold;
        buttons[focus].color = Selected;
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
        if (loading || Time.unscaledTime < readyAt) return;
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
        if (Page == Screen.None) return;
        if (!canvas.worldCamera) { Recenter(); return; }
        Transform head = canvas.worldCamera.transform;
        var delta = transform.position - head.position;
        if (delta.sqrMagnitude < .64f || delta.sqrMagnitude > 10f || Mathf.Abs(delta.y) > .68f ||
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
        transform.SetPositionAndRotation(head.position + distance * (best - Vector3.up * .08f), Quaternion.LookRotation(best));
        transform.localScale = Vector3.one * (.00083f * distance);
        offScreenTime = 0f;
    }

    public void Confirm(string question, Action accept, Action returnTo)
    {
        Open(Screen.Confirm, question, paused ? "本局进度将不会保留" : "确认后将关闭游戏", returnTo);
        Button("取消", -218, -42, 392, 122, returnTo);
        Button("确定", 218, -42, 392, 122, accept);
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

    private void ClearBoard()
    {
        if (board)
        {
            board.gameObject.SetActive(false);
            Destroy(board.gameObject);
        }
        focus = 0;
        buttons.Clear();
        Back = null;
    }

    public void Close()
    {
        ClearBoard();
        Page = Screen.None;
        readyAt = Time.unscaledTime + .28f;
        RestoreLocomotion();
        if (paused) Time.timeScale = originalScale;
        paused = false;
    }

    private void RestoreLocomotion()
    {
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
