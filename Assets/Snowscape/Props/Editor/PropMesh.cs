using System.Collections.Generic;
using UnityEngine;
using static UnityEngine.Mathf;
using V = UnityEngine.Vector3;
using C = UnityEngine.Color32;

namespace Snowscape.Props.Editor
{
    // Stored in the vertex alpha byte, decoded in the vertex stage of Workshop.shader.
    internal enum Finish : byte { Wood, Iron, Stone, Snow, Cloth, Rope, Brass, Produce, Leather, Water, EndGrain, Coal }

    // Only used at import. All fittings and surfaces on one prop share a single submesh.
    internal sealed class PropMesh
    {
        private readonly List<V> points = new();
        private readonly List<V> normals = new();
        private readonly List<C> colors = new();
        private readonly List<Vector2> coords = new();
        private readonly List<int> indices = new();

        private static V Unit(V v, V fallback) => v.sqrMagnitude > 1e-10f ? v.normalized : fallback;

        private void Add(V p, V normal, C color, Vector2 uv)
        {
            points.Add(p);
            normals.Add(normal);
            coords.Add(uv);
            colors.Add(color);
        }

        private void Face(V a, V b, V c, V d, bool quad, C tint, V na, V nb, V nc, V nd)
        {
            V ab = b-a, side = (quad ? d : c)-a;
            V n = V.Cross(ab,side);
            if (n.sqrMagnitude < 1e-14f)
            {
                if (quad) Tri(b,c,d,tint,nb,nc,nd);
                return;
            }
            n /= n.magnitude;
            V u = Unit(ab.sqrMagnitude >= side.sqrMagnitude ? ab : side, V.right);
            V v = V.Cross(n,u);
            // Project all four corners in metres. Abutting parts receive a different
            // cut of the timber. Canvas and snow use continuous object projections.
            bool plank = tint.a == (byte)Finish.Wood || tint.a == (byte)Finish.EndGrain;
            Vector2 origin = plank ? new Vector2(V.Dot(a, new V(3.8f, 1.2f, 4.7f)),
                V.Dot(a, new V(1.7f, 5.6f, 3.4f))) : Vector2.zero;
            Vector2 UV(V p) => origin + new Vector2(V.Dot(p,u), V.Dot(p,v));
            int i = points.Count;
            Add(a, Unit(na,n), tint, UV(a));
            Add(b, Unit(nb,n), tint, UV(b));
            Add(c, Unit(nc,n), tint, UV(c));
            indices.Add(i); indices.Add(i+1); indices.Add(i+2);
            if (!quad) return;
            Add(d, Unit(nd,n), tint, UV(d));
            indices.Add(i); indices.Add(i+2); indices.Add(i+3);
        }

        internal void Quad(V a,V b,V c,V d,C tint) => Quad(a,b,c,d,tint,default,default,default,default);
        internal void Quad(V a,V b,V c,V d,C tint,V na,V nb,V nc,V nd)
            => Face(a,b,c,d,true,tint,na,nb,nc,nd);
        internal void Tri(V a,V b,V c,C tint) => Tri(a,b,c,tint,default,default,default);
        internal void Tri(V a,V b,V c,C tint,V na,V nb,V nc)
            => Face(a,b,c,c,false,tint,na,nb,nc,default);

        internal void Box(V center,V size,C tint) => Box(center,size,Quaternion.identity,tint);

        internal void Box(V center,V size,Quaternion rotation,C tint)
        {
            V x = rotation*V.right*(size.x*.5f);
            V y = rotation*V.up*(size.y*.5f);
            V z = rotation*V.forward*(size.z*.5f);
            void Sides(V u, V v, V outwards)
            {
                V p = center+outwards, q = center-outwards;
                Quad(p-u-v,p+u-v,p+u+v,p-u+v,tint);
                Quad(q-u-v,q-u+v,q+u+v,q+u-v,tint);
            }
            Sides(x,y,z); Sides(y,z,x); Sides(z,x,y);
        }

        internal void Beam(V start, V end, float width, float depth, C tint)
        {
            V axis = end-start;
            if (axis.sqrMagnitude < 1e-9f) return;
            V up = Abs(axis.normalized.y) > .999f ? V.forward : V.up;
            Box((start+end)*.5f,new V(width,depth,axis.magnitude),Quaternion.LookRotation(axis,up),tint);
        }

        internal void Cylinder(V start, V end, float radius, int sides, C tint)
            => Frustum(start,end,radius,radius,sides,tint);

        internal void Frustum(V start, V end, float rStart, float rEnd, int sides, C tint, bool caps=true)
        {
            V axis = end-start;
            if (axis.sqrMagnitude < 1e-9f) return;
            V w = axis.normalized, u = V.Cross(w,Abs(w.y) > .9f ? V.forward : V.up).normalized;
            V v = V.Cross(w,u);
            V Dir(int i)
            {
                float angle = 2*PI*(i%sides)/sides;
                return u*Cos(angle)+v*Sin(angle);
            }
            V Normal(V dir) => (dir*axis.magnitude + w*(rStart-rEnd)).normalized;
            for (int i=0;i<sides;i++)
            {
                V a = Dir(i), b = Dir(i+1), na=Normal(a), nb=Normal(b);
                V p=start+a*rStart, q=start+b*rStart, r=end+b*rEnd, s=end+a*rEnd;
                if (rStart<=0) Tri(start,r,s,tint,na+nb,nb,na);
                else if (rEnd<=0) Tri(p,q,end,tint,na,nb,na+nb);
                else Quad(p,q,r,s,tint,na,nb,nb,na);
                if (!caps) continue;
                C cap = tint;
                if (tint.a == (byte)Finish.Wood) cap.a = (byte)Finish.EndGrain;
                if (rStart>0) Tri(start,q,p,cap);
                if (rEnd>0) Tri(end,s,r,cap);
            }
        }

        internal void Sphere(V center,V radii,int sides,int rings,C tint)
        {
            int offset=points.Count;
            V reciprocal=new V(1f/Max(.0001f,radii.x),1f/Max(.0001f,radii.y),1f/Max(.0001f,radii.z));
            for (int j=0;j<=rings;j++)
            {
                float lat=PI*((float)j/rings-.5f);
                for (int i=0;i<sides;i++)
                {
                    float a=2*PI*i/sides;
                    V dir=j==0 ? V.down : j==rings ? V.up : new V(Cos(a)*Cos(lat),Sin(lat),Sin(a)*Cos(lat));
                    V p=center+V.Scale(dir,radii);
                    Add(p,V.Scale(dir,reciprocal).normalized,tint,new Vector2(p.x+.31f*p.z,p.y+.79f*p.z));
                    if(j==0) continue;
                    int q=offset+(j-1)*sides, k=q+i, l=q+(i+1)%sides;
                    if(j<rings) {indices.Add(k); indices.Add(k+sides); indices.Add(l+sides);}
                    if(j>1) {indices.Add(k); indices.Add(l+sides); indices.Add(l);}
                }
            }
        }

        internal Mesh Bake(string name)
        {
            var mesh=new Mesh {name=name};
            if(points.Count>65535) mesh.indexFormat=UnityEngine.Rendering.IndexFormat.UInt32;
            mesh.SetVertices(points);
            mesh.SetNormals(normals);
            mesh.SetColors(colors);
            mesh.SetUVs(0,coords);
            mesh.SetTriangles(indices,0);
            mesh.RecalculateTangents();
            return mesh;
        }
    }
}
