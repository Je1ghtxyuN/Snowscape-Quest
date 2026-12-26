using UnityEngine;
using static UnityEngine.Mathf;
using C = UnityEngine.Color32;
using V = UnityEngine.Vector3;

namespace Snowscape.Props.Editor
{
    internal static class Cooperage
    {
        private static readonly V X = V.right, Y = V.up, Z = V.forward;
        private static readonly C Oak = new C(149, 100, 62, (byte)Finish.Wood);
        private static readonly C Ash = new C(164, 125, 85, (byte)Finish.Wood);
        private static readonly C Frame = new C(114, 74, 47, (byte)Finish.Wood);
        private static readonly C End = new C(141, 103, 71, (byte)Finish.EndGrain);
        private static readonly C Seam = new C(62, 43, 33, (byte)Finish.Wood);
        private static readonly C Iron = new C(66, 67, 65, (byte)Finish.Iron);
        private static readonly C Edge = new C(109, 106, 97, (byte)Finish.Iron);
        private static readonly C Snow = new C(229, 239, 248, (byte)Finish.Snow);

        private static C Shade(C c, float s) => new C((byte)(c.r*s), (byte)(c.g*s), (byte)(c.b*s), c.a);

        internal static void Build(PropMesh m, string name, Mesh source, bool near)
        {
            if (name == "SnowyBarrels3")
            {
                // The FBX has an offset root. Work from the bounds of the imported mesh,
                // preserving the offsets along the axis as well as the uneven stack.
                V pivot = source.bounds.center;
                Cask(m, pivot + new V(-.0116f, -.459f, -.4657f), -1, near);
                Cask(m, pivot + new V(.0349f, -.459f, .5617f), 1, near);
                Cask(m, pivot + new V(.0306f, .4163f, .0972f), 2, near);
            }
            else if (name == "SnowyBarrel1")
                Cask(m, Y*.595f, 0, near);
            else
                Cart(m, name == "SnowyCart", near);
        }

        private static float Radius(float t) => .521f - .126f*t*t;

        private static void Cask(PropMesh m, V center, int pose, bool near)
        {
            bool standing = pose == 0;
            V axis = standing ? Y : X, radial = standing ? Z : Y, tangent = standing ? X : Z;
            V Ray(float a) => radial*Cos(a) + tangent*Sin(a);
            int count = near ? 18 : 10;
            float step = PI*2/count, phase = pose*.77f;
            C oak = pose == -1 ? Ash : pose == 1 ? Shade(Oak, .87f) : Oak;

            for (int i = 0; i < count; i++)
            {
                float a = i*step + phase, b = a + step;
                V r0 = Ray(a), r1 = Ray(b);
                C color = Shade(oak, .97f + .082f*Sin(5.71f*i+phase) + .06f*Cos(i*2.53f));
                if (!near)
                {
                    // Painted bands replace the proud metal lips and stave bevels.
                    float[] levels = { -.595f, -.29f, -.217f, .217f, .29f, .595f };
                    V Point(V r, float t) => center + axis*t + r*(Radius(t) + .012f);
                    for (int k = 1; k < levels.Length; k++)
                    {
                        float l = levels[k-1], h = levels[k];
                        m.Quad(Point(r0,l), Point(r1,l), Point(r1,h), Point(r0,h), k == 2 || k == 4 ? Iron : color);
                    }
                    V top = center + axis*.595f, bottom = center - axis*.595f;
                    m.Tri(top, Point(r0,.595f), Point(r1,.595f), oak);
                    m.Tri(bottom, Point(r1,-.595f), Point(r0,-.595f), oak);
                    continue;
                }

                // Each stave shares the bottom of its V-shaped seam with the next one.
                V left = Ray(a+.011f), right = Ray(b-.011f);
                for (int k = 0; k < 4; k++)
                {
                    float l = (k-2)*.2975f, h = (k-1)*.2975f;
                    V p = center + axis*l, q = center + axis*h;
                    float u = Radius(l), v = Radius(h);
                    m.Quad(p+left*u, p+right*u, q+right*v, q+left*v, color);
                    m.Quad(p+r0*(u-.010f), p+left*u, q+left*v, q+r0*(v-.010f), Seam);
                    m.Quad(p+right*u, p+r1*(u-.010f), q+r1*(v-.010f), q+right*v, Shade(color,.66f));
                }
                for (int sign = -1; sign <= 1; sign += 2)
                {
                    V u = sign > 0 ? r0 : r1, v = sign > 0 ? r1 : r0;
                    V edge = center + axis*(sign*.595f), head = center + axis*(sign*.522f);
                    V l = sign > 0 ? left : right, r = sign > 0 ? right : left;
                    float radius = Radius(.595f);
                    m.Quad(edge+l*radius, edge+r*radius, edge+v*.422f, edge+u*.422f, End);
                    m.Tri(edge+u*.422f,edge+u*(radius-.01f),edge+l*radius,Frame);
                    m.Tri(edge+v*.422f,edge+r*radius,edge+v*(radius-.01f),Frame);
                    m.Quad(edge+u*.422f, edge+v*.422f, head+v*.422f, head+u*.422f, Frame);
                    m.Tri(head, head+u*.423f, head+v*.423f, Seam);
                }
            }
            if (near)
            {
                for (int sign = -1; sign <= 1; sign += 2)
                {
                    Hoop(m, center, axis, radial, sign*.255f, .071f, phase);
                    Hoop(m, center, axis, radial, sign*.525f, .045f, phase+.32f);
                    if (!standing || sign < 0)
                    {
                        V up = Ray(phase*.58f + .55f), normal = sign*axis;
                        Head(m, center+normal*.532f, normal, up, oak, sign > 0);
                    }
                }
            }
            Drift(m, center, pose, near);
        }

