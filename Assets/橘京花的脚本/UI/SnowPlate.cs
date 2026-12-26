using System;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

/// <summary>弹窗与按钮共用的冰面。按压仅改变绘制范围，手柄射线命中区域始终不动。</summary>
[RequireComponent(typeof(CanvasRenderer))]
public sealed class SnowPlate : MaskableGraphic, IPointerEnterHandler, IPointerExitHandler,
    IPointerDownHandler, IPointerUpHandler, IPointerClickHandler
{
    public Action hover;
    public Action activate;
    private int? pressed, released;
    private float highlight, depth;
    private static readonly Color Rest = new Color32(40, 65, 84, 255);
    private static readonly Color Selected = new Color32(54, 105, 133, 255);
    private static readonly Color Edge = new Color32(96, 132, 155, 255);
    private static readonly Color Pressed = new Color32(73, 133, 162, 255);

    internal bool Held => pressed.HasValue;

    internal void Animate(bool focused, float dt)
    {
        float next = Mathf.MoveTowards(highlight, focused ? 1f : 0f, dt / .1f);
        float push = Mathf.MoveTowards(depth, Held ? 1f : 0f, dt / (Held ? .065f : .125f));
        if (next == highlight && depth == push) return;
        highlight = next;
        depth = push;
        SetVerticesDirty();
    }

    public void OnPointerEnter(PointerEventData data) => hover?.Invoke();

    public void OnPointerExit(PointerEventData data)
    {
        if (pressed == data.pointerId) pressed = null;
    }

    public void OnPointerDown(PointerEventData data)
    {
        if (data.button != PointerEventData.InputButton.Left || !SnowMenu.CanPress || activate == null) return;
        hover?.Invoke();
        pressed = data.pointerId;
        released = null;
    }

    public void OnPointerUp(PointerEventData data)
    {
        if (pressed != data.pointerId) return;
        released = pressed;
        pressed = null;
    }

    public void OnPointerClick(PointerEventData data)
    {
        if (data.button != PointerEventData.InputButton.Left || released != data.pointerId) return;
        released = null;
        if (raycastTarget && SnowMenu.CanPress) activate?.Invoke();
    }

    protected override void OnDisable()
    {
        pressed = released = null;
        base.OnDisable();
    }

    protected override void OnPopulateMesh(VertexHelper mesh)
    {
        mesh.Clear();
        float x = rectTransform.rect.width * .5f;
        float y = rectTransform.rect.height * .5f;
        if (activate == null)
        {
            Frame(mesh, x, y, 18, new Color32(133, 167, 189, 255), SnowMenu.Ice);
            Frame(mesh, x - 2, y - 2, 17, new Color32(16, 33, 50, 255), new Color32(30, 53, 72, 255));
            return;
        }

        float light = Mathf.SmoothStep(0f, 1f, highlight);
        float push = Mathf.SmoothStep(0f, 1f, depth);
        x -= 5f * push;
        y -= 3f * push;
        Color rim = Color.Lerp(Edge, SnowMenu.Ice, light);
        Color fill = Color.Lerp(Color.Lerp(Rest, Selected, light), Pressed, push);
        float stroke = 2f + 2f * light;
        Frame(mesh, x, y, 10, rim, rim);
        Frame(mesh, x - stroke, y - stroke, 9, fill, fill);
    }

    private static void Frame(VertexHelper m, float x, float y, float cut, Color bottom, Color top)
    {
        int start = m.currentVertCount;
        m.AddVert(new Vector3(-x + cut, y), top, Vector2.zero);
        m.AddVert(new Vector3(x - cut, y), top, Vector2.zero);
        m.AddVert(new Vector3(x, y - cut), top, Vector2.zero);
        m.AddVert(new Vector3(x, -y + cut), bottom, Vector2.zero);
        m.AddVert(new Vector3(x - cut, -y), bottom, Vector2.zero);
        m.AddVert(new Vector3(-x + cut, -y), bottom, Vector2.zero);
        m.AddVert(new Vector3(-x, -y + cut), bottom, Vector2.zero);
        m.AddVert(new Vector3(-x, y - cut), top, Vector2.zero);
        for (int i = 1; i < 7; i++) m.AddTriangle(start, start + i, start + i + 1);
    }
}
