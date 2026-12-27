using System.Collections.Generic;
using System.IO;
using UnityEditor.AssetImporters;
using UnityEngine;
using static UnityEngine.Mathf;
using V = UnityEngine.Vector3;

namespace Snowscape.Forest.Editor
{
    [ScriptedImporter(5, "snowfir")]
    public sealed class FirImporter : ScriptedImporter
    {
        public override void OnImportAsset(AssetImportContext ctx)
        {
            var recipe = new TextAsset(File.ReadAllText(ctx.assetPath)) { name = "AlpineFir" };
            ctx.AddObjectToAsset("Seed", recipe);
            ctx.SetMainObject(recipe);
            int seed = int.Parse(recipe.text.Trim(), System.Globalization.CultureInfo.InvariantCulture);
            Texture2D needles = new FirNeedles(seed).Build();
            ctx.AddObjectToAsset("Sprays", needles);
            ctx.AddObjectToAsset("FirSprays", FirNeedles.Surface(needles));
            Texture2D endgrain = FirBuilder.CutTexture();
            ctx.AddObjectToAsset("Annual rings", endgrain);
            var timber = new Material(Shader.Find("Universal Render Pipeline/Lit"))
            {
                name = "FirEndgrain", enableInstancing = true
            };
            timber.SetTexture("_BaseMap", endgrain);
            timber.SetTexture("_MainTex", endgrain);
            timber.SetFloat("_Smoothness", .12f);
            ctx.AddObjectToAsset("FirEndgrain", timber);
            var trees = new ValleyLibrary(ctx, "Forest");
            for (int shape = 0; shape < 7; shape++)
            for (int level = 0; level < 3; level++)
            {
                Mesh mesh = level == 0 ? trees.Get($"Fir{shape}_0")
                    : new FirBuilder(seed + shape * 177, shape, level).Build();
                ctx.AddObjectToAsset(mesh.name, mesh);
            }
        }
    }

    // Shapes 0..2 match SnowyTree.fbx (-0.29 to 8.78 m). Shapes 3..4
    // are bare, forked trees. Shapes 5 and 6 are the fallen log and stump.
    internal sealed class FirBuilder
    {
        private readonly List<V> vertices = new List<V>();
        private readonly List<Vector2> uv = new List<Vector2>();
        private readonly List<int> solid = new List<int>();
        // Second material is a cutout on live trees or exposed end grain on timber.
        private readonly List<int> detail = new List<int>();
        private readonly int seed, shape, level;
        private readonly float top;
        private static readonly Rect Snow = new Rect(.018f,.517f,.964f,.46f);
        private static readonly Rect Bark = new Rect(.52f,.018f,.46f,.46f);
        private const float Tau = 2 * PI;
        private const float Spiral = 2.399963f;

        public FirBuilder(int seed, int shape, int level)
        {
            this.seed = seed;
            this.shape = shape;
            this.level = level;
            top = shape < 3 ? 8.75f : shape == 3 ? 5.83f : 6.15f;
        }

        // Stable branch IDs across LODs. Omitting a twig must not change other limbs.
        private float Noise(int index)
        {
            unchecked
            {
                uint bits = (uint)(seed + index * 1973);
                bits = (bits ^ bits >> 16) * 0x7feb352d;
                bits = (bits ^ bits >> 15) * 0x846ca68b;
                return (bits ^ bits >> 16) * (1f / uint.MaxValue);
            }
        }

        private static V Out(float angle) => new V(Sin(angle), 0, Cos(angle));

        private void Point(V p, Rect tex, float u, float v)
        {
            vertices.Add(p);
            uv.Add(new Vector2(tex.x + u * tex.width, tex.y + v * tex.height));
        }

        private static void Quad(List<int> indices, int a, int b, int c, int d)
        {
            indices.Add(a); indices.Add(b); indices.Add(c);
            indices.Add(a); indices.Add(c); indices.Add(d);
        }

        private V Spine(float y)
        {
            float t = y / top;
            if (shape >= 3)
                return new V(t * (.34f * Sin(y * 1.45f + shape) - .4f), y, t * .29f * Cos(y * 1.54f));
            return new V(.18f * t * Sin(y * .63f + shape), y, .1f * t * Cos(y * .92f + shape));
        }

