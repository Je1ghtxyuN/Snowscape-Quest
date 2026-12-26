using UnityEngine;
using UnityEngine.Rendering;
using static UnityEngine.Mathf;
using P = UnityEngine.Vector2;

namespace Snowscape.Forest.Editor
{
    // Four independent sprays, generated at import time. All living trees share
    // one cutout atlas. The opaque wood and snow use the existing normal-mapped atlas.
    internal sealed class FirNeedles
    {
        const int Tile = 512, Size = 2 * Tile;
        private readonly Color32[] pixels = new Color32[Size * Size];
        private readonly System.Random rng;
        private float Pick(float low, float high) => Lerp(low, high, (float)rng.NextDouble());
        private static P Axis(float angle) => new P(Sin(angle), Cos(angle));

        internal FirNeedles(int seed)
        {
            rng = new System.Random(seed);
            for (int n = 0; n < 4; ++n)
                Spray(new P((n % 2) * Tile + 256, (n / 2) * Tile + 24), n);
        }

        private void Stroke(P a, P b, float width, Color32 shade)
        {
            P d = b - a;
            float inv = 1f / Max(.01f, d.sqrMagnitude);
            int l = Max(0, FloorToInt(Min(a.x, b.x) - width));
            int r = Min(Size - 1, CeilToInt(Max(a.x, b.x) + width));
            int lower = Max(0, FloorToInt(Min(a.y, b.y) - width));
            int upper = Min(Size - 1, CeilToInt(Max(a.y, b.y) + width));
            for (int y = lower; y <= upper; y++)
            for (int x = l; x <= r; x++)
            {
                float t = Clamp01(((x - a.x) * d.x + (y - a.y) * d.y) * inv);
                float dx = x - a.x - t * d.x, dy = y - a.y - t * d.y;
                float radius = width * (1 - .43f * t);
                if (dx * dx + dy * dy <= radius * radius) pixels[y * Size + x] = shade;
            }
        }

        private static Color32 Pine(float light) =>
            new Color32((byte)(53 * light), (byte)(86 * light), (byte)(67 * light), 255);
        private static Color32 Snow(float light) =>
            new Color32((byte)(207 * light), (byte)(223 * light), (byte)(237 * light), 255);

        private void Spray(P origin, int tile)
        {
            float curl = Pick(-25, 25);
            P Spine(float t) => origin + new P(curl * Sin(PI * t), 436 * t);
            var wood = new Color32(79, 63, 48, 255);
            for (int i = 0; i < 18; ++i)
                Stroke(Spine(i / 18f), Spine((i + 1) / 18f), 6 - i * .22f, wood);

            float loading = tile == 0 ? .06f : tile == 1 ? .34f : tile == 2 ? .61f : .83f;
            for (int n = 0; n < 30; n++)
            {
                int side = (n % 2) * 2 - 1;
                float u = .035f + n * .029f;
                float angle = side * Pick(.82f, 1.25f);
                P basePt = Spine(u);
                float span = Pick(152, 199) * (1 - .77f * Pow(u, 1.7f));
                P endPt = basePt + Axis(angle) * span;
                Stroke(basePt, endPt, 3.7f, wood);
                for (int j = 0; j < 10; j++)
                {
                    float v = .07f + j * .095f;
                    P start = P.Lerp(basePt, endPt, v);
                    float yaw = angle + (j % 2 == 1 ? 1 : -1) * Pick(.42f, .92f);
                    float reach = Pick(27f, 54f) * (1 - .33f * u);
                    P direction = Axis(yaw);
                    P tip = start + direction * reach;
                    float light = Pick(.59f, 1.23f) + .12f * v;
                    Stroke(start, tip, 2.4f, Pine(light * .75f));
                    for (int i = 0; i < 20; i++)
                    {
                        P foot = P.Lerp(start, tip, i / 20f);
                        float roll = (i % 2 == 1 ? 1 : -1) * Pick(.35f, 1.2f);
                        Stroke(foot, foot + Axis(yaw + roll) * Pick(7f, 15f), Pick(.93f, 1.7f),
                            Pine(light * Pick(.69f, 1.37f)));
                    }
                    // Small interruptions leave needles visible through the snow.
                    if (Pick(0, 1) > loading * (1.25f - .54f * v)) continue;
                    for (int i = 0; i < 9; i++)
                    {
                        P center = P.Lerp(start, tip, i / 10f) + new P(Pick(-4, 4), Pick(-3, 3));
                        float radius = Pick(4, 11);
                        Stroke(center, center + direction * 5, radius, Snow(Pick(.68f, .84f)));
                        center += new P(-1, 2.4f);
                        Stroke(center, center + direction * 5, radius * .91f, Snow(Pick(.9f, 1.05f)));
                    }
                }
            }
            // Leave space between atlas islands even on the widest shoots.
            int x0 = (tile % 2) * Tile, y0 = (tile / 2) * Tile;
            for (int y = 0; y < Tile; y++)
            for (int x = 0; x < Tile; x++)
                if (x < 8 || x >= Tile - 8 || y < 8 || y >= Tile - 8)
                    pixels[(y0 + y) * Size + x0 + x] = default;
        }

        public Texture2D Build()
        {
            // Extend leaf colours into clear texels for trilinear sampling at oblique angles.
            for (int i = Size + 1; i < pixels.Length - Size - 1; i++)
            {
                if (pixels[i].a > 0) continue;
                Color32 shade = pixels[i + 1].a > 0 ? pixels[i + 1] :
                    pixels[i - 1].a > 0 ? pixels[i - 1] : pixels[i + Size].a > 0 ? pixels[i + Size] :
                    pixels[i - Size].a > 0 ? pixels[i - Size] : Pine(.86f);
                shade.a = 0;
                pixels[i] = shade;
            }
            var atlas = new Texture2D(Size, Size, TextureFormat.RGBA32, true, false)
            {
                name = "Fir needles and rime", wrapMode = TextureWrapMode.Clamp,
                filterMode = FilterMode.Trilinear, anisoLevel = 3, mipMapBias = -.3f
            };
            atlas.SetPixels32(pixels);
            atlas.Apply(true, false);
            return atlas;
        }

        public static Material Surface(Texture2D atlas)
        {
            var material = new Material(Shader.Find("Universal Render Pipeline/Lit"))
            {
                name = "FirSprays", enableInstancing = true, doubleSidedGI = true,
                renderQueue = (int)RenderQueue.AlphaTest
            };
            material.SetTexture("_BaseMap", atlas);
            material.SetTexture("_MainTex", atlas);
            material.SetFloat("_Cull", (float)CullMode.Off);
            material.SetFloat("_Smoothness", .19f);
            material.SetFloat("_AlphaClip", 1);
            material.SetFloat("_Cutoff", .36f);
            material.SetOverrideTag("RenderType", "TransparentCutout");
            material.EnableKeyword("_ALPHATEST_ON");
            return material;
        }
    }
}
