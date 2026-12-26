using UnityEngine;
using static UnityEngine.Mathf;
using V = UnityEngine.Vector3;

namespace Snowscape.Props.Editor
{
    internal static class Village
    {
        static readonly V X = V.right, Y = V.up, Z = V.forward;
        static readonly Color32 Timber = new Color32(129, 88, 58, (byte)Finish.Wood);
        static readonly Color32 Heart = new Color32(162, 119, 78, (byte)Finish.EndGrain);
        static readonly Color32 Check = new Color32(61, 40, 29, (byte)Finish.Wood);
        static readonly Color32 Iron = new Color32(66, 62, 57, (byte)Finish.Iron);
        static readonly Color32 Snow = new Color32(232, 241, 249, (byte)Finish.Snow);
        static readonly Color32 Cord = new Color32(175, 137, 87, (byte)Finish.Rope);
        static readonly Color32 Granite = new Color32(136, 132, 125, (byte)Finish.Stone);

        internal static void Build(PropMesh m, string name, Mesh source, bool near)
        {
            switch (name)
            {
                case "SnowyWell":
                    Masonry(m, near);
                    Windlass(m, near);
                    break;
                case "WoodenPole1":
                    Post(m, new V(0, 0, -.057f), new V(0, 2.80f, .058f), .149f, near);
                    break;
                case "SnowySignpost":
                    Sign(m, near);
                    break;
            }
        }

        static Color32 Shade(Color32 c, float k) => new Color32((byte)Min(255, k*c.r),
            (byte)Min(255, k*c.g), (byte)Min(255, k*c.b), c.a);

        static V Radial(float a) => new V(Cos(a), 0, Sin(a));

        // Profiles wind from +X towards +Z. Keep the cut faces separate from the grain.
        static void Join(PropMesh m, V[] bottom, V[] top, Color32 color)
        {
            for (int i = 0; i < bottom.Length; i++)
            {
                int j = (i + 1) % bottom.Length;
                m.Quad(bottom[i], top[i], top[j], bottom[j], color);
            }
        }

        static void Cap(PropMesh m, V[] bottom, V[] top, Color32 color)
        {
            for (int i = 1; i < top.Length - 1; i++)
            {
                m.Tri(top[0], top[i+1], top[i], color);
                m.Tri(bottom[0], bottom[i], bottom[i+1], color);
            }
        }

        static void Post(PropMesh m, V foot, V head, float r, bool near)
        {
            V u = Radial(-.087f), v = V.Cross(u, Y);
            V[] Section(V c, float w)
            {
                V a = u*w, b = v*w;
                if (!near) return new[] {c-a-b, c+a-b, c+a+b, c-a+b};
                return new[] {c-.83f*a-b, c+.85f*a-b, c+a-.86f*b, c+a+.78f*b,
                    c+.79f*a+b, c-.88f*a+b, c-a+.84f*b, c-a-.82f*b};
            }
            V[] low = Section(foot, r), high = Section(head, r*.95f);
            if (near)
            {
                V[] shoulder = Section(V.Lerp(foot, head, .92f), r*.98f);
                for (int i = 0; i < high.Length; i++)
                    high[i].y -= r*(.09f + .36f*(1 + Sin(i*1.8f)));
                Join(m, low, shoulder, Timber);
                Join(m, shoulder, high, Shade(Timber, 1.08f));
                for (int i = 0; i < 4; i++)
                {
                    int j = 2*i;
                    float t = .47f+.26f*Cos(i*2.7f);
                    V Point(float h, float f) => V.Lerp(V.Lerp(low[j], low[j+1], f),
                        V.Lerp(shoulder[j], shoulder[j+1], f), h) +
                        (V.Lerp(low[j], low[j+1], .5f)-foot).normalized*.0016f;
                    V p = Point(.46f, t), q = Point(.46f, t+.037f);
                    m.Tri(Point(.19f, t+.013f), p, q, Check);
                    m.Tri(p, Point(.56f+.31f*Abs(Sin(i)), t-.036f), q, Check);
                }
            }
            else Join(m, low, high, Timber);
            Cap(m, low, high, Heart);
            m.Sphere(head-.23f*r*Y, new V(1.08f*r, .55f*r, 1.12f*r),
                near ? 12 : 6, near ? 6 : 3, Snow);
        }

