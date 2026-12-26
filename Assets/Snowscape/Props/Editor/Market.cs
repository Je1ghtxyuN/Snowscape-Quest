using UnityEngine;
using static UnityEngine.Mathf;
using V = UnityEngine.Vector3;

namespace Snowscape.Props.Editor
{
    internal static class Market
    {
        static Color32 Tint(byte r, byte g, byte b, Finish finish = Finish.Wood)
            => new Color32(r, g, b, (byte)finish);

        static Color32 Shade(Color32 c, float k)
            => new Color32((byte)(c.r * k), (byte)(c.g * k), (byte)(c.b * k), c.a);

        static readonly Color32 Oak = Tint(116, 73, 48);
        static readonly Color32 Larch = Tint(159, 109, 71);
        static readonly Color32 Dark = Tint(88, 56, 39);
        static readonly Color32 Iron = Tint(70, 65, 61, Finish.Iron);
        static readonly Color32 Brass = Tint(173, 125, 65, Finish.Brass);
        static readonly Color32 Cord = Tint(168, 134, 91, Finish.Rope);
        static readonly Color32 Snow = Tint(226, 235, 243, Finish.Snow);
        static readonly V X = V.right, Y = V.up, Z = V.forward;

        internal static void Build(PropMesh m, string name, Mesh source, bool near)
        {
            // The original pivots differ. Anchor everything to the lip on the -X side.
            // SnowyMarketStandRed has the extra bay while MarketStandRed does not.
            var b = source.bounds;
            V origin = new V(b.min.x + 1.721f, b.min.y, b.center.z);
            bool wide = b.size.x > 2.5f, closed = name.Contains("Closed");
            bool snow = name.StartsWith("Snowy"), red = name.Contains("Red");
            Frame(m, origin, near, wide);
            Counter(m, origin, near);
            Canvas(m, origin, near, wide, snow, red, false, b.size.z * .5f);
            if (closed)
                Canvas(m, origin, near, false, false, false, true, b.size.z * .5f);
            else
                Goods(m, origin, near, red, snow);
        }

        static void Frame(PropMesh m, V o, bool near, bool wide)
        {
            void Post(float x, float z, float h, float radius)
            {
                V p = o + new V(x, 0, z);
                if (!near)
                {
                    m.Box(p + Y * (h * .5f), new V(2 * radius, h, 2 * radius), Oak);
                    return;
                }

                // Adzed arrises, iron shoes and the binding just below each joint.
                V a = X * radius, b = Z * radius;
                V[] section = { a - .8f*b, .8f*a - b, -.8f*a - b, -a - .8f*b,
                    -a + .8f*b, -.8f*a + b, .8f*a + b, a + .8f*b };
                for (int j = 0; j < section.Length; j++)
                {
                    V u = p + section[j], v = p + section[(j + 1) % section.Length];
                    m.Quad(u, v, v + h*Y, u + h*Y, (j & 1) == 0 ? Larch : Oak);
                    m.Tri(p + h*Y, u + h*Y, v + h*Y, Tint(147, 99, 63, Finish.EndGrain));
                }
                m.Box(p + .068f*Y, new V(2*radius+.009f, .136f, 2*radius+.009f), Iron);
                V collar = p + (h - .21f)*Y;
                m.Box(collar, new V(2*radius+.011f, .067f, 2*radius+.011f), Iron);
                m.Cylinder(collar - X*radius, collar - X*(radius+.016f), .016f, 6, Brass);
            }

            foreach (int side in new[] { -1, 1 })
            {
                float z = 1.222f * side;
                Post(-1.378f, z, 1.365f, .081f);
                Post(-.155f, z, 3.026f, .085f);
                if (wide) Post(1.417f, z, 3.023f, .085f);
                m.Beam(o + new V(-.15f, 2.936f, z), o + new V(-1.657f, 3.239f, z), .129f, .135f, Oak);
                if (wide)
                    m.Box(o + new V(.63f, 2.919f, z), new V(1.63f, .125f, .116f), Oak);
                if (!near) continue;
                m.Beam(o + new V(-.165f, 2.29f, z), o + new V(-.91f, 3.09f, z), .083f, .092f, Larch);
                m.Beam(o + new V(-1.38f, .47f, z), o + new V(-.86f, .96f, z), .078f, .085f, Oak);
                if (wide)
                    m.Beam(o + new V(1.42f, 2.43f, z), o + new V(.946f, 2.9f, z), .09f, .092f, Oak);
                m.Box(o + new V(-.77f, .914f, z), new V(1.24f, .126f, .128f), Oak);
                m.Box(o + new V(-.77f, .212f, z), new V(1.24f, .115f, .082f), Dark);
            }
            m.Box(o + new V(-.158f, 2.933f, 0), new V(.137f, .135f, 2.61f), Oak);
            if (wide) m.Box(o + new V(1.425f, 2.952f, 0), new V(.134f, .116f, 2.606f), Oak);
        }