        private static void Hoop(PropMesh m, V center, V axis, V zero, float t, float width, float phase)
        {
            V tangent = V.Cross(axis, zero);
            V Ray(float a) => zero*Cos(a) + tangent*Sin(a);
            float l = t-width*.5f, h = t+width*.5f;
            V p = center + axis*l, q = center + axis*h;
            float r = Radius(l)+.017f, s = Radius(h)+.017f;
            for (int i = 0; i < 18; i++)
            {
                V u = Ray(phase + PI*i/9f), v = Ray(phase + PI*(i+1)/9f);
                m.Quad(p+u*r, p+v*r, q+v*s, q+u*s, Iron);
                m.Quad(p+v*r, p+u*r, p+u*(r-.033f), p+v*(r-.033f), Iron);
                m.Quad(q+u*s, q+v*s, q+v*(s-.033f), q+u*(s-.033f), Edge);
            }
            for (int i = 0; i < 2; i++)
            {
                V d = Ray(phase + (i+.15f)*PI + .37f*t);
                V p0 = center + axis*t + d*(Radius(t)+.009f);
                m.Cylinder(p0, p0+d*.015f, .013f, 6, Edge);
            }
        }

        private static void Head(PropMesh m, V center, V normal, V up, C wood, bool plug)
        {
            V across = V.Cross(up, normal);
            const float radius = .428f;
            for (int i = 0; i < 7; i++)
            {
                float lo = (2*i-7)*radius/7 + .002f, hi = (2*i-5)*radius/7 - .002f;
                C board = Shade(wood, .91f+.075f*Sin(4.1f*i));
                int slices = i == 0 || i == 6 ? 5 : 2;
                for (int k = 0; k < slices; k++)
                {
                    float y = Lerp(lo,hi,(float)k/slices), z = Lerp(lo,hi,(k+1f)/slices);
                    V a = center+up*y, b = center+up*z;
                    V u = across*Sqrt(radius*radius-y*y), v = across*Sqrt(radius*radius-z*z);
                    m.Quad(a-u, a+u, b+v, b-v, board);
                }
            }
            if (!plug) return;
            V pos = center+up*.243f;
            m.Cylinder(pos-normal*.004f, pos+normal*.012f, .055f, 10, Iron);
            m.Cylinder(pos+normal*.011f, pos+normal*.025f, .043f, 8, End);
        }