        static void Masonry(PropMesh m, bool near)
        {
            var rng = new System.Random(1781);
            float Jitter(float amplitude) => amplitude*(2*(float)rng.NextDouble()-1);
            const float circle = 2*PI;
            int n = near ? 32 : 14;
            // A recessed core closes the mortar joints. Continue the original shaft below grade.
            for (int i = 0; i < n; i++)
            {
                float a = i*circle/n, b = (i+1)*circle/n;
                V p = Radial(a), q = Radial(b);
                float bore = near ? .944f : .864f;
                m.Quad(bore*p-3.135f*Y, bore*q-3.135f*Y, bore*q+1.32f*Y, bore*p+1.32f*Y,
                    Shade(Granite, .39f));
                if (near)
                    m.Quad(1.22f*p, 1.22f*p+1.32f*Y, 1.22f*q+1.32f*Y, 1.22f*q,
                        Shade(Granite, .59f));
                else
                    for (int row = 0; row < 4; row++)
                    {
                        float r = 1.335f;
                        V y = Y*(row*.307f), h = Y*(row == 3 ? .46f : .307f);
                        m.Quad(r*p+y, r*p+y+h, r*q+y+h, r*q+y,
                            Shade(Granite, .96f+.1f*Sin(3*i+row*7)));
                    }

                V[] Drift(float t)
                {
                    V dir = Radial(t);
                    float h = 1.52f+.025f*Sin(5*t)+.014f*Cos(9*t);
                    float skirt = 1.31f+.046f*Cos(t*8);
                    return new[] {dir*.875f+1.30f*Y, dir*.84f+(h-.056f)*Y,
                        dir*1.1f+h*Y, dir*1.37f+(h-.06f)*Y, dir*1.376f+skirt*Y};
                }
                V[] left = Drift(a), right = Drift(b);
                m.Quad(left[4], right[4], right[0], left[0], Shade(Snow,.88f));
                V Normal(V dir, int j) => (Y+dir*(j-2)*.83f).normalized;
                for (int j = 0; j < 4; j++)
                    m.Quad(left[j], right[j], right[j+1], left[j+1], Snow,
                        Normal(p,j), Normal(q,j), Normal(q,j+1), Normal(p,j+1));
            }
            // The paved streets continue under the well. Keep the water above the
            // highest paving stone and below the bucket, within the inner lining.
            m.Cylinder(.53f*Y, .56f*Y, .96f, n, new Color32(31, 57, 64, (byte)Finish.Water));
            if (!near) return;

            // Bond successive courses by offsetting their joints. Uneven outer arrises
            // catch light along individual stones even when the sun is low.
            for (int row = 0; row < 4; row++)
            {
                int count = row == 3 ? 11 : 13;
                float step = circle/count, start = row*step*.47f;
                for (int i = 0; i < count; i++)
                {
                    float end = (i+1+row*.47f)*step + (i == count-1 ? 0 : Jitter(.041f));
                    float r = (row == 3 ? 1.36f : 1.337f)+Jitter(.017f);
                    float y = row*.307f + .004f;
                    float h = (row == 3 ? .442f : .296f) + Jitter(.008f);
                    float chip = .026f+Jitter(.012f);
                    V[] Block(float height, float bevel)
                    {
                        float a = start+.004f+bevel*.55f, b = end-.004f-bevel*.55f;
                        V c = Y*height;
                        return new[] {c+Radial(a)*(r-chip-bevel), c+Radial(a+chip)*(r-bevel),
                            c+Radial(b-chip)*(r-bevel), c+Radial(b)*(r-chip-bevel),
                            c+Radial(b)*(.86f+bevel), c+Radial(a)*(.86f+bevel)};
                    }
                    V[] lo = Block(y, .023f), lower = Block(y+chip, 0);
                    V[] hi = Block(y+h, .026f), upper = Block(y+h-chip, 0);
                    Color32 tint = Shade(i%4 == 1 ? new Color32(127,130,131,(byte)Finish.Stone)
                        : Granite, 1+Jitter(.15f));
                    Join(m, lo, lower, Shade(tint,.8f));
                    Join(m, lower, upper, tint);
                    Join(m, upper, hi, Shade(tint,1.06f));
                    Cap(m, lo, hi, tint);
                    start = end;
                }
            }
        }