        private void Trunk()
        {
            int sides = level == 0 ? 18 : level == 1 ? 10 : 6;
            int tiles = level == 0 ? 5 : level == 1 ? 4 : 2;
            int steps = level == 0 ? 4 : level == 1 ? 2 : shape >= 3 ? 2 : 1;
            for (int tile = 0; tile < tiles; tile++)
            for (int j = 0; j <= steps; j++)
            {
                float v = j / (float)steps, t = (tile + v) / tiles;
                float y = Lerp(-.29f, top, t);
                V center = Spine(y);
                float radius = .258f * Pow(1 - t, .84f) + .18f * Exp(-t * 22) + .009f;
                for (int i = 0; i <= sides; i++)
                {
                    float u = i / (float)sides;
                    float a = Tau * u;
                    float ridges = 1 + .075f * Cos(5 * a + t) + .068f * Sin(7 * a - 3 * t);
                    int m = vertices.Count;
                    Point(center + Out(a) * radius * ridges, Bark, u, v);
                    if (i > 0 && j > 0) Quad(solid, m - sides - 2, m - sides - 1, m, m - 1);
                }
            }

            // Root flare, low broken stubs and dark scars under the first live branches.
            if (level == 2) return;
            for (int i = 0; i < 8; i++)
            {
                V dir = Out(Spiral * i + shape);
                Tube(Spine(.34f), dir * (.46f + .21f * Noise(i)) - V.up * .13f, .125f, .044f, 0, 1, 5);
                if (level == 0)
                {
                    float y = .64f + i * .156f;
                    V start = Spine(y);
                    Tube(start, start + dir * (.25f + Noise(i + 9) * .19f) + V.up * .077f, .052f, .016f, .04f, 2, 5);
                }
            }
        }

        private static V Along(V a, V b, float t, float sag) => V.Lerp(a, b, t) - V.up * (sag * 4 * t * (1 - t));

        // Broken twig, curved bough, or a separate rounded cap of settled snow.
        private void Tube(V start, V end, float r0, float r1, float sag, int steps, int sides,
            bool cap = false, int key = 0)
        {
            V axis = (end - start).normalized;
            V side = V.Cross(V.up, axis);
            side = side.sqrMagnitude < .0001f ? V.right : side.normalized;
            V normal = V.Cross(axis, side);
            for (int j = 0; j <= steps; j++)
            {
                float t = j / (float)steps;
                V pos = Along(start, end, t, sag);
                float radius = cap ? r0 * (.07f + Pow(Max(0, Sin(PI * t)), .48f)) : Lerp(r0, r1, t);
                for (int i = 0; i <= sides; i++)
                {
                    float u = (float)i / sides, a = Tau * u;
                    float thickness = cap ? .57f + .26f * Noise(key + j * 37 + i % sides) : 1f;
                    V offset = side * Cos(a) + normal * (Sin(a) * thickness);
                    int m = vertices.Count;
                    Point(pos + radius * offset, cap ? Snow : Bark, u, t);
                    if (i > 0 && j > 0) Quad(solid, m - sides - 2, m - sides - 1, m, m - 1);
                }
            }
        }

        // Folded cutouts: the centre follows the wooden limb, and the fringes
        // curl down independently. All cards remain stationary in world space.
        private void Fan(V start, V end, float width, float sag, float roll, int tile, int length, int arc)
        {
            var tex = new Rect((tile % 2) * .5f, (tile / 2) * .5f, .5f, .5f);
            V dir = (end - start).normalized;
            V cross = V.Cross(V.up, dir).normalized;
            V normal = V.Cross(dir, cross);
            V side = cross * Cos(roll) + normal * Sin(roll);
            for (int j = 0; j <= length; j++)
            {
                float v = j / (float)length;
                V center = Along(start, end, v, sag);
                float extent = width * (1 - .42f * v * v);
                for (int i = 0; i <= arc; i++)
                {
                    float u = i / (float)arc;
                    float x = u * 2 - 1;
                    V p = center + side * (extent * x);
                    if (arc > 1) p -= V.up * (x * x * extent * .52f);
                    int m = vertices.Count;
                    Point(p, tex, u, v);
                    if (j > 0 && i > 0) Quad(detail, m - arc - 2, m - 1, m, m - arc - 1);
                }
            }
        }

