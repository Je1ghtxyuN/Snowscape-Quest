using UnityEngine;
using static UnityEngine.Mathf;
using V = UnityEngine.Vector3;

namespace Snowscape.Props.Editor
{
    internal static class Campsite
    {
        static Color32 Tint(byte r, byte g, byte b, Finish finish)
            => new Color32(r, g, b, (byte)finish);

        static readonly V X = V.right, Y = V.up, Z = V.forward;
        static readonly Color32 Canvas = Tint(214, 193, 158, Finish.Cloth);
        static readonly Color32 Lining = Tint(140, 115, 85, Finish.Cloth);
        static readonly Color32 Binding = Tint(130, 94, 62, Finish.Leather);
        static readonly Color32 Rope = Tint(166, 130, 79, Finish.Rope);
        static readonly Color32 Snow = Tint(228, 237, 245, Finish.Snow);
        static readonly Color32 Ice = Tint(193, 207, 220, Finish.Snow);
        static readonly Color32 Pine = Tint(129, 83, 51, Finish.Wood);
        static readonly Color32 Ash = Tint(59, 52, 49, Finish.Stone);
        static readonly Color32 Char = Tint(40, 31, 26, Finish.Wood);
        static readonly Color32 Ember = Tint(171, 53, 22, Finish.Coal);
        const float Ridge = -.092f;

        internal static void Build(PropMesh m, string name, Mesh source, bool near)
        {
            if (name == "SnowyTent") Tent(m, near);
            else Fire(m, near);
        }

        // q runs downhill, t along the ridge. Both fly and doors share this
        // boundary, including the flare at the foot of the canvas.
        static V Fly(int side, float q, float t)
        {
            float length = 1.46f + .17f*q + .21f*q*q*q;
            float full = t*t;
            float fold = Sin(10*t+2*q) + .46f*Sin(21*t-4*q);
            float reach = q*(1.46f+.18f*full) - Sin(PI*q)*(.117f-.023f*fold) + .023f*fold*q;
            return new V(Ridge + side*reach, Lerp(1.676f+.063f*full, .034f, q),
                t*length - .015f);
        }