        static void Windlass(PropMesh m, bool near)
        {
            V axis = Y*3.178f+Z*.068f;
            for (int side = -1; side <= 1; side += 2)
            {
                V head = new V(side*1.079f, 3.47f, side < 0 ? .12f : .03f);
                Post(m, new V(side*1.057f, .983f, .023f), head, .134f, near);
                if (!near) continue;
                V bearing = axis+side*1.185f*X;
                m.Cylinder(bearing, bearing+side*.048f*X, .118f, 12, Iron);
                m.Cylinder(axis+side*.196f*X, axis+side*.224f*X, .17f, 14, Iron);
                V boot = V.Lerp(new V(side*1.057f, .983f, .023f), head, .251f);
                m.Box(boot, new V(.28f,.084f,.28f), Quaternion.Euler(0,5,0), Iron);
                m.Cylinder(boot+.13f*Z, boot+.16f*Z, .023f, 6, Shade(Iron,1.6f));
            }
            m.Cylinder(axis-1.26f*X, axis+1.26f*X, .085f, near ? 14 : 6, Timber);
            m.Cylinder(axis-.201f*X, axis+.201f*X, near ? .119f : .144f, near ? 12 : 6, Cord);
            V line = axis+.132f*Z+.179f*X;
            V hook = line-(line.y-2.012f)*Y;
            m.Cylinder(line, hook, .018f, near ? 7 : 4, Cord);
            V basePoint = hook-.736f*Y;
            if (!near)
            {
                m.Frustum(basePoint, basePoint+.451f*Y, .183f, .239f, 7, Timber);
                m.Cylinder(hook, basePoint+.43f*Y, .023f, 4, Iron);
                return;
            }
            V crank = axis+1.25f*X, grip = crank-.305f*Y+.192f*Z;
            m.Beam(crank, grip, .043f, .058f, Iron);
            m.Cylinder(grip-.027f*X, grip+.127f*X, .033f, 9, Heart);
            m.Cylinder(crank, crank+.039f*X, .057f, 8, Shade(Iron,1.5f));

            // One continuous winding ends at the tangent of the plumb line.
            const int turns = 10, segments = 12;
            V[] Wrap(int i)
            {
                float a = i*2*PI/segments;
                V r = Z*Cos(a)-Y*Sin(a);
                V center = axis+X*Lerp(-.179f,.179f,(float)i/(turns*segments))+.132f*r;
                return new[] {center-.019f*X, center+.018f*r, center+.019f*X};
            }
            for (int i = 0; i < turns*segments; i++)
            {
                V[] a = Wrap(i), b = Wrap(i+1);
                m.Quad(a[0], b[0], b[1], a[1], Cord);
                m.Quad(a[1], b[1], b[2], a[2], Shade(Cord,.91f));
            }

            V lip = basePoint+.45f*Y;
            m.Cylinder(basePoint, basePoint+.032f*Y, .182f, 12, Check);
            m.Cylinder(hook-.036f*Y, hook+.054f*Y, .031f, 8, Shade(Cord,.82f));
            for (int i = 0; i < 12; i++)
            {
                V a = Radial(i*PI/6), b = Radial((i+1)*PI/6);
                Color32 tint = Shade(Timber,1.1f+.16f*Sin(i*4f));
                m.Quad(basePoint+.18f*a, lip+.234f*a, lip+.234f*b, basePoint+.18f*b, tint);
                m.Quad(basePoint+.16f*b, lip+.211f*b, lip+.211f*a, basePoint+.16f*a, Check);
                m.Quad(lip+.211f*a, lip+.211f*b, lip+.234f*b, lip+.234f*a, Heart);
                float t = PI*i/12;
                V Bail(float phi) => lip-.042f*Y+.242f*Cos(phi)*X+.327f*Sin(phi)*Y;
                m.Cylinder(Bail(t), Bail(t+PI/12), .012f, 5, Iron);
            }
            foreach (float y in new[] {.06f,.36f})
            {
                float r = .187f+.12f*y;
                m.Frustum(basePoint+y*Y,basePoint+(y+.048f)*Y,r,r+.006f, 12, Iron, false);
            }
            foreach (int side in new[] {-1,1})
            {
                V pivot = lip-.042f*Y;
                m.Cylinder(pivot+.218f*side*X, pivot+.259f*side*X, .024f, 6, Iron);
            }
        }