        // Sample a continuous snow sheet with edges tucked into the supporting timber.
        private static void Sheet(PropMesh m, int nx, int nz, System.Func<float,float,V> surface)
        {
            V[,] p = new V[nx+1,nz+1], n = new V[nx+1,nz+1];
            for (int i = 0; i <= nx; i++)
            for (int j = 0; j <= nz; j++)
                p[i,j] = surface(2f*i/nx-1, 2f*j/nz-1);
            for (int i = 0; i <= nx; i++)
            for (int j = 0; j <= nz; j++)
            {
                V du = p[Min(i+1,nx),j] - p[Max(i-1,0),j];
                V dv = p[i,Min(j+1,nz)] - p[i,Max(j-1,0)];
                n[i,j] = V.Cross(du,dv).normalized;
            }
            for (int i = 0; i < nx; i++)
            for (int j = 0; j < nz; j++)
                m.Quad(p[i,j],p[i+1,j],p[i+1,j+1],p[i,j+1],Snow,
                       n[i,j],n[i+1,j],n[i+1,j+1],n[i,j+1]);
        }

        private static void SnowCap(PropMesh m, V center, bool near)
        {
            int n = near ? 24 : 12;
            // The windward edge hangs over the rim, then returns into the staves.
            V summit = center + Y*.717f;
            V[] previous = new V[n], normals = new V[n];
            V[] current = new V[n], next = new V[n];
            void Ring(float radius, float y, float tilt, float swell, float sag)
            {
                for (int i = 0; i < n; i++)
                {
                    float a = i*2*PI/n;
                    V d = Z*Cos(a)+X*Sin(a);
                    float lobe = Pow(Max(0,-d.z*.974f-d.x*.225f),14);
                    float wave = .009f*Sin(4*a)+.007f*Cos(7*a);
                    current[i] = center + d*(radius+wave+swell*lobe) + Y*(y+wave*.5f-sag*lobe);
                    next[i] = Y*Cos(tilt)+d*Sin(tilt);
                }
                for (int i = 0; i < n; i++)
                {
                    int j = (i+1)%n;
                    if (normals[i] == V.zero)
                        m.Tri(summit,current[i],current[j],Snow,Y,next[i],next[j]);
                    else
                        m.Quad(previous[i],current[i],current[j],previous[j],Snow,normals[i],next[i],next[j],normals[j]);
                }
                (current,previous) = (previous,current);
                (next,normals) = (normals,next);
            }
            Ring(.348f,.697f,.16f,.012f,.005f);
            if (near) Ring(.452f,.662f,.52f,.029f,.032f);
            Ring(.503f,.606f,1.22f,.063f,.087f);
            if (near) Ring(.502f,.562f,1.83f,.084f,.174f);
            Ring(.428f,.525f,2.48f,.018f,.24f);
        }

        private static void Drift(PropMesh m, V center, int pose, bool near)
        {
            if (pose == 0)
            {
                SnowCap(m,center,near);
                return;
            }
            Sheet(m,near ? 12 : 6,near ? 8 : 5,(u,v) =>
            {
                float width = pose == 2 ? 1.21f : .76f;
                float bias = pose == 2 ? -.08f : pose*.63f;
                float a = bias - v*(width + .125f*Sin(4*u+pose) + .056f*Cos(10*u+v));
                // Roll the drift over the ends of the horizontal barrels and back
                // under the lip. The lower pair has collected the deepest overhang.
                float span = pose == 2 ? .631f : pose < 0 ? .704f : .671f;
                float t = Sin(1.85f*u)*Lerp(span,.549f,v*v) + u*.012f*Sin(v*5+pose);
                t = Lerp(t,u*(.566f-.029f*v*v),Pow(u,16));
                float edge = Pow(u,8)+Pow(v,6);
                float depth = .086f + .013f*Sin(u*5+v*2+pose);
                // Keep the folded edge inside the thick wooden rim. Dropping the
                // corners too far would expose snow through the recessed head.
                float r = Radius(t)+depth-.128f*edge;
                t -= u*Max(0,.485f-r)*1.28f;
                return center + X*t + (Y*Cos(a)+Z*Sin(a))*r;
            });
        }