        private void Crown()
        {
            int count = 88 + 6 * shape;
            for (int n = 0; n < count; n++)
            {
                float t = n / (float)count;
                int k = 1000 + 133 * n;
                float y = 1.65f + 6.93f * t + .32f * (Noise(k) - .5f);
                float angle = n * Spiral + shape + .49f * Noise(k + 1);
                V outward = Out(angle);
                V lateral = V.Cross(V.up, outward);
                float span = (2.15f + .17f * Cos(t * 11 + shape)) * Pow(1 - t, .84f) + .12f;
                span *= .73f + .35f * Noise(k + 2);
                float sag = span * (.078f + .069f * Noise(k + 3));
                float droop = (.28f + .15f * Noise(k + 4) - .33f * t) * span;
                V start = Spine(y);
                V tip = start + outward * span + V.up * (.15f + .096f * t - droop);
                float width = .107f + span * (.23f + .066f * Noise(k + 5));
                int tile = Noise(k + 6) < .28f ? 1 : Noise(k + 7) < .47f ? 2 : 3;
                float tilt = (Noise(k + 8) - .5f) * .65f;
                Fan(start, tip, width, sag, tilt, tile, 3 - level, level == 2 ? 1 : 2);
                if (level == 2)
                {
                    // A second, oblique profile keeps the crown visible against the sky.
                    Fan(start, tip, width * .79f, 0, n % 2 == 0 ? 1.1f : -1.1f, tile, 1, 1);
                    continue;
                }

                float trunkRadius = .018f + span * .02f;
                Tube(start, tip, trunkRadius, .005f, sag, level == 0 ? 4 : 2, level == 0 ? 5 : 3);
                int shoots = level == 0 ? 8 : 4;
                for (int j = 0; j < shoots; j++)
                {
                    int h = k + 13 + j * 13;
                    int side = j % 2 == 0 ? 1 : -1;
                    float f = .16f + j * .67f / shoots + .05f * Noise(h);
                    V joint = Along(start, tip, f, sag);
                    float reach = width * (1.29f - .56f * f) * (.73f + .37f * Noise(h + 1));
                    V end = joint + lateral * (reach * side) + outward * ((1 - f) * span * .45f)
                        - V.up * (width * (.23f + Noise(h + 2) * .71f));
                    float scale = level == 0 ? .47f : .65f;
                    float radius = width * scale * (1.11f - .43f * f);
                    int patch = Noise(h + 3) < .29f ? 0 : Noise(h + 4) < .43f ? 1 : tile;
                    Fan(joint, end, radius, reach * .19f, -side * (.41f + Noise(h + 5) * .75f),
                        patch, level == 0 ? 2 : 1, level == 0 ? 2 : 1);

                    if (level == 0 && patch >= 2 && Noise(h + 6) < .54f)
                    {
                        V lift = V.up * radius * .13f;
                        Tube(joint + lift, V.Lerp(joint, end, .83f) + lift, radius * .42f, 0,
                            reach * .14f, 4, 5, true, h);
                    }
                }

                // Broken caps along the load-bearing centre, never a continuous white tier.
                if (tile < 2 || t > .95f) continue;
                float offset = .11f + Noise(k + 9) * .26f;
                float last = offset + .28f + Noise(k + 10) * .27f;
                float depth = width * (.21f + Noise(k + 11) * .17f);
                V snowStart = Along(start, tip, offset, sag) + V.up * (depth * .23f);
                V snowEnd = Along(start, tip, last, sag) + V.up * (depth * .19f);
                Tube(snowStart, snowEnd, depth, 0, sag * (last - offset) * (last - offset),
                    level == 0 ? 5 : 3, level == 0 ? 7 : 4, true, k);
            }

            for (int j = 0; j < 5; j++)
            {
                V basePt = Spine(top - .73f);
                V tip = Spine(top) + Out(j * Spiral) * .16f;
                Fan(basePt, tip, .15f, .06f, .51f, 2, 2, 1);
            }
        }

