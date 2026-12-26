using UnityEngine;
using System.Collections.Generic;

/// <summary>交替的浅脚印。共享一个网格和粒子系统，避免为每个足迹生成物体或贴花相机。</summary>
internal static class SnowTracks
{
    public static Mesh Build()
    {
        var vertices = new List<Vector3>();
        var colors = new List<Color32>();
        var uv = new List<Vector2>();
        var indices = new List<int>();
        void Point(Vector3 point, Color32 color)
        {
            vertices.Add(point);
            colors.Add(color);
            uv.Add(new Vector2(0.5f, 0.5f));
        }
        void Stamp(float center, float width, float length)
        {
            const int segments = 14;
            int root = vertices.Count;
            Point(new Vector3(0f, 0f, center), new Color32(81, 117, 151, 136));
            for (int ring = 0; ring < 3; ++ring)
            {
                float scale = ring == 0 ? 0.71f : ring == 1 ? 0.88f : 1f;
                for (int i = 0; i < segments; ++i)
                {
                    float angle = i * 2f * Mathf.PI / segments;
                    float z = Mathf.Sin(angle);
                    var color = ring == 0 ? new Color32(106, 143, 174, 94) :
                        ring == 1 ? new Color32(226, 244, 252, 132) : new Color32(242, 248, 255, 0);
                    Point(new Vector3(width * Mathf.Cos(angle) * scale * (1f + z * 0.09f), 0f,
                        center + length * z * scale), color);
                    int a = root + 1 + ring * segments + i;
                    int b = root + 1 + ring * segments + (i + 1) % segments;
                    if (ring == 0) indices.AddRange(new[] {root, b, a});
                    else indices.AddRange(new[] {a - segments, b, a, a - segments, b - segments, b});
                }
            }
        }
        Stamp(0.057f, 0.074f, 0.106f);
        Stamp(-0.093f, 0.064f, 0.061f);
        var mesh = new Mesh { name = "积雪脚印" };
        mesh.SetVertices(vertices);
        mesh.SetColors(colors);
        mesh.SetUVs(0, uv);
        mesh.SetTriangles(indices, 0);
        mesh.RecalculateNormals();
        return mesh;
    }
}
