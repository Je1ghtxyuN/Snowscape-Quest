using UnityEngine;
using static UnityEngine.Mathf;
using V = UnityEngine.Vector3;

namespace Snowscape.Props.Editor
{
    internal static class Jetty
    {
        static readonly V X = V.right, Y = V.up, Z = V.forward;
        static readonly Color32 Beam = new Color32(103, 74, 55, (byte)Finish.Wood);
        static readonly Color32 Deck = new Color32(145, 108, 77, (byte)Finish.Wood);
        static readonly Color32 End = new Color32(123, 90, 65, (byte)Finish.EndGrain);
        static readonly Color32 Iron = new Color32(76, 69, 61, (byte)Finish.Iron);
        static readonly Color32 Rope = new Color32(169, 134, 87, (byte)Finish.Rope);
        static readonly Color32 Snow = new Color32(230, 239, 247, (byte)Finish.Snow);

        internal static void Build(PropMesh m, string name, Mesh source, bool near)
        {
            if (name == "SnowyPierStart")
            {
                // The landing has two distinct pitches. Endpoints are on the walking
                // surface, so board thickness and bevels only extend downwards.
                V toe = new V(0,.042f,-2.8564f), knee = new V(0,.792f,-1.50f);
                V crest = new V(0,1.133f,.014f), landing = new V(0,1.133f,2.8564f);
                Span(m, near, toe, knee, 4, 0);
                Span(m, near, knee, crest, 4, 4);
                Span(m, near, crest, landing, 7, 8);
                Pile(m, near, -1.061f, -1.477f, 1.112f, .147f);
                Pile(m, near,  1.099f, -1.477f, 1.112f, .147f);
                Pile(m, near, -1.011f, .020f, 1.409f, .147f);
                Pile(m, near,   .986f, .034f, 1.452f, .147f);
                Pile(m, near, -1.009f, 2.59f, 1.453f, .147f);
                Pile(m, near,   .972f, 2.604f, 1.409f, .147f);
                return;
            }

            bool tall = name == "SnowyPierPole";
            Span(m, near, new V(0,1.133f,-1.034f), new V(0,1.133f,1.3786f), 6, 15);
            Pile(m, near, -1.011f, 1.112f, tall ? 1.431f : 1.398f, .133f);
            Pile(m, near, 1.095f, 1.126f, tall ? 4.338f : 1.356f, .133f);
            if (tall) Arm(m, near);
        }

        static Color32 Tone(Color32 c, float k) => new Color32(
            (byte)(k*c.r),(byte)(k*c.g),(byte)(k*c.b),c.a);

        // A chamfered cross section gives the boards a narrow highlight at each seam.
        static void Timber(PropMesh m, bool near, V a, V b, V across,
            float width, float depth, Color32 tint)
        {
            V up = V.Cross((b-a).normalized, across);
            if (!near)
            {
                m.Box((a+b)*.5f, new V(width,depth,(b-a).magnitude),
                    Quaternion.LookRotation(b-a,up), tint);
                return;
            }
            float bevel = Min(width, depth)*.122f;
            V r = across*(width*.5f), h = up*(depth*.5f);
            V x = r-bevel*across, y = h-bevel*up;
            V[] corners = { -x-h, x-h, r-y, r+y, x+h, -x+h, -r+y, -r-y };
            for (int i = 0; i < 8; i++)
            {
                V p = corners[i], q = corners[(i+1)%8];
                m.Quad(a+p,a+q,b+q,b+p, i == 0 ? Tone(tint,.87f) : tint);
                if (i < 1 || i == 7) continue;
                m.Tri(a+corners[0],a+q,a+p,End);
                m.Tri(b+corners[0],b+p,b+q,End);
            }
        }

        static void Span(PropMesh m, bool near, V start, V end, int count, int first)
        {
            V step = (end-start)/count, along = step.normalized;
            V normal = V.Cross(along, X);
            bool ramp = first < 8;
            for (int side = -1; side <= 1; side += 2)
            {
                float x = ramp ? 1.022f*side : side < 0 ? -1.006f : .973f;
                V offset = X*x-.159f*normal;
                float overlap = first == 15 ? (side < 0 ? .3446f : .22f) : 0;
                float inset = ramp ? 0 : .186f;
                Timber(m,near,start+offset-overlap*Z,end+offset-inset*Z,X,
                    ramp ? .108f : .169f,.205f,Beam);
            }

            for (int i = 0; i < count; i++)
            {
                int k = i+first;
                V top = start + step*(i+.5f) + normal*(.004f*Sin(k*2.32f));
                V center = top-.033f*normal;
                float left = -1.217f+.021f*Sin(k*4.176f);
                float right = 1.196f+.019f*Cos(k*2.63f);
                float width = step.magnitude-.012f;
                Color32 color = Tone(Deck,.977f+.093f*Sin(1.79f*k));
                Timber(m,near,center+left*X,center+right*X,-along,width,.066f,color);
                for (int side = -1; side <= 1; side += 2)
                {
                    float x = ramp ? 1.022f*side : side < 0 ? -1.006f : .973f;
                    if (near)
                    {
                        for (int j = -1; j <= 1; j += 2)
                        {
                            V p = top+X*(x+.013f*Sin(k*5.34f+j))+along*(j*width*.293f);
                            m.Frustum(p-.002f*normal,p+.005f*normal,.015f,.011f,6,Iron);
                        }
                        // A short drying check in the end of the grain.
                        V split = top + X*(side < 0 ? left : right) +
                            along*(.093f*Cos(k*3.6f+side)) + normal*.0011f;
                        m.Tri(split,split-side*.006f*along,
                            split-X*(side*(.108f+.067f*Cos(3.3f*k))),Tone(Beam,.56f));
                    }
                    float gust = Sin(1.52f*k+side);
                    if (gust < -.30f) continue;
                    V at = top+X*(side*(.922f-.143f*gust));
                    Drift(m,near,at,X,along,.222f+.166f*gust,width*.449f,.036f+.019f*gust,k);
                }
            }
        }

