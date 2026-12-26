using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor.AssetImporters;
using UnityEngine;
using static UnityEngine.Mathf;
using V = UnityEngine.Vector3;

namespace Snowscape.Models.Editor
{
    /// <summary>Build once per import. Each part and LOD is an inspectable, shared Unity mesh.</summary>
    [ScriptedImporter(3, "snowfolk")]
    public sealed class FrostfolkImporter : ScriptedImporter
    {
        [Serializable]
        private class Recipe
        {
            public int seed = 412;
            public int[] snowSegments = {48, 24, 12};
            public int[] branchSegments = {10, 7, 5};
        }

        public override void OnImportAsset(AssetImportContext context)
        {
            string json = File.ReadAllText(context.assetPath);
            var recipe = JsonUtility.FromJson<Recipe>(json);
            // Keep the main object's asset-file name separate from the stable part names.
            var source = new TextAsset(json) { name = Path.GetFileNameWithoutExtension(context.assetPath) };
            context.AddObjectToAsset("Recipe", source);
            context.SetMainObject(source);
            for (int level = 0; level < 3; level++)
            {
                var builder = new Sculpt(level, recipe.seed, Clamp(recipe.snowSegments[level], 10, 80),
                                         Clamp(recipe.branchSegments[level], 5, 12));
                void Store(string part)
                {
                    string key = part + level;
                    var mesh = builder.Finish(key);
                    context.AddObjectToAsset(key, mesh);
                }

                if (level == 0)
                {
                    builder.Snowball();
                    context.AddObjectToAsset("Snowball", builder.Finish("Snowball", false));
                }
                builder.Body();
                Store("Body");
                for (int style = 0; style < 3; style++)
                {
                    builder.Cap(style);
                    Store("Cap" + style + "_");
                }
                for (int style = 0; style < 2; style++)
                {
                    builder.Scarf(style == 0 ? 1 : -1);
                    Store("Wrap" + style + "_");
                }
            }
        }
    }

    // Coordinates in thousandths of baofengxueren local units, +Z faces the player.
    internal sealed class Sculpt
    {
        private const float Tau = 2 * PI;
        private readonly int lod, seed, rings, sides;
        private readonly List<V> points = new List<V>();
        private readonly List<Vector2> uv = new List<Vector2>();
        private readonly List<BoneWeight> weights = new List<BoneWeight>();
        private readonly List<int> indices = new List<int>();
        private readonly List<(int first, int last)> seams = new List<(int, int)>();

        // UV islands have gutters for the lower mip levels of the common atlas.
        private static readonly Rect Snow = new Rect(.01f, .51f, .98f, .48f);
        private static readonly Rect Knit = new Rect(.01f, .01f, .48f, .48f);
        private static readonly Rect Rib = new Rect(.01f, .016f, .48f, .108f);
        private static readonly Rect Bark = new Rect(.51f, .01f, .23f, .48f);
        private static readonly Rect Coal = new Rect(.76f, .01f, .23f, .23f);
        private static readonly Rect Carrot = new Rect(.76f, .26f, .23f, .23f);

        public Sculpt(int level, int seed, int rings, int sides)
        {
            this.lod = level;
            this.seed = seed;
            this.rings = rings;
            this.sides = sides;
        }

        // Bind explicitly to the prefab's rest pose, never to an already sampled animation frame.
        // Order matches SnowmanRig.Joints. The entire lower snowball rolls on joint17.
        private static Matrix4x4[] Bindposes()
        {
            Matrix4x4 Bind(float x, float y, float roll = 0, bool reverse = false) =>
                Matrix4x4.TRS(new V(x,y,0) * .001f,
                    Quaternion.Euler(0,0,roll) * Quaternion.Euler(reverse ? 180 : 0,0,0), V.one).inverse;
            return new[] {
                Bind(0,20), Bind(-.161f,39.7971f,-90), Bind(-.161f,65.8761f,-90),
                Bind(-.161f,88.15f,-90), Bind(-17.7907f,58.2376f,1.7529f),
                Bind(-32.9125f,57.7748f), Bind(-46.9875f,57.7748f),
                Bind(17.7907f,58.2376f,-1.7529f,true), Bind(32.9125f,57.7748f),
                Bind(46.9875f,57.7748f)
            };
        }