        static void Tent(PropMesh m, bool near)
        {
            int n = near ? 12 : 4;
            int rows = near ? 9 : 4;
            foreach (int s in new[] { -1, 1 })
            {
                // Advance along the ridge in opposite directions so both slopes face out.
                float T(int j) => s * (2f*j/n - 1);
                V Normal(float q, float t) => V.Cross(s*(Fly(s, q, t+.01f)-Fly(s, q, t-.01f)),
                    Fly(s, q+.01f, t)-Fly(s, q-.01f, t)).normalized;
                for (int j = 0; j < n; j++)
                {
                    float u = T(j), v = T(j+1);
                    for (int i = 0; i < rows; i++)
                    {
                        float p = (float)i/rows, q = (float)(i+1)/rows;
                        V a = Fly(s,p,u), b = Fly(s,p,v), c = Fly(s,q,v), d = Fly(s,q,u);
                        V na = Normal(p,u), nb = Normal(p,v), nc = Normal(q,v), nd = Normal(q,u);
                        var tint = i == rows-1 ? Lining : Canvas;
                        m.Quad(a,b,c,d,tint,na,nb,nc,nd);
                        m.Quad(a,d,c,b,Lining,-na,-nd,-nc,-nb);
                    }

                    V Drift(int k, float t)
                    {
                        float wave = .046f*Sin(t*5.3f+s) + .029f*Sin(t*12.7f);
                        switch (k)
                        {
                            case 0: return Fly(s,0,t) + Y*.069f;
                            case 1: return Fly(s,.146f+wave*.47f,t) + new V(s*.038f, .048f, 0);
                            case 2: return Fly(s,.284f+wave,t) + new V(s*.025f, .029f, 0);
                            case 3: return Fly(s,.299f+wave,t) - Y*.014f;
                            case 4: return Fly(s,.807f+wave,t) - Y*.026f;
                            case 5: return Fly(s,.839f+wave,t) + new V(s*.064f, .01f, 0);
                            case 6: return Fly(s,.954f,t) + new V(s*.234f, .064f, 0);
                            default:
                                float width = .278f + (1-t*t)*(s < 0 ? .305f : .159f);
                                return Fly(s,1,t) + new V(s*(width+wave), -.062f, t*.081f);
                        }
                    }
                    for (int i = 0; i < 7; i++)
                    {
                        if (i == 3) continue;
                        V a = Drift(i,u), b = Drift(i,v), c = Drift(i+1,v), d = Drift(i+1,u);
                        m.Quad(a,b,c,d,i == 2 ? Ice : Snow);
                        if (j == 0) m.Tri(a,d,Fly(s, i < 3 ? .23f : 1f, u), Ice);
                        if (j == n-1) m.Tri(c,b,Fly(s, i < 3 ? .23f : 1f, v), Ice);
                    }
                }
                if (near)
                {
                    // Reinforced seams on each bolt of canvas.
                    foreach (float t in new[] { -.971f, -.337f, .337f, .971f })
                    for (int i = 0; i < rows; i++)
                    {
                        float p = (float)i/rows, q = (float)(i+1)/rows;
                        V a = Fly(s,p,t) + Normal(p,t)*.006f;
                        V b = Fly(s,q,t) + Normal(q,t)*.006f;
                        V edge = Z*(s*.009f);
                        m.Quad(a-edge,a+edge,b+edge,b-edge,Lining);
                    }
                }
                Door(m,s,-1,near);
                Door(m,s,1,near);
                V foot = new V(Ridge, -.028f, 1.46f*s-.015f);
                V head = foot + 1.791f*Y;
                m.Frustum(foot,head,.069f,.055f,near ? 10 : 5,Pine);
                m.Frustum(head,head+.044f*Y,.066f,.048f,near ? 9 : 4,Snow);
                if (near)
                {
                    for (int i = 0; i < 4; i++)
                    {
                        V a = head - Y*(.082f + i*.028f);
                        m.Frustum(a-.027f*Y,a,.079f,.078f,9,Rope,false);
                    }
                }
            }
            m.Cylinder(new V(Ridge,1.616f,-1.55f), new V(Ridge,1.616f,1.52f), .052f, near ? 9 : 5, Pine);
            m.Box(new V(Ridge,.012f,0), new V(2.93f,.038f,3.32f),Tint(86,66,51,Finish.Leather));
            // These stakes are deliberately asymmetric in the source mesh.
            Guy(m,new V(2.544f,.206f,3.825f),near);
            Guy(m,new V(2.573f,.206f,-3.855f),near);
            Guy(m,new V(-3.149f,.206f,-3.614f),near);
            Guy(m,new V(-2.747f,.206f,3.825f),near);
        }

        static void Door(PropMesh m, int side, int end, bool near)
        {
            int rows = near ? 8 : 3, folds = near ? 6 : 2;
            V Point(int row, int col)
            {
                float q = (float)row/rows, t = (float)col/folds;
                V edge = Fly(side,q,end);
                V inner = new V(Ridge + side*(.08f*q + .264f*q*q*q), edge.y + .096f*q,
                    end*(1.315f+.216f*q*q)-.015f);
                V p = V.Lerp(inner,edge,t);
                p.z += end*.044f*Sin(t*PI*3)*q;
                return p;
            }
            for (int i = 0; i < rows; i++)
            for (int j = 0; j < folds; j++)
            {
                V a = Point(i,j), b = Point(i+1,j), c = Point(i+1,j+1), d = Point(i,j+1);
                if (side != end) (b,d) = (d,b);
                m.Quad(a,b,c,d,Canvas);
                m.Quad(a,d,c,b,Lining);
                if (j != 0 || !near) continue;
                V u = Point(i,0), v = Point(i+1,0);
                m.Frustum(u,v,.015f,.015f,5,Binding,false);
                if (i < 3) continue;
                V p = V.Lerp(u,v,.5f) + Z*(.012f*end);
                m.Cylinder(p,p+Z*(.009f*end),.012f,6,Tint(156,116,69,Finish.Brass));
            }
        }