        // Slightly eased corners keep a narrow highlight along each sawn board.
        private static void Timber(PropMesh m, V a, V b, V up, float width, float height, C wood, bool near, bool caps = true)
        {
            Quaternion q = Quaternion.LookRotation(b-a,up);
            if (!near)
            {
                m.Box((a+b)*.5f, new V(width,height,(b-a).magnitude), q, wood);
                return;
            }
            V x = q*X, y = q*Y, u = x*(width*.5f), v = y*(height*.5f);
            float bevel = Min(.011f, .18f*Min(width,height));
            V r = u - x*bevel, s = v - y*bevel;
            V[] points = { u-s, u+s, r+v, v-r, s-u, -u-s, -r-v, r-v };
            for (int i = 0; i < 8; i++)
            {
                V p = points[i], t = points[(i+1)%8];
                m.Quad(a+p,a+t,b+t,b+p,(i&1)==0 ? wood : Shade(wood,1.08f));
            }
            if (caps)
            {
                for (int i = 0; i < 3; i++)
                {
                    V p = points[i], t = points[i+1], h = points[6-i], k = points[7-i];
                    m.Quad(a+p,a+k,a+h,a+t,End);
                    m.Quad(b+p,b+t,b+h,b+k,End);
                }
            }
        }

        private static void Wheel(PropMesh m, V hub, int sign, bool near)
        {
            V outwards = X*sign;
            int n = near ? 32 : 12;
            V Ray(float a) => Y*Cos(a)+Z*Sin(a);
            V Point(V d, float r, float w) => hub+d*r+X*w;
            for (int i = 0; i < n; i++)
            {
                V a = Ray(i*2*PI/n), b = Ray((i+1)*2*PI/n);
                C wood = (i/(n/8))%2 == 0 ? Oak : Shade(Oak,.87f);
                void Strip(float r0, float w0, float r1, float w1, C color)
                {
                    m.Quad(Point(a,r0,w0),Point(b,r0,w0),Point(b,r1,w1),Point(a,r1,w1),color);
                }
                Strip(.975f,-.085f,.975f,.085f,Iron);
                Strip(.832f,.068f,.832f,-.068f,Frame);
                if (near)
                {
                    Strip(.832f,-.068f,.85f,-.077f,Frame);
                    Strip(.85f,-.077f,.946f,-.077f,wood);
                    Strip(.946f,-.077f,.946f,-.085f,Iron);
                    Strip(.946f,-.085f,.975f,-.085f,Edge);
                    Strip(.975f,.085f,.946f,.085f,Edge);
                    Strip(.946f,.085f,.946f,.077f,Iron);
                    Strip(.946f,.077f,.85f,.077f,wood);
                    Strip(.85f,.077f,.832f,.068f,Frame);
                }
                else
                {
                    Strip(.832f,-.068f,.975f,-.085f,wood);
                    Strip(.975f,.085f,.832f,.068f,wood);
                }
            }
            for (int i = 0; i < (near ? 10 : 5); i++)
            {
                V d = Ray((i+.23f*sign)*PI/5);
                Timber(m,hub+d*(near ? .125f : -.863f),hub+d*.863f,X,.075f,.069f,Ash,near,false);
                if (!near) continue;
                V p = hub + d*.891f + outwards*.07f;
                m.Cylinder(p,p+outwards*.018f,.019f,6,Edge);
            }
            m.Cylinder(hub-outwards*.15f,hub+outwards*.138f,.177f,near ? 18 : 8,Frame);
            if (!near) return;
            m.Cylinder(hub+outwards*.08f,hub+outwards*.122f,.185f,18,Iron);
            m.Cylinder(hub+outwards*.135f,hub+outwards*.155f,.128f,16,Edge);
            m.Cylinder(hub+outwards*.15f,hub+outwards*.208f,.077f,10,Iron);
            V pin = hub+outwards*.181f, direction = (Y+Z*.28f).normalized;
            m.Cylinder(pin-direction*.154f,pin+direction*.172f,.018f,7,Edge);
        }