        static void Counter(PropMesh m, V o, bool near)
        {
            void Board(float x, float y, float z, float dx, float dy, float dz, Color32 c)
                => m.Box(o + new V(x, y, z), new V(dx, dy, dz), c);
            Board(-.765f, .934f, 0, 1.19f, .102f, 2.51f, Dark);
            Board(-.41f, 1.767f, 0, .521f, .092f, 2.677f, Larch);
            Board(-.087f, 1.349f, 0, .51f, .072f, 2.62f, Oak);
            int planks = near ? 5 : 1;
            for (int i = 0; i < planks; i++)
            {
                float dx = 1.21f / planks;
                Board(-1.357f + dx*(i+.5f), 1.025f, 0, dx-.004f, .084f, 2.566f, i%2 == 0 ? Larch : Oak);
                float dy = .694f / planks;
                Board(-.177f, 1.066f + dy*(i+.5f), 0, .075f, dy-.005f, 2.433f, i%2 == 0 ? Oak : Dark);
            }
            for (int i = 0; i < (near ? 2 : 1); i++)
            {
                float y = near ? 1.087f+.122f*i : 1.148f;
                float h = near ? .112f : .234f;
                Board(-1.304f, y, 0, .058f, h, 2.443f, i == 0 ? Oak : Larch);
                foreach (int s in new[] { -1, 1 })
                    Board(-.751f, y, 1.254f*s, 1.198f, h, .06f, Larch);
            }
            if (!near) return;
            Board(-.64f, 1.843f, 0, .05f, .086f, 2.665f, Oak);
            foreach (int s in new[] { -1, 1 })
            {
                Board(-.751f, 1.171f, .391f*s, 1.119f, .22f, .029f, Larch);
                m.Beam(o + new V(-.179f, 1.411f, s*1.11f), o + new V(-.538f, 1.738f, s*1.11f), .068f, .067f, Oak);
                Board(-.888f, .909f, 1.291f*s, .765f, .042f, .018f, Iron);
                for (int j = 0; j < 2; j++)
                {
                    float z = s * (j == 0 ? .392f : 1.065f);
                    Board(-1.34f, 1.114f, z, .018f, .279f, .052f, Iron);
                    foreach (float y in new[] { 1.043f, 1.218f })
                    {
                        V p = o + new V(-1.346f, y, z);
                        m.Cylinder(p, p - .012f*X, .011f, 5, Brass);
                    }
                }
            }
        }