        private void Bare()
        {
            int steps = level == 0 ? 4 : level == 1 ? 3 : 2;
            int sides = level == 0 ? 7 : level == 1 ? 5 : 3;
            for (int i = 0; i < 12; ++i)
            {
                int k = 88 + 791 * i;
                float t = i / 12f;
                float angle = i * Spiral + shape;
                V start = Spine(2.19f + (top - 2.57f) * t);
                V axis = Out(angle), side = V.Cross(V.up, axis);
                float span = (1.72f - .91f * t) * (.7f + .42f * Noise(k));
                V tip = start + axis * span + V.up * ((1 - .61f * t) * (.56f + 1.62f * Noise(k + 1)));
                float sag = span * .17f;
                Tube(start, tip, .135f - .086f * t, .012f, sag, steps + 1, sides);
                if (level < 2)
                    Tube(start + V.up * .085f, Along(start, tip, .74f, sag) + V.up * .044f,
                        .088f - t * .062f, 0, sag * .53f, steps, sides, true, k);
                for (int j = 0; j < (level == 2 ? 1 : 4); j++)
                {
                    float f = .28f + j * .22f;
                    int sign = j % 2 == 0 ? 1 : -1;
                    int key = k + 37 * j;
                    V joint = Along(start, tip, f, sag);
                    V end = joint + side * (sign * span * (.14f + Noise(key + 3) * .38f))
                        + axis * .17f + V.up * (.29f + .66f * Noise(key + 4));
                    Tube(joint, end, (.052f - .027f * t) * (1 - .41f * f), .006f, .087f, steps, Max(3, sides - 2));
                    if (level == 2) continue;
                    for (int q = 0; q < (level == 0 ? 4 : 2); q++)
                    {
                        V node = Along(joint, end, .32f + q * .19f, .087f);
                        V bud = node + Out(angle + q * Spiral) * (.13f + .24f * Noise(key + 6 + q))
                            + V.up * (.11f + .42f * Noise(key + 12 + q));
                        Tube(node, bud, .014f, .002f, .05f, 2, 3);
                    }
                }
            }
        }

        public static Texture2D CutTexture()
        {
            const int size = 512;
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, true, false)
            {
                name = "Spruce end grain", wrapMode = TextureWrapMode.Clamp,
                filterMode = FilterMode.Trilinear, anisoLevel = 2
            };
            var colors = new Color32[size * size];
            var rng = new System.Random(52331);
            for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
            {
                float u = x / 256f - 1f, v = y / 256f - 1f;
                float a = Atan2(v + .043f, u - .067f);
                float r = Sqrt((u - .067f) * (u - .067f) + (v + .043f) * (v + .043f));
                float low = PerlinNoise(8 + 3 * u, 8 + 3 * v);
                float grain = PerlinNoise(51 + 41 * u, 51 + 41 * v);
                float ring = r * 212 + low * 8 + Sin(r * 50) * .87f + grain * .65f;
                float light = .89f + .16f * low + .13f * grain + .115f * ((float)rng.NextDouble() - .5f)
                    - .24f * Pow(.5f + .5f * Sin(ring), 5f) - .065f * Cos(2 * ring);
                float edge = Sqrt(u * u + v * v) + .028f * low;
                if (edge > .89f) light *= .49f;
                else if (edge > .71f) light *= 1.09f;
                if (r < .03f || (r > .57f + .12f * Sin(2 * a) &&
                    Abs(Sin(3 * a + .06f * Sin(32 * r) + low * .23f)) < .012f + .034f * r))
                    light *= .41f;
                colors[y * size + x] = new Color32((byte)(174 * light), (byte)(137 * light), (byte)(95 * light), 255);
            }
            tex.SetPixels32(colors);
            tex.Apply(true, false);
            return tex;
        }