        private static void Cart(PropMesh m, bool snowy, bool near)
        {
            // The original bed is open at both ends. The long lower rails extend
            // continuously under the floor and out to the two draw handles.
            V axle = new V(-.016f,.975f,.134f);
            m.Cylinder(axle-X*1.07f,axle+X*1.07f,.105f,near ? 14 : 6,Iron);
            int boards = near ? 8 : 1;
            for (int i = 0; i < boards; i++)
            {
                float step = 1.54f/boards;
                V p = new V(.026f + (i+.5f)*step - .77f, 1.112f,.142f);
                Timber(m,p-Z*1.226f,p+Z*1.27f,Y,step-.005f,.085f,Shade(Ash,.86f+.095f*Sin(5*i)),near);
            }
            for (int sign = -1; sign <= 1; sign += 2)
            {
                V side = X*sign;
                Wheel(m,axle+side*.988f,sign,near);
                V rail = new V(.026f+sign*.75f,1.025f,0);
                Timber(m,rail-Z*1.082f,rail+Z*(near ? 3.05f : 3.605f),Y,.142f,.139f,Frame,near);
                if (near)
                {
                    m.Frustum(rail+Z*3.032f,rail+Z*3.59f,.068f,.048f,12,Oak);
                    m.Cylinder(rail+Z*2.982f,rail+Z*3.057f,.099f,12,Iron);
                    m.Cylinder(rail+Z*3.544f,rail+Z*3.604f,.055f,12,Edge);
                    m.Box(rail+Z*.134f-Y*.094f,new V(.176f,.147f,.308f),Iron);
                }
                float top = sign > 0 ? 1.937f : 1.871f;
                V slope = Y + side*.114f;
                V basePoint = new V(sign*.747f,1.15f,0);
                V Wall(float y) => basePoint + slope*(y-1.15f);
                float rear = sign > 0 ? -1.103f : -1.235f;
                float front = sign > 0 ? 1.374f : 1.44f;
                int planks = near ? 4 : 2;
                for (int i = 0; i < planks; i++)
                {
                    float pitch = (top-1.15f)/planks;
                    V p = Wall(1.15f+(i+.5f)*pitch);
                    Timber(m,p+Z*(rear+.015f*Sin(4*i)),p+Z*(front-.012f*Cos(3*i)),slope,.062f,pitch-.009f,
                           Shade(Oak,.96f+.087f*Sin(5*i+sign)),near);
                }
                for (int post = 0; post < 2; post++)
                {
                    float z = post == 0 ? -1.01f : 1.276f;
                    V offset = Z*z-side*.094f;
                    V bottom = Wall(1.09f)+offset, high = Wall(2.29f)+offset;
                    Timber(m,bottom,high,Z,.134f,.14f,Frame,near);
                    if (sign > 0)
                    {
                        V cross = Y*1.013f+Z*z;
                        Timber(m,cross-X*.72f,cross+X*.72f,Y,.142f,.116f,Frame,near);
                    }
                    if (near)
                    {
                        V low = Wall(1.189f)+Z*z+side*.037f, upper = Wall(top-.038f)+Z*z+side*.037f;
                        m.Beam(low,upper,.075f,.018f,Iron);
                        for (int i = 0; i < planks; i++)
                        {
                            V bolt = Wall(1.15f+(top-1.15f)*(i+.5f)/planks)+Z*z+side*.026f;
                            m.Cylinder(bolt,bolt+side*.034f,.023f,6,Edge);
                        }
                        m.Box(high-slope*.117f,new V(.15f,.058f,.155f),Quaternion.FromToRotation(Y,slope),Iron);
                    }
                    if (snowy && near) m.Sphere(high,new V(.094f,.032f,.093f),8,4,Snow);
                }
                if (!snowy) continue;
                Sheet(m,near ? 6 : 2,near ? 12 : 3,(u,v) =>
                {
                    float z = Lerp(front,rear,(v+1)*.5f);
                    float w = .088f+.01f*Sin(6*v+sign)-.079f*Pow(u,8);
                    float lip = Pow(u,4)+Pow(v,8);
                    return Wall(top)+new V(u*w,.064f+.009f*Cos(12*v)-.092f*lip,z);
                });
                Sheet(m,near ? 6 : 2,near ? 10 : 2,(u,v) =>
                {
                    float z = .13f-.99f*v-.14f*sign;
                    float x = .431f+.244f*u+.033f*Sin(5*v);
                    float y = 1.153f+.116f*(1-u*u)*(1-v*v)+.014f*Sin(6*v+u*4)-.024f*(u*u+v*v);
                    return new V(x*sign,y,z*sign);
                });
            }
        }
    }
}