        // A continuous sheet from one hem to the other. The front edge hangs
        // freely between the outriggers. The rear follows the long crossbeam.
        static void Canvas(PropMesh m, V o, bool near, bool wide, bool snow, bool red, bool cover, float halfSpan)
        {
            var linen = red ? Tint(149, 43, 39, Finish.Cloth) : cover ?
                Tint(172, 154, 122, Finish.Cloth) : Tint(217, 198, 162, Finish.Cloth);
            var trim = red ? Tint(219, 175, 111, Finish.Cloth) : Tint(61, 92, 97, Finish.Cloth);
            var profile = new System.Collections.Generic.List<(float x, float y, float sag)>();
            if (cover)
            {
                profile.Add((-1.51f, 1.038f, .052f));
                if (near) profile.Add((-1.53f, 1.122f, .05f));
                profile.Add((-1.535f, 1.391f, .058f));
                profile.Add((-1.425f, 1.496f, .048f));
                if (near) profile.Add((-1.057f, 1.648f, .067f));
                profile.Add((-.657f, 1.925f, .023f));
                profile.Add((-.381f, 1.944f, .044f));
                profile.Add((-.169f, 1.79f, .031f));
            }
            else
            {
                profile.Add((-1.699f, 2.902f, .191f));
                if (near)
                {
                    profile.Add((-1.69f, 2.93f, .191f));
                    profile.Add((-1.688f, 2.979f, .191f));
                    profile.Add((-1.704f, 3.241f, .171f));
                }
                profile.Add((-1.657f, 3.334f, .173f));
                if (near) profile.Add((-1.518f, 3.322f, .202f));
                profile.Add((-1.073f, 3.215f, .211f));
                if (near) profile.Add((-.673f, 3.132f, .129f));
                profile.Add((-.151f, 3.032f, .012f));
                if (wide)
                {
                    profile.Add((.618f, 3.012f, .066f));
                    profile.Add((1.453f, 3.042f, .018f));
                    if (near) profile.Add((1.569f, 2.995f, .032f));
                    profile.Add((1.696f, 2.748f, .023f));
                }
                else profile.Add((snow ? .229f : .111f, 2.921f, .023f));
            }
            int spans = near ? 20 : 6;
            int lip = cover ? 2 : near ? 4 : 1;
            int last = profile.Count - 1;
            V Point(int i, int j, bool outer)
            {
                var (x, y, sag) = profile[i];
                // Include both rafters in every LOD to keep the cloth in contact.
                float z = j == 0 ? -halfSpan : j == spans ? halfSpan :
                    Lerp(-1.222f, 1.222f, (float)(j-1) / (spans-2));
                float t = .5f + z/(2*halfSpan);
                float fold = Sin(PI * t * 10 + i*.19f) + .44f*Sin(PI*t*16 + .52f);
                float weight = Max(0, 1 - z*z / 1.52f);
                y -= sag*weight + .057f*Max(0, Abs(z)-1.25f)*5;
                if (i < lip || i == last)
                {
                    x += .014f*fold;
                    if (i < lip) y += .017f*fold;
                }
                else y += .011f*fold;
                if (outer && snow && i >= lip && i < last)
                    y += .024f + .036f*weight + .007f*Sin(3*z+4*x);
                return o + new V(x, y, z);
            }
            var outside = new V[last+1, spans+1];
            var inside = snow ? new V[last+1, spans+1] : outside;
            var normals = new V[last+1, spans+1];
            for (int i = 0; i <= last; i++)
            for (int j = 0; j <= spans; j++)
            {
                outside[i,j] = Point(i, j, true);
                if (snow) inside[i,j] = Point(i, j, false);
            }
            for (int i = 0; i <= last; i++)
            for (int j = 0; j <= spans; j++)
            {
                V along = outside[i,Min(j+1,spans)] - outside[i,Max(j-1,0)];
                V up = (outside[i,j] - outside[Max(i-1,0),j]).normalized;
                V over = (outside[Min(i+1,last),j] - outside[i,j]).normalized;
                normals[i,j] = V.Cross(along, up + over).normalized;
            }
            for (int i = 0; i < last; i++)
            for (int j = 0; j < spans; j++)
            {
                var color = near && i == 1 && !cover ? trim : linen;
                if (i == 0 || j == 0 || j == spans-1) color = Shade(color, .87f);
                else if (near && j%4 == 2) color = Shade(color, .975f);
                V a = outside[i,j], b = outside[i,j+1], c = outside[i+1,j+1], d = outside[i+1,j];
                V e = inside[i,j], f = inside[i,j+1], g = inside[i+1,j+1], h = inside[i+1,j];
                V na = normals[i,j], nb = normals[i,j+1], nc = normals[i+1,j+1], nd = normals[i+1,j];
                m.Quad(a, b, c, d, snow && i >= lip && i < last-1 ? Snow : color, na, nb, nc, nd);
                m.Quad(e, h, g, f, Shade(color, .84f), -na, -nd, -nc, -nb);
                if (snow && (j == 0 || j == spans-1) && i >= lip-1)
                {
                    if (i == lip-1)
                    {
                        if (j == 0) m.Tri(a, d, h, Snow);
                        else m.Tri(b, g, c, Snow);
                    }
                    else if (i == last-1)
                    {
                        if (j == 0) m.Tri(a, d, e, Snow);
                        else m.Tri(b, f, c, Snow);
                    }
                    else if (j == 0) m.Quad(a, d, h, e, Snow);
                    else m.Quad(b, f, g, c, Snow);
                }
            }
            if (!near) return;
            foreach (int sign in new[] { -1, 1 })
            {
                float z = sign * 1.222f;
                if (cover)
                {
                    m.Cylinder(o + new V(-1.535f, 1.113f, z), o + new V(-1.38f, .744f, z), .014f, 6, Cord);
                    continue;
                }
                for (int i = 0; i < 3; i++)
                {
                    V p = o + new V(-.155f, 2.658f + i*.025f, z);
                    m.Frustum(p, p + .026f*Y, .111f, .111f, 8, Cord, false);
                }
            }
        }