        static void Guy(PropMesh m, V stake, bool near)
        {
            V lean = new V(stake.x,0,stake.z).normalized;
            V head = stake + Y*.122f + lean*.018f;
            m.Frustum(stake-Y*.374f-lean*.059f,head,.041f,.056f,near ? 8 : 4,Pine);
            if (near)
            {
                m.Frustum(head,head+.034f*Y,.061f,.047f,7,Snow);
                m.Cylinder(stake-.037f*Y,stake+.036f*Y,.072f,8,Rope);
            }
            V top = new V(Ridge,1.652f,Sign(stake.z)*1.46f-.015f);
            int n = near ? 7 : 2;
            V previous = top;
            for (int i = 1; i <= n; i++)
            {
                float t = (float)i/n;
                V next = V.Lerp(top,stake,t) - Y*(.49f*t*(1-t));
                m.Frustum(previous,next,.018f,.018f,near ? 6 : 4,Rope,false);
                if (near && i == n-1)
                {
                    V dir = (next-previous).normalized;
                    m.Cylinder(next-dir*.076f,next+dir*.056f,.032f,6,Pine);
                }
                previous = next;
            }
        }

        // Local XZ positions and peak heights of the twelve original stones.
        static readonly V[] Ring = {
            new V(-.602f,.26f,.29f), new V(-.531f,.273f,.554f), new V(-.227f,.268f,.704f),
            new V(.185f,.332f,.716f), new V(.507f,.303f,.512f), new V(.714f,.254f,.095f),
            new V(.628f,.319f,-.352f), new V(.406f,.273f,-.602f), new V(.037f,.28f,-.571f),
            new V(-.319f,.273f,-.677f), new V(-.6f,.301f,-.421f), new V(-.743f,.282f,-.048f)
        };

        static void Fire(PropMesh m, bool near)
        {
            var rng = new System.Random(801);
            float Noise() => (float)rng.NextDouble();
            for (int i = 0; i < Ring.Length; i++) Stone(m, i, near);
            m.Frustum(Y*.026f,Y*.143f,.613f,.558f,near ? 20 : 10,Ash);
            m.Frustum(Y*.142f,Y*.176f,.469f,.391f,near ? 18 : 9,Ember);
            // FireParticles sits below its parent light, slightly behind the centre.
            V heart = new V(.04f,.311f,-.151f);
            for (int i = 0; i < 3; i++)
            {
                float a = 2*PI*i/3+.3f;
                V radial = new V(Cos(a),0,Sin(a));
                V p = radial*.285f + Y*(.196f+.011f*i);
                V tangent = V.Cross(Y,radial);
                Log(m,p-.401f*tangent,p+.403f*tangent,.091f,near,false);
            }
            for (int i = 0; i < 5; i++)
            {
                float a = 2*PI*i/5 + .17f;
                V radial = new V(Cos(a),0,Sin(a));
                V basePoint = .482f*radial + Y*.157f;
                V end = heart + Y*(.216f + .097f*Noise()) + radial*.099f + .06f*Z;
                Log(m,basePoint,end,.086f+.018f*Noise(),near,true);
            }
            if (!near) return;
            for (int i = 0; i < 42; i++)
            {
                float a = 2.4f*i, r = Sqrt(Noise())*.48f;
                V p = new V(r*Cos(a), .173f+.043f*Noise()-.056f*r, r*Sin(a));
                float w = .028f + .038f*Noise();
                m.Sphere(p,new V(w,.034f,w*.8f),5,3,i%3 == 0 ? Ember : Ash);
            }
        }