        private void Timber()
        {
            bool log = shape == 5;
            int sides = level == 0 ? 36 : level == 1 ? 18 : 9;
            int rows = level == 0 ? 10 : level == 1 ? 5 : 2;
            V axis = log ? new V(0, 0, 1) : V.up;
            V across = V.Cross(axis, V.right);
            V start = log ? new V(0, .445f, -1.376f) : V.up * -.08f;
            V end = log ? new V(0, .449f, 1.45f) : V.up * .582f;
            var cut = new Rect(0, 0, 1, 1);
            int previousRing = 0;
            for (int j = 0; j <= rows; j++)
            {
                float t = j / (float)rows;
                V center = V.Lerp(start, end, t);
                float radius = log ? .45f - .033f * t : .402f + .152f * Exp(-4 * t);
                int ring = vertices.Count;
                for (int i = 0; i <= sides; i++)
                {
                    float u = i / (float)sides, a = u * Tau;
                    float irregular = .046f * Sin(5 * a + .25f * t) + .024f * Cos(13 * a - t)
                        + .035f * Sin(7 * a + t);
                    V rim = (V.right * Cos(a) + across * Sin(a)) * (radius * (1 + irregular));
                    V bevel = axis * (.014f * Sin(4 * a) + .009f * Cos(9 * a + .7f));
                    int m = vertices.Count;
                    Point(center + rim + bevel, Bark, u, t);
                    if (i > 0 && j > 0) Quad(solid, previousRing + i - 1, previousRing + i, m, m - 1);
                }
                previousRing = ring;
                if (j != rows && !(log && j == 0)) continue;
                int hub = vertices.Count;
                Point(center, cut, .5f, .5f);
                for (int i = 0; i <= sides; i++)
                {
                    float a = Tau * i / sides;
                    int m = vertices.Count;
                    Point(vertices[ring + i], cut, .47f * Cos(a) + .5f, .47f * Sin(a) + .5f);
                    if (i == 0) continue;
                    detail.Add(hub);
                    detail.Add(j == 0 ? m : m - 1);
                    detail.Add(j == 0 ? m - 1 : m);
                }
            }

            if (log)
            {
                Tube(new V(0, .75f, -1.32f), new V(.065f, .74f, 1.44f), .392f, 0, -.063f, rows + 2,
                    sides / 2 + 2, true, 110);
                Tube(new V(0, .48f, .27f), new V(-.31f, 1.28f, .35f), .132f, .059f, .035f, 3, sides / 3);
                Tube(new V(.09f, .44f, -.54f), new V(.81f, .72f, -.29f), .14f, .052f, .058f, 3, sides / 3);
                if (level < 2)
                {
                    Tube(new V(.29f, .59f, -.46f), new V(.69f, .75f, -.32f), .088f, 0, .01f, 4, 7, true, 211);
                    Tube(new V(-.2f, 1f, .31f), new V(-.5f, 1.16f, .53f), .052f, .009f, .02f, 3, 5);
                    Tube(new V(-.18f, .8f, -.92f), new V(-.17f, .84f, .58f), .203f, 0, -.02f, 7, 9, true, 502);
                }
            }
            else
            {
                // The snow pad is flattened along Y. Leave a crescent of growth rings visible.
                int first = vertices.Count;
                Tube(new V(-.12f, .578f, -.25f), new V(-.09f, .588f, .362f), .267f, 0, -.024f,
                    rows + 2, sides / 2 + 2, true, 502);
                for (int i = first; i < vertices.Count; i++)
                {
                    V p = vertices[i];
                    p.y = .578f + (p.y - .578f) * .64f;
                    vertices[i] = p;
                }
                for (int i = 0; i < 7; i++)
                {
                    V dir = Out(i * Spiral);
                    Tube(dir * .29f + V.up * .32f, dir * (.61f + Noise(i) * .051f) - V.up * .039f,
                        .134f, .046f, .033f, level == 2 ? 1 : 3, sides / 3);
                }
                if (level < 2)
                    Tube(new V(.24f, .16f, .15f), new V(.486f, .39f, .241f), .126f, .058f, .028f, 3, 6);
            }
        }

        public Mesh Build()
        {
            if (shape >= 5) Timber();
            else
            {
                Trunk();
                if (shape < 3) Crown();
                else Bare();
            }
            var mesh = new Mesh { name = "Fir" + shape + "_" + level };
            mesh.SetVertices(vertices);
            mesh.SetUVs(0, uv);
            mesh.subMeshCount = detail.Count == 0 ? 1 : 2;
            mesh.SetTriangles(solid, 0);
            if (detail.Count > 0) mesh.SetTriangles(detail, 1);
            mesh.RecalculateNormals();
            mesh.RecalculateTangents();
            return mesh;
        }
    }
}