        public Mesh Finish(string name, bool rigged = true)
        {
            var mesh = new Mesh { name = name };
            mesh.SetVertices(points);
            mesh.SetUVs(0, uv);
            mesh.SetTriangles(indices, 0);
            if (rigged)
            {
                mesh.bindposes = Bindposes();
                mesh.boneWeights = weights.ToArray();
            }
            mesh.RecalculateNormals();
            var normals = mesh.normals;
            foreach (var (a,b) in seams)
                normals[a] = normals[b] = (normals[a] + normals[b]).normalized;
            mesh.normals = normals;
            mesh.RecalculateTangents();
            points.Clear();
            uv.Clear();
            indices.Clear();
            seams.Clear();
            weights.Clear();
            return mesh;
        }

        private void Lathe(int bone, Rect island, int cols, int rows,
                           Func<float,float,V> sample, bool closeBottom = true, bool closeTop = true)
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
                    uv.Add(new Vector2(island.x + island.width*u, island.y + island.height*t));
                    weights.Add(new BoneWeight { boneIndex0 = bone, weight0 = 1 });
                    if (col == 0 || row == 0) continue;
                    int a = d - cols - 2;
                    indices.Add(a); indices.Add(a+1); indices.Add(d);
                    indices.Add(a); indices.Add(d); indices.Add(d-1);
                }
            }
            if (closeBottom) Seal(first, cols, island, false);
            if (closeTop) Seal(first + rows*(cols+1), cols, island, true);
        }

        // The attack clip briefly separates the hat, torso and base. Close the
        // visible undersides, including UV sphere poles, without collapsed triangles.
        private void Seal(int ring, int cols, Rect island, bool top)
        {
            V center = V.zero;
            for (int i = ring; i < ring+cols; i++) center += points[i];
            int hub = points.Count;
            points.Add(center / cols);
            uv.Add(island.center);
            weights.Add(weights[ring]);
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
                + (lod == 0 ? .17f * Sin(a*4 + p.z*17) * Cos(p.y*22 - p.x*8) : 0);
        }

        private void Lump(int bone, Rect island, V center, V radii, int n, float roughness, float tilt = 0)
        {
            Lathe(bone, island, n, Max(3,n/2), (a,t) =>
            {
                float b = (t - .5f) * (PI - .012f);
                V dir = new V(Sin(a)*Cos(b), Sin(b), Cos(a)*Cos(b));
                V p = V.Scale(dir, radii) * (1 + roughness * Crust(dir + center*.15f));
                p.y += tilt * p.x;
                return center + p;
            });
        }

        // A frame with local X, Y along the limb, Z. The end rings round off into the wood.
        private void Limb(int bone, V start, V end, float baseRadius, float tipRadius,
                          float bend = 0, bool carrot = false)
        {
            V y = (end - start).normalized;
            V x = V.Cross(y, Abs(y.z) > .8f ? V.left : V.forward).normalized;
            V z = V.Cross(x, y);
            int count = carrot ? sides * 2 : sides;
            int segments = carrot ? 12 - lod*4 : lod == 0 ? 6 : 3;
            Lathe(bone, carrot ? Carrot : Bark, count, segments, (a,t) =>
            {
                float taper = Lerp(baseRadius, tipRadius, t);
                float radius = taper * (1 + .078f*Sin(a*3+t*4) + .052f*Cos(a*5-t*2));
                if (carrot) radius *= 1 + .065f * Sin(t*26 + Sin(a*2));
                if (t == 0 || t == 1) radius *= .035f;
                return V.Lerp(start, end, t) + Sin(t*PI)*bend*z + (Sin(a)*x + Cos(a)*z)*radius;
            });
        }

        // Palm compression on one side, a broad thumbprint opposite three shallower
        // fingertip dents, and scattered crumbs breaking the silhouette at hand distance.
        public void Snowball()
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

            Lathe(0, Snow, 32, 18, (a,t) =>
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
                Lump(0, Snow, Shape(dir) - dir*6, new V(r,.89f*r,1.04f*r), 5, .24f);
            }
        }

        public void Body()
        {
            Lump(0, Snow, new V(0,20,0), new V(23,21.3f,22.4f), rings, .052f);
            Lump(1, Snow, new V(-.3f,50,0), new V(20.7f,19.9f,19.3f), rings, .057f);
            Lump(2, Snow, new V(.35f,81.2f,.4f), new V(17.4f,17.9f,16.6f), rings, .052f);

            // Irregular coal, inset into the snow instead of painted dots.
            int chips = lod == 0 ? 12 : lod == 1 ? 8 : 6;
            foreach (int sign in new[]{ -1, 1 })
            {
                Lump(2, Coal, new V(sign*6.25f,84.1f+sign*.34f,15.5f),
                     new V(2.05f,1.68f,1.6f), chips, .25f, sign*.2f);
                Arm(sign);
            }
            for (int k = -3; k <= 3; k++)
            {
                float x = k*2.42f;
                float y = 73.7f + .069f*x*x + .16f*Sin(k*7);
                float z = 16.8f * Sqrt(1 - Pow(x/17.4f,2) - Pow((y-81.2f)/17.9f,2));
                Lump(2, Coal, new V(x,y,z), new V(1.04f,.96f,.97f), Max(5,chips-3), .29f);
            }
            Limb(2, new V(0,80,14.1f), new V(2.15f,78.2f,30.6f), 2.88f, .28f, -.85f, true);
            for (int i=0; i<3; i++)
            {
                float y = 58 - 8.5f*i;
                Lump(1, Coal, new V(Sin(i*3.8f)*.53f,y, 19.3f*Sqrt(1-Pow((y-50)/20,2))),
                     new V(1.88f,1.87f,1.56f), chips, .23f);
            }
        }

        private void Arm(int sign)
        {
            int shoulder = sign < 0 ? 4 : 7;
            V P(float x, float y = 0, float z = 0) => new V(x*sign, 57.77f+y, z);
            Limb(shoulder, P(13,.6f), P(34.9f), 2.45f, 1.69f, sign*.9f);
            Limb(shoulder+1, P(30.8f), P(49.3f), 1.86f, 1.41f, -1.13f);
            Limb(shoulder+2, P(45.2f), P(59.6f,1.3f), 1.67f, .86f, .66f);
            Limb(shoulder+2, P(49.5f), P(55.6f,7.2f,3), 1.14f, .41f, -.84f);
            Limb(shoulder+2, P(51.2f), P(56.6f,-3.7f,-5), 1.05f, .48f);
            Lump(shoulder+1, Bark, P(32.91f), V.one*1.95f, sides, .16f);
            Lump(shoulder+2, Bark, P(46.99f), V.one*1.64f, sides, .16f);
            if (lod > 1) return;
            Limb(shoulder, P(26,.2f), P(29,4.6f,1.75f), 1.14f,.46f);
            Limb(shoulder+1, P(38), P(44,-3,4.5f), 1.03f,.4f);
            Limb(shoulder+2, P(53.8f,5,2.2f), P(53.2f,8,2.82f), .68f,.24f);
            Lump(shoulder, Snow, P(23,2.2f,sign*.7f), new V(3.95f,.74f,1.38f), sides,.21f);
        }

        // Rounded bottom edge and a turned-up ribbed band. Separate vertices across
        // ridges preserve the fold silhouette when the normal map is minified.
        public void Cap(int style)
        {
            float lean = style == 0 ? -.12f : style == 1 ? .05f : .14f;
            float height = style == 0 ? 14.8f : style == 1 ? 12.2f : 17.1f;
            V Crown(float angle, float t)
            {
                float b = (PI*.5f-.002f)*t;
                float gather = 1 + .028f*Sin(angle*7+b) + .016f*Cos(angle*13);
                float radius = 17.1f*Cos(b)*gather;
                float x = radius*Sin(angle);
                return new V(x - lean*31*t*t, 89 + Sin(b)*height + x*lean,
                             .4f + radius*Cos(angle) - 4*t*t);
            }
            Lathe(3, Knit, rings, Max(5,rings/4), Crown, closeBottom: false);
            Lathe(3, Rib, rings, 4, (a,t) =>
            {
                float radius = 14 * Sin(.004f + (PI*.5f - .004f)*t);
                float x = (radius + .29f*Sin(a*8)*t)*Sin(a);
                return new V(x, 87.6f + 6.5f*Cos(t*PI*.5f) + lean*x - 1.1f*Cos(2*a)*t,
                             radius*Cos(a) + .26f*Sin(a*5)*t);
            }, closeTop: false);
            Lathe(3, Rib, rings, lod == 0 ? 8 : 5, (a,t) =>
            {
                float r = 14 + 4.5f*Pow(Max(0,Sin(t*PI)),.38f) - 1.55f*t;
                float x = (r + .29f*Sin(a*8))*Sin(a);
                return new V(x, 87.6f + 6.1f*t + lean*x - 1.1f*Cos(2*a),
                             r*Cos(a) + .26f*Sin(a*5));
            }, closeBottom: false, closeTop: false);
            if (style == 0)
                Lump(3, Rib, Crown(0,1) + V.up*3.21f, V.one*5.14f, Max(8,rings/2), .19f);
            if (style == 2)
            {
                foreach (int side in new[]{ -1, 1 })
                    Lump(3, Rib, new V(side*16.67f,85.25f+side*2,-2.2f), new V(2.64f,7.8f,5.4f),
                         Max(8,rings/2), .065f);
            }
        }

        public void Scarf(int sign)
        {
            // A folded wrap, knot, two cloth tails and individually rounded yarn tassels.
            Lathe(1, Knit, rings, lod == 0 ? 16 : 8, (a,t) =>
            {
                float b = t*Tau - PI;
                float r = 14.65f + 2.92f*Cos(b) + .45f*Sin(3*a+b) + .34f*Cos(b*5+a);
                return new V(r*Sin(a), 66 + 4.38f*Sin(b) + sign*1.42f*Sin(a) - .6f*Cos(2*a),
                             .97f*r*Cos(a));
            }, closeBottom: false, closeTop: false);
            Lump(1, Knit, new V(10.4f*sign,64.4f,13.8f),new V(5.4f,4.52f,4.73f),
                Max(8,rings/2),.096f,sign*.29f);
            for (int tail = 0; tail < 2; tail++)
            {
                float length = tail == 0 ? 24.3f : 17.8f;
                V Fold(float u, float t, float depth)
                {
                    float fall = 1-t;
                    float a = .63f + (tail == 0 ? -.31f : .38f)*fall + u*.224f;
                    float y = 64 - length*fall + u*(tail == 0 ? 1.44f : -2.19f);
                    float r = 21.6f*Sqrt(1 - Pow((y - 50)/23,2)) + depth + .48f*Cos(6*u + t*3);
                    return new V(sign*r*Sin(a), y, r*Cos(a));
                }
                Lathe(1, new Rect(.01f,.01f,.22f,.48f), lod == 0 ? 16 : 8, lod == 0 ? 13 : 6,
                    (a,t) => Fold(sign*Sin(a),t,.82f*Cos(a)));
                if (lod > 0) continue;
                for (int i=-4; i<=4; i++)
                {
                    float u = i*.22f;
                    V start = Fold(u,.035f,0);
                    V end = Fold(u,-.13f,.12f) + new V(.28f*Sin(i*3), .61f*Cos(i*2), .45f);
                    Lathe(1, Rib, 5, 3, (a,t) =>
                        V.Lerp(end,start,t) + new V(Sin(a),0,Cos(a)) * (.38f + t*.08f));
                }
            }
        }
    }
}