        static void Sign(PropMesh m, bool near)
        {
            Post(m, new V(.056f,0,-.10f), new V(.056f,1.71f,-.031f), .091f, near);
            // Local X follows the board's original skew. The pointed end faces -X in Unity.
            V u = Radial(.145f), n = V.Cross(u,Y);
            V origin = new V(.002f,1.442f,.066f);
            V Point(float x, float y, float z) => origin+u*x+Y*y+n*z;
            V[] Board(float d, float trim)
            {
                return new[] {Point(-.640f+trim, .003f,d), Point(-.337f,-.186f+trim,d),
                    Point(.628f-trim,-.174f+trim,d), Point(.635f-trim,.178f-trim,d),
                    Point(-.339f,.184f-trim,d)};
            }
            Color32 oak = new Color32(152, 97, 56, (byte)Finish.Wood);
            V[] front = Board(.031f,.009f), back = Board(-.031f,.009f);
            m.Quad(front[1], front[2], front[3], front[4], oak);
            m.Quad(back[4], back[3], back[2], back[1], oak);
            m.Tri(front[0], front[1], front[4], oak);
            m.Tri(back[0], back[4], back[1], oak);
            if (near)
            {
                V[] a = Board(-.02f,0), b = Board(.02f,0);
                Join(m, a, back, Heart);
                Join(m, b, a, Shade(oak,.84f));
                Join(m, front, b, Heart);
            }
            else Join(m, front, back, Heart);

            int count = near ? 20 : 5;
            V[] Crest(float t)
            {
                float x = Lerp(-.643f,.644f,t);
                float y = .171f-.168f*Clamp01((-.333f-x)/.31f);
                float h = .068f+.015f*Sin(t*16)+.013f*Cos(t*23);
                float drop = .008f+.012f*Cos(t*31);
                return new[] {Point(x,y-drop,-.042f), Point(x,y+h*.77f,-.046f),
                    Point(x,y+h,.006f), Point(x,y+h*.65f,.054f), Point(x,y-drop,.043f)};
            }
            for (int i = 0; i < count; i++)
            {
                V[] a = Crest((float)i/count), b = Crest((i+1f)/count);
                Join(m, b, a, Snow);
            }
            Cap(m, Crest(1), Crest(0), Snow);

            Color32 ivory = new Color32(224, 202, 153, (byte)Finish.Wood);
            foreach (int side in new[] {-1,1})
            {
                V At(float x, float y, float d) => Point(x,y,side*d);
                void Inlay(float x0, float y0, float x1, float y1, float w)
                {
                    V a = At(x0,y0,.034f), b = At(x1,y1,.034f);
                    V cross = V.Cross(side*n,(b-a).normalized);
                    V offset = .0024f*side*n;
                    if (near) m.Quad(a-cross*w,b-cross*w,b+cross*w,a+cross*w, Check);
                    V rim = cross*(w-.005f);
                    m.Quad(a+offset-rim,b+offset-rim,b+offset+rim,a+offset+rim, ivory);
                }
                // A cut trail blaze and two peaks, readable from either approach.
                Inlay(-.508f,0,-.32f,.104f,.021f);
                Inlay(-.508f,0,-.32f,-.104f,.021f);
                Inlay(-.482f,0,-.047f,0,.018f);
                Inlay(.165f,-.082f,.305f,.084f,.014f);
                Inlay(.305f,.084f,.439f,-.082f,.014f);
                Inlay(.387f,-.019f,.447f,.045f,.013f);
                Inlay(.447f,.045f,.557f,-.082f,.013f);
                Inlay(.155f,-.082f,.564f,-.082f,.014f);
                if (!near) continue;
                foreach (float y in new[] {-.095f,.095f})
                {
                    m.Cylinder(At(.055f,y,.029f), At(.055f,y,.037f), .026f, 10, Iron);
                    m.Frustum(At(.055f,y,.037f), At(.055f,y,.047f), .017f, .013f, 6,
                        Shade(Iron,1.6f));
                }
            }
        }
    }
}