        // Localised wind-packed patches leave a worn path through the middle.
        static void Drift(PropMesh m, bool near, V at, V u, V v, float rx, float rz,
            float height, int seed)
        {
            V up = V.Cross(v,u);
            int sides = near ? 12 : 6;
            V peak = at+up*height;
            V Rim(int i)
            {
                float angle = 2*PI*(i%sides)/sides;
                float scale = .94f+.075f*Sin(3*angle+seed)+.056f*Cos(5*angle);
                return scale*(u*(rx*Cos(angle))+v*(rz*Sin(angle)));
            }
            for (int i = 0; i < sides; i++)
            {
                V a = Rim(i), b = Rim(i+1);
                V p = at+a-.004f*up, q = at+b-.004f*up;
                if (!near)
                {
                    m.Tri(peak,q,p,Snow,up,up,up);
                    continue;
                }
                V r = at+a*.82f+up*(height*.68f), s = at+b*.82f+up*(height*.68f);
                V na = (up+.31f*a.normalized).normalized, nb = (up+.31f*b.normalized).normalized;
                m.Tri(peak,s,r,Snow,up,nb,na);
                m.Quad(r,s,q,p,Snow,na,nb,(up+b.normalized).normalized,(up+a.normalized).normalized);
            }
        }

        static void Pile(PropMesh m, bool near, float x, float z, float top, float r)
        {
            V head = new V(x,top-.065f,z);
            Timber(m,near,new V(x,-1.0136f,z),head,X,2*r,2*r,Beam);
            m.Sphere(head+Y*.004f, new V(r*1.139f,.061f,r*1.16f),
                near ? 10 : 6, near ? 5 : 3, Snow);
            if (near)
            {
                V tie = head-Y*(top>2 ? 2.953f : .084f);
                Binding(m,tie,X,Z,r,3);
            }
        }

        // A cord follows the eight faces of the squared post. Adjacent turns share
        // one continuous helix, with the hidden half of each strand embedded in wood.
        static void Binding(PropMesh m, V center, V u, V v, float radius, int turns)
        {
            V axis = V.Cross(v,u);
            V[] ring = { -u-.75f*v, -.75f*u-v, .75f*u-v, u-.75f*v,
                u+.75f*v, .75f*u+v, -.75f*u+v, -u+.75f*v };
            V Point(int i) => center+radius*ring[i%8]+axis*((i*.125f-turns*.5f)*.024f);
            for (int i = 0; i < turns*8; i++)
            {
                V a = Point(i), b = Point(i+1), gap = .013f*axis;
                V p = a+.016f*ring[i%8], q = b+.016f*ring[(i+1)%8];
                m.Quad(a-gap,p,q,b-gap,Rope);
                m.Quad(p,a+gap,b+gap,q,Tone(Rope,.85f));
            }
        }

        static void Arm(PropMesh m, bool near)
        {
            V root = new V(1.12f,4.059f,1.120f), tip = new V(-.490f,4.059f,1.184f);
            V along = (root-tip).normalized, across = V.Cross(along,Y);
            Timber(m,near,tip,root,-across,.174f,.172f,Beam);
            V brace = new V(1.045f,3.238f,1.126f);
            V joint = new V(.244f,4.030f,1.155f);
            Timber(m,near,brace,joint,V.Cross(Y,joint-brace).normalized,.117f,.116f,Deck);
            Drift(m,near,(root+tip)*.5f+Y*.086f,along,across,.772f,.091f,.044f,9);
            if (!near) return;
            Binding(m,tip+.142f*along,Y,across,.087f,4);
            Binding(m,new V(1.095f,3.856f,1.126f),X,Z,.133f,4);
            foreach (V p in new[] {joint,brace,root-.025f*along})
            {
                float r = p == joint ? .09f : .144f;
                m.Cylinder(p-Z*r,p+Z*r,.039f,10,Iron);
                m.Cylinder(p-Z*(r+.013f),p+Z*(r+.013f),.023f,6,Tone(Iron,1.35f));
            }
        }
    }
}