        static void Stone(PropMesh m, int index, bool near)
        {
            var rng = new System.Random(390+index);
            float Noise() => (float)rng.NextDouble();
            V profile = Ring[index];
            V p = new V(profile.x,0,profile.z);
            float r = .225f + .023f*Noise();
            int sides = near ? 9 : 5;
            float angle = Noise()*PI;
            byte grey = (byte)(105 + 39*Noise());
            var stone = Tint(grey,(byte)(grey-2),(byte)(grey-5),Finish.Stone);
            var low = Tint((byte)(grey-12),(byte)(grey-13),(byte)(grey-12),Finish.Stone);
            V[] skirt = new V[sides], belt = new V[sides], crown = new V[sides];
            for (int j = 0; j < sides; j++)
            {
                float a = 2*PI*j/sides+angle;
                V v = new V(Cos(a),0,Sin(a))*r*(.91f+.20f*Noise());
                skirt[j] = p + v*.88f - Y*.049f;
                belt[j] = p + v + Y*(profile.y*(.29f+.31f*Noise()));
                crown[j] = p + v*(.44f+.36f*Noise()) + Y*(profile.y*(.71f+.24f*Noise()));
            }
            V cap = p + Y*profile.y + new V(.061f*Sin(index*5),0,.046f*Cos(index*3));
            for (int j = 0; j < sides; j++)
            {
                int k = (j+1)%sides;
                V a = (belt[j]-p).normalized, b = (belt[k]-p).normalized;
                V c = (a+Y).normalized, d = (b+Y).normalized;
                m.Quad(skirt[j],belt[j],belt[k],skirt[k],low,a-Y,a,b,b-Y);
                if (near)
                {
                    m.Quad(belt[j],crown[j],crown[k],belt[k],stone,a,c,d,b);
                    m.Tri(crown[j],cap,crown[k],stone,c,Y,d);
                }
                else m.Tri(belt[j],cap,belt[k],stone,a,Y,b);
            }
        }

        static void Log(PropMesh m, V a, V b, float r, bool near, bool hot)
        {
            if (!near)
            {
                m.Frustum(a,b,r,.83f*r,5,Char);
                return;
            }
            V w = (b-a).normalized;
            V u = V.Cross(w,Y).normalized, v = V.Cross(w,u);
            // Split bark, uneven burn front and a crumbling charred end.
            const int count = 11;
            var rings = new V[4,count];
            var dirs = new V[count];
            float phase = a.x*8 + a.z*5;
            for (int i = 0; i < count; i++)
            {
                float angle = 2*PI*i/count;
                float split = Sin(phase+i*7.91f);
                dirs[i] = u*Cos(angle) + v*Sin(angle);
                V offset = dirs[i]*r*(.967f + .092f*split);
                rings[0,i] = a + offset;
                rings[1,i] = V.Lerp(a,b,.339f+.129f*split) + offset*.982f;
                rings[2,i] = V.Lerp(a,b,.742f-.084f*split) + offset*.924f;
                rings[3,i] = b + offset*(.731f+.092f*Cos(3*i)) + w*(.037f*split);
            }
            V core = b - w*.027f;
            for (int i = 0; i < count; i++)
            {
                int j = (i+1)%count;
                var bark = i%3 == 1 ? Tint(69,45,32,Finish.Wood) : Tint(88,58,39,Finish.Wood);
                for (int k = 0; k < 3; k++)
                {
                    Color32 tone = k == 0 ? bark : k == 1 ? Char : i%3 == 0 ? Ash : Char;
                    V p = rings[k,i], q = rings[k,j], s = rings[k+1,i], t = rings[k+1,j];
                    m.Quad(p,q,t,s,tone,dirs[i],dirs[j],dirs[j],dirs[i]);
                    if (k != 1 || i%2 == 0) continue;
                    V outwards = dirs[i]*.002f;
                    m.Tri(p+outwards,V.Lerp(s,t,.14f)+outwards,s+outwards,hot && i%3 != 0 ? Ember : Ash);
                }
                V ap = rings[0,i], aq = rings[0,j];
                V ip = V.Lerp(a,ap,.84f), iq = V.Lerp(a,aq,.84f);
                m.Quad(ap,ip,iq,aq,bark);
                m.Tri(a,iq,ip,i == 4 ? Char : Tint(147,102,66,Finish.EndGrain));
                V bp = rings[3,i], bq = rings[3,j];
                V cp = V.Lerp(core,bp,.66f), cq = V.Lerp(core,bq,.66f);
                m.Quad(bp,bq,cq,cp,i%4 == 0 ? Ash : Char);
                m.Tri(core,cp,cq,hot && i%4 != 1 ? Ember : Char);
            }
        }
    }
}