        static void Goods(PropMesh m, V o, bool near, bool red, bool snow)
        {
            Color32[] colors = { Tint(201, 139, 44, Finish.Produce), Tint(164, 51, 39, Finish.Produce),
                Tint(132, 155, 65, Finish.Produce) };
            var leaf = Tint(72, 102, 45, Finish.Produce);
            var rng = new System.Random(red ? 273 : snow ? 195 : 59);
            float Jitter() => (float)rng.NextDouble() - .5f;
            for (int bay = 0; bay < 3; bay++)
            {
                int kind = (bay + (red ? 1 : snow ? 2 : 0)) % 3;
                float z = (bay - 1)*.783f;
                if (!near)
                {
                    m.Sphere(o + new V(-.769f, 1.216f, z), new V(.533f, .23f, .37f), 6, 3, colors[kind]);
                    continue;
                }
                // Stagger the upper fruit into the hollows between the lower rows.
                for (int j = 0; j < 11; j++)
                {
                    bool top = j >= 9;
                    float x = top ? -1.004f + (j-9)*.336f : -1.111f + .338f*(j%3);
                    float y = top ? 1.359f : 1.193f;
                    float dz = top ? (j-9.5f)*.234f : (j/3-1)*.244f;
                    V p = o + new V(x + .037f*Jitter(), y, z + dz + .019f*Jitter());
                    float height = (kind == 0 ? .146f : .13f) + .014f*Jitter();
                    V size = new V(.148f + .016f*Jitter(), height, .119f + .008f*Jitter());
                    m.Sphere(p, size, top ? 11 : 8, 5, Shade(colors[kind], 1 + .208f*Jitter()));
                    if (!top) continue;
                    V stem = p + (height-.01f)*Y;
                    V tip = stem + new V(.045f*Jitter(), .056f, .042f*Jitter());
                    m.Frustum(stem, tip, .014f, .009f, 5, Dark);
                    V dir = new V(.063f*Jitter(), .023f, j == 9 ? -.091f : .091f);
                    V root = V.Lerp(stem, tip, .45f), mid = root + dir*.54f + Y*.009f;
                    V a = mid - X*.025f, b = mid + X*.025f;
                    m.Quad(root, a, root+dir, b, leaf);
                    m.Quad(root, b, root+dir, a, leaf);
                }
            }

            // Small stoneware preserves on the raised back shelf.
            for (int i = 0; i < 5; i++)
            {
                V p = o + new V(-.438f, 1.812f, -.92f + i*.31f + .033f*Jitter());
                var clay = i%2 == 0 ? Tint(143, 78, 52, Finish.Stone) : Tint(174, 142, 103, Finish.Stone);
                float h = .208f + .046f*Jitter();
                if (!near)
                {
                    m.Cylinder(p, p + Y*h, .107f, 5, clay);
                    continue;
                }
                m.Frustum(p, p + Y*(h-.076f), .095f, .121f, 9, clay, false);
                m.Frustum(p + Y*(h-.076f), p + Y*h, .121f, .067f, 9, clay, false);
                m.Cylinder(p + Y*h, p + Y*(h+.025f), .078f, 9, Dark);
                m.Frustum(p + Y*(h+.023f), p + Y*(h+.037f), .069f, .065f, 9, Cord);
            }
        }
    }
}
