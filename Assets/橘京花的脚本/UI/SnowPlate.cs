using System;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

/// <summary>单次生成雪山剪影及切角边框，无贴图、粒子或持续动画。</summary>
[RequireComponent(typeof(CanvasRenderer))]
public sealed class SnowPlate : MaskableGraphic, IPointerEnterHandler, IPointerDownHandler, IPointerClickHandler
{
    public bool landscape;
    public bool arrow;
    public Color edge;
    public Action hover;
    public Action activate;
    private int? pressed;

    public void OnPointerEnter(PointerEventData data) => hover?.Invoke();

    public void OnPointerDown(PointerEventData data)
    {
        pressed = SnowMenu.CanInteract ? data.pointerId : (int?)null;
    }

    public void OnPointerClick(PointerEventData data)
    {
        if (data.button != PointerEventData.InputButton.Left || pressed != data.pointerId) return;
        pressed = null;
        activate?.Invoke();
    }

    protected override void OnPopulateMesh(VertexHelper mesh)
    {
        mesh.Clear();
        float x = rectTransform.rect.width / 2f;
        float y = rectTransform.rect.height / 2f;
        if (arrow)
        {
            Triangle(mesh, 0, y, x, -y, 0, -.45f * y, color);
            Triangle(mesh, 0, y, 0, -.45f * y, -x, -y, color);
            return;
        }
        float cut = Mathf.Min(landscape ? 34f : 14f, y * 0.35f);
        Frame(mesh, x, y, cut, edge, edge);
        Frame(mesh, x - 3, y - 3, cut - 2, color, landscape ? new Color32(25, 74, 101, 255) : color);
        if (!landscape) return;

        // 星点位置固定，不影响回合的随机数序列。山脊留出中央标题区域。
        Color ice = new Color32(169, 230, 245, 255);
        for (int i = 0; i < 32; i++)
        {
            float sx = (i * 127 % 1040) - 520;
            float sy = y - 26 - i * 53 % 155;
            if (Mathf.Abs(sx) < 228) continue;
            float r = i % 3 == 0 ? 5f : 2f;
            Triangle(mesh, sx, sy + r, sx + r, sy, sx, sy - r, ice);
            Triangle(mesh, sx, sy + r, sx - r, sy, sx, sy - r, ice);
        }
        for (int side = -1; side <= 1; side += 2)
        {
            float peak = (side < 0 ? 408 : 460) * side;
            float top = y - (side < 0 ? 53 : 79);
            float baseY = y - 162;
            Triangle(mesh, peak, top, 545 * side, baseY, 245 * side, baseY, new Color32(48, 106, 134, 255));
            Triangle(mesh, peak, top, peak - side * 21, baseY, 245 * side, baseY, new Color32(85, 145, 170, 255));
            Triangle(mesh, peak, top, Mathf.Lerp(peak, 545 * side, .34f), Mathf.Lerp(top, baseY, .34f),
                Mathf.Lerp(peak, 245 * side, .41f), Mathf.Lerp(top, baseY, .41f), ice);
            Triangle(mesh, 334 * side, y - 103, 426 * side, baseY, 214 * side, baseY, new Color32(35, 83, 111, 255));
        }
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

    private static void Triangle(VertexHelper m, float ax, float ay, float bx, float by, float cx, float cy, Color tint)
    {
        int i = m.currentVertCount;
        m.AddVert(new Vector3(ax, ay), tint, Vector2.zero);
        m.AddVert(new Vector3(bx, by), tint, Vector2.zero);
        m.AddVert(new Vector3(cx, cy), tint, Vector2.zero);
        m.AddTriangle(i, i + 1, i + 2);
    }
}
