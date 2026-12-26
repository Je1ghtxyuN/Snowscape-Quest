using System.Collections.Generic;
using UnityEngine;
using static UnityEngine.Mathf;
using V = UnityEngine.Vector3;

namespace Snowscape.Models.Editor
{
    // Separate from the actor's FBX. The projectile keeps its existing local radius of .5.
    internal sealed class PackedSnowball
    {
        private const float Tau = 2 * PI;
        private readonly int seed;
        private readonly List<V> points = new List<V>();
        private readonly List<Vector2> uv = new List<Vector2>();
        private readonly List<int> indices = new List<int>();
        private readonly List<(int first, int last)> seams = new List<(int, int)>();
        private static readonly Rect Snow = new Rect(.01f, .51f, .98f, .48f);

        public PackedSnowball(int seed) => this.seed = seed;
        public Mesh Build()
        {
            Snowball();
            var mesh = new Mesh { name = "Snowball" };
            mesh.SetVertices(points);
            mesh.SetUVs(0, uv);
            mesh.SetTriangles(indices, 0);
            mesh.RecalculateNormals();
            var normals = mesh.normals;
            foreach (var (a,b) in seams)
                normals[a] = normals[b] = (normals[a] + normals[b]).normalized;
            mesh.normals = normals;
            mesh.RecalculateTangents();
            return mesh;
        }

        private void Lathe(int cols, int rows, System.Func<float,float,V> sample)
        {
            int first = points.Count;
            for (int row = 0; row <= rows; row++)
            {
                float t = row / (float)rows;
                seams.Add((points.Count, points.Count + cols));
                for (int col = 0; col <= cols; col++)
                {
                    float u = col / (float)cols;
                    int d = points.Count;
                    V p = sample(Tau * (u - .5f), t);
                    points.Add(p * .001f);
                    uv.Add(new Vector2(Snow.x + Snow.width*u, Snow.y + Snow.height*t));
                    if (col == 0 || row == 0) continue;
                    int a = d - cols - 2;
                    indices.Add(a); indices.Add(a+1); indices.Add(d);
                    indices.Add(a); indices.Add(d); indices.Add(d-1);
                }
            }
            Seal(first, cols, false);
            Seal(first + rows*(cols+1), cols, true);
        }

        private void Seal(int ring, int cols, bool top)
        {
            V center = V.zero;
            for (int i = ring; i < ring+cols; i++) center += points[i];
            int hub = points.Count;
            points.Add(center / cols);
            uv.Add(Snow.center);
            for (int i = ring; i < ring+cols; i++)
            {
                indices.Add(hub);
                indices.Add(top ? i : i+1);
                indices.Add(top ? i+1 : i);
            }
        }

        // Continuous low-frequency dents, plus smaller clumps that only affect the near silhouette.
        private float Crust(V p)
        {
            float a = seed + p.x * 4.4f + p.y * 3;
            return .53f * Sin(a) * Cos(p.z*5 - p.y*2) + .3f * Cos(p.x*9 + p.z*7) * Sin(p.y*11 + seed)
                + (.17f * Sin(a*4 + p.z*17) * Cos(p.y*22 - p.x*8));
        }

        private void Lump(V center, V radii, int n, float roughness)
        {
            Lathe(n, Max(3,n/2), (a,t) =>
            {
                float b = (t - .5f) * (PI - .012f);
                V dir = new V(Sin(a)*Cos(b), Sin(b), Cos(a)*Cos(b));
                V p = V.Scale(dir, radii) * (1 + roughness * Crust(dir + center*.15f));
                return center + p;
            });
        }

        // Palm compression on one side, a broad thumbprint opposite three shallower
        // fingertip dents, and scattered crumbs breaking the silhouette at hand distance.
        private void Snowball()
        {
            V Shape(V dir)
            {
                float Thumb(float x, float y, float z) =>
                    Exp(-18 * (dir - new V(x,y,z).normalized).sqrMagnitude);
                float r = 501 + 35 * Crust(dir) + 9 * Sin(dir.z * 8 + dir.y * 3);
                r -= 32 * Thumb(.92f,.17f,.4f) + 22 * Thumb(-1,.51f,.09f)
                   + 30 * Thumb(-1,.04f,.35f) + 25 * Thumb(-1,-.43f,.29f);
                V p = r * dir;
                p.y += 44 * Pow(Max(0,-dir.y),8);
                return p;
            }

            Lathe(32, 18, (a,t) =>
            {
                float b = (t - .5f) * (PI - .002f);
                return Shape(new V(Sin(a)*Cos(b), Sin(b), Cos(a)*Cos(b)));
            });
            for (int i = 0; i < 15; i++)
            {
                float a = 2.39996f*i;
                float y = (i - 7)*.125f;
                float w = Sqrt(1 - y*y);
                V dir = new V(w*Sin(a), y, w*Cos(a));
                float r = 19 + 6*Sin(i*3.63f);
                Lump(Shape(dir) - dir*6, new V(r,.89f*r,1.04f*r), 5, .24f);
            }
        }

    }
}
