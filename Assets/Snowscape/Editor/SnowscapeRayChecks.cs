using System;
using System.Collections;
using System.Linq;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.XR.Interaction.Toolkit.UI;

/// <summary>Play Mode test. Only the controller poses and triggers are synthetic.</summary>
internal static class SnowscapeRayChecks
{
    private sealed class Hand : IUIInteractor
    {
        private readonly float offset;
        internal SnowPlate target;
        internal bool held, sampled;
        internal int downs, ups, clicks;

        internal Hand(float offset) => this.offset = offset;

        public bool TryGetUIModel(out TrackedDeviceModel model) => module.GetTrackedDeviceModel(this, out model);

        public void UpdateUIModel(ref TrackedDeviceModel model)
        {
            var head = camera.transform;
            var origin = head.TransformPoint(offset, -.17f, .24f);
            var direction = target
                ? target.rectTransform.TransformPoint(target.rectTransform.rect.center) - origin
                : head.forward + head.right * Mathf.Sign(offset) * 3f;
            model.position = origin;
            model.orientation = Quaternion.LookRotation(direction, head.up);
            model.raycastPoints.Clear();
            model.raycastPoints.Add(origin);
            model.raycastPoints.Add(origin + direction.normalized * 8f);
            model.interactionType = UIInteractionType.Ray;
            model.select = held;
            sampled = true;
        }

        internal void CheckHover()
        {
            Require(TryGetUIModel(out var model) && model.currentRaycast.module is TrackedDeviceGraphicRaycaster &&
                model.currentRaycast.gameObject == target.gameObject &&
                module.GetCurrentGameObject(model.pointerId) == target.gameObject,
                $"XR pointer {model.pointerId} did not hit and hover {target.name}.");
        }
    }

    private static Camera camera;
    private static XRUIInputModule module;
    private static Hand left, right;
    private static IEnumerator sequence;
    private static float deadline;

    private static void Require(bool condition, string message)
    {
        if (!condition) throw new InvalidOperationException(message);
    }

    private static void Down(GameObject target, PointerEventData data)
    {
        if (module.GetInteractor(data.pointerId) is Hand hand && target == hand.target.gameObject) hand.downs++;
    }

    private static void Up(GameObject target, PointerEventData data)
    {
        if (module.GetInteractor(data.pointerId) is Hand hand) hand.ups++;
    }

    private static void Click(GameObject target, PointerEventData data)
    {
        if (module.GetInteractor(data.pointerId) is Hand hand) hand.clicks++;
    }

    /// <summary>Call once per play frame from the settled home page. Returns on the settled difficulty page.</summary>
    internal static bool Tick()
    {
        if (sequence == null)
        {
            var menu = SnowMenu.Get();
            camera = menu.GetComponent<Canvas>().worldCamera;
            module = EventSystem.current ? EventSystem.current.currentInputModule as XRUIInputModule : null;
            Require(camera && module && module.enableXRInput, "Missing world camera or active XR UI input module.");
            left = new Hand(-.2f);
            right = new Hand(.2f);
            module.RegisterInteractor(left);
            module.RegisterInteractor(right);
            module.pointerDown += Down;
            module.pointerUp += Up;
            module.pointerClick += Click;
            deadline = Time.realtimeSinceStartup + 30f;
            sequence = Exercise(menu);
        }
        else
        {
            Require(Time.realtimeSinceStartup < deadline, "Timed out waiting for XR input or menu transition.");
            // EditorApplication.update can run before the EventSystem has actually consumed our new input.
            if (!left.sampled || !right.sampled) return false;
        }
        left.sampled = right.sampled = false;
        if (sequence.MoveNext()) return false;
        Reset();
        Debug.Log("[Snowscape] PASS XR menu rays: left/right hover, drag off, release, back, simultaneous triggers.");
        return true;
    }

    internal static void Reset()
    {
        if (module)
        {
            module.pointerDown -= Down;
            module.pointerUp -= Up;
            module.pointerClick -= Click;
            module.UnregisterInteractor(left);
            module.UnregisterInteractor(right);
        }
        sequence = null;
        left = right = null;
        module = null;
        camera = null;
    }

    private static IEnumerator Exercise(SnowMenu menu)
    {
        SnowPlate Button(string title) => menu.GetComponentsInChildren<SnowPlate>()
            .Single(p => p.isActiveAndEnabled && p.raycastTarget && p.name == title);

        int submissions = 0;
        Require(menu.Page == SnowMenu.Screen.Home, "XR test must start on Home.");
        var start = Button("开始冒险");
        start.activate += () => submissions++;
        left.target = start;
        yield return null;
        left.CheckHover();
        left.held = true;
        yield return null;
        Require(left.downs == 1 && submissions == 0 && menu.Page == SnowMenu.Screen.Home, "Left press failed.");
        left.target = null;
        yield return null;
        Require(left.TryGetUIModel(out var moved) && module.GetCurrentGameObject(moved.pointerId) != start.gameObject,
            "Held ray did not leave Start.");
        left.held = false;
        yield return null;
        Require(left.ups == 1 && left.clicks == 0 && submissions == 0 && menu.Page == SnowMenu.Screen.Home,
            "Releasing outside Start did not cancel.");

        right.target = start;
        yield return null;
        right.CheckHover();
        right.held = true;
        yield return null;
        Require(right.downs == 1 && submissions == 0 && menu.Page == SnowMenu.Screen.Home, "Right press failed.");
        right.held = false;
        yield return null;
        Require(right.ups == 1 && right.clicks == 1 && submissions == 1 && menu.Page == SnowMenu.Screen.Difficulty,
            "Right release did not open Difficulty exactly once.");

        right.target = null;
        float ready = Time.unscaledTime + .35f;
        while (Time.unscaledTime < ready) yield return null;
        foreach (var name in new[] { "简单", "普通", "困难", "无尽挑战", "返回" })
        {
            left.target = Button(name);
            yield return null;
            left.CheckHover();
        }
        left.held = true;
        yield return null;
        Require(left.downs == 2 && menu.Page == SnowMenu.Screen.Difficulty, "Back activated before release.");
        left.held = false;
        yield return null;
        Require(left.ups == 2 && left.clicks == 1 && menu.Page == SnowMenu.Screen.Home, "Left release did not return.");

        left.target = null;
        ready = Time.unscaledTime + .35f;
        while (Time.unscaledTime < ready) yield return null;
        start = Button("开始冒险");
        start.activate += () => submissions++;
        left.target = right.target = start;
        yield return null;
        left.CheckHover();
        right.CheckHover();
        left.held = right.held = true;
        yield return null;
        Require(left.downs == 3 && right.downs == 2 && submissions == 1 && menu.Page == SnowMenu.Screen.Home,
            "Two independent triggers did not press Start.");
        left.held = right.held = false;
        yield return null;
        left.target = right.target = null;
        ready = Time.unscaledTime + .35f;
        while (Time.unscaledTime < ready) yield return null;
        Require(left.ups == 3 && right.ups == 2 && submissions == 2 && menu.Page == SnowMenu.Screen.Difficulty &&
            Button("普通"), "Simultaneous releases must submit exactly once.");
    }
}
