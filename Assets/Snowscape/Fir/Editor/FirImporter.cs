using System.Collections.Generic;
using System.IO;
using UnityEditor.AssetImporters;
using UnityEngine;
using static UnityEngine.Mathf;
using V = UnityEngine.Vector3;

namespace Snowscape.Forest.Editor
{
    [ScriptedImporter(2, "snowfir")]
    public sealed class FirImporter : ScriptedImporter
    {
        public override void OnImportAsset(AssetImportContext ctx)
        {
            var recipe = new TextAsset(File.ReadAllText(ctx.assetPath)) { name = "AlpineFir" };
            ctx.AddObjectToAsset("Seed", recipe);
            ctx.SetMainObject(recipe);
            int seed = int.Parse(recipe.text.Trim(), System.Globalization.CultureInfo.InvariantCulture);
            for (int shape = 0; shape < 3; shape++)
            for (int level = 0; level < 3; level++)
            {
                Mesh mesh = new FirBuilder(seed + shape*177, shape, level).Build();
                ctx.AddObjectToAsset(mesh.name, mesh);
            }
        }
    }

    // SnowyTree.fbx has its root flare at -0.29, tip at 8.78 and a 4.82m spread.
    internal sealed class FirBuilder
    {
        private readonly List<V> vertices = new List<V>();
        private readonly List<Vector2> uv = new List<Vector2>();
        private readonly List<int> faces = new List<int>();
        private readonly System.Random random;
        private readonly int shape, level;
        private static readonly Rect Snow = new Rect(.018f,.517f,.964f,.46f);
        private static readonly Rect Needles = new Rect(.02f,.018f,.46f,.46f);
        private static readonly Rect Bark = new Rect(.52f,.018f,.46f,.46f);
        private const float Tau = 2*PI;

        public FirBuilder(int seed, int shape, int level)
        {
            random = new System.Random(seed);
            this.shape = shape;
            this.level = level;
        }

        private float Next(float low, float high) => Lerp(low, high, (float)random.NextDouble());
        private static V Out(float a) => new V(Sin(a),0,Cos(a));

        private int Point(V p, Rect tex, float u, float v)
        {
            vertices.Add(p);
            uv.Add(new Vector2(tex.x + u*tex.width, tex.y + v*tex.height));
            return vertices.Count-1;
        }

        private void Tri(int a, int b, int c)
        {
            faces.Add(a); faces.Add(b); faces.Add(c);
        }

        private void Quad(int a, int b, int c, int d)
        {
            Tri(a,b,c);
            Tri(a,c,d);
        }

        private void Trunk()
        {
            int segments = level == 0 ? 13 : level == 1 ? 8 : 5;
            int rows = level == 0 ? 9 : level == 1 ? 5 : 2;
            for (int j=0;j<=rows;j++)
            {
                float t = j/(float)rows;
                float y = -.289f + 8.8f*t;
                for (int i=0;i<=segments;i++)
                {
                    float u = i/(float)segments;
                    float a = Tau*u;
                    float r = (.267f-.238f*t + .16f*Exp(-t*20))*(1+.1f*Cos(5*a+t)+.07f*Sin(7*a));
                    int d = Point(V.up*y + Out(a)*r, Bark, u, t);
                    if (i > 0 && j > 0) Quad(d-segments-2, d-segments-1, d, d-1);
                }
            }
        }

        // Drooping individual boughs. A snow mantle and a darker hanging skirt share
        // the same edge. The two UV islands keep the underside in shadow at all LODs.
        private void Bough(V start, V end, float width, float height, float wave, bool fork)
        {
            V dir = end-start;
            V side = new V(dir.z,0,-dir.x).normalized;
            int slices = fork ? 2 : level == 0 ? 5 : 3;
            int arc = fork ? 2 : level == 0 ? 5 : 3;
            float sag = dir.magnitude*.116f;
            for (int half=0;half<2;half++)
            {
                int steps = half == 0 ? arc : Min(arc,3);
                Rect tex = half == 0 ? Snow : Needles;
                for (int j=0;j<=slices;j++)
                {
                    float t = j/(float)slices;
                    float bell = Sin(PI*t);
                    float taper = .018f + .79f*bell + .38f*(1-t);
                    V spine = start + dir*t - V.up*sag*bell + side*Sin(5*t+wave)*bell*.17f*width;
                    for (int i=0;i<=steps;i++)
                    {
                        float u = i/(float)steps;
                        float a = (half + u - .5f)*PI;
                        float spread = width * taper * (1 + .16f*Sin(11*t+wave+2*Sin(a)));
                        float mantle = half == 0 ? .82f : 1.18f;
                        float lift = Cos(a)*height*taper*mantle + Sin(a)*Sin(8*t+wave)*.17f*height*taper;
                        V p = spine + side*Sin(a)*spread + V.up*lift;
                        int d = Point(p, tex, u, t);
                        if (i > 0 && j > 0) Quad(d-steps-2, d-1, d, d-steps-1);
                    }
                }
            }
        }

        // Needle sprays below the snow and woody spurs exposed at the trunk.
        private void Spur(V start, V tip, float width, Rect tex)
        {
            V dir = tip-start;
            V dx = new V(dir.z,0,-dir.x).normalized*width;
            V dy = V.Cross(dir,dx).normalized*width;
            int a = Point(start-dx, tex, .02f,.02f);
            int b = Point(start+dy, tex, .48f,.01f);
            int c = Point(start+dx, tex, .98f,.02f);
            int e = Point(start-dy, tex, .56f,.23f);
            int d = Point(tip, tex, .73f,.99f);
            Tri(a,d,b); Tri(b,d,c); Tri(c,d,e); Tri(e,d,a);
        }

        private void Crown()
        {
            int layers = 10 + shape;
            for (int row=0;row<layers;row++)
            {
                float t = row/(float)(layers-1);
                float y = 2.52f + 5.65f*Pow(t,.92f);
                float extent = 2.51f * (1-.8f*Pow(t,1.14f));
                float phase = row*2.397f + shape;
                int count = RoundToInt(8 - 4*t);
                for (int i=0;i<count;i++)
                {
                    // Draw the same whorl at both distances, down to the kinks in the branch.
                    float a = phase + Tau*i/count + Next(-.15f,.15f);
                    float length = extent*Next(.78f,1.02f);
                    float offset = Next(-.16f,.16f);
                    float drop = Next(.73f,1.19f)*(1-t) + .22f*t;
                    float w = length*Next(.206f,.27f) + .105f;
                    float h = w*Next(.47f,.61f) + .066f*t;
                    V start = V.up*(y+offset);
                    V dir = Out(a);
                    V tip = start + dir*length - V.up*drop;
                    Bough(start, tip, w, h, a, false);
                    if (level == 1 && i%2 == 0)
                        Spur(V.Lerp(start,tip,.58f)-V.up*(h+.06f),tip-V.up*.22f,w*.45f,Needles);
                    if (level != 0 || t > .92f) continue;
                    Spur(start, V.Lerp(start,tip,.76f)-V.up*.29f, .08f*(1-.68f*t), Bark);
                    for (int sign=-1;sign<=1;sign+=2)
                    {
                        V fork = V.Lerp(start,tip,.36f) - V.up*(.09f*length);
                        V ray = Out(a+sign*.54f);
                        V outer = fork + ray*length*.51f - V.up*(drop*.52f+.05f);
                        Bough(fork,outer,w*.55f,h*.64f,a+sign,true);
                        for (int k=0;k<3;k++)
                        {
                            float f = .22f + k*.225f;
                            V from = V.Lerp(fork,outer,f) - V.up*.075f;
                            Spur(from,from+Out(a+sign*(.57f+.27f*k))*(.24f+.097f*length)
                                 - V.up*(.26f+.085f*Cos(k+a)), w*.247f, Needles);
                        }
                    }
                }
            }
        }

        // Broad tapered sprays are still individually readable above the horizon.
        // Each spray is a six- or eight-triangle solid with a ridge of snow on the upper face.
        private void Spray(float angle, float y, float length, float drop, float spread)
        {
            V radial = Out(angle);
            V tangent = Out(angle + PI*.5f);
            V root = V.up*y;
            V mid = root + radial*length*.59f - V.up*drop*.83f;
            V end = root + radial*length - V.up*drop;
            V left = mid - tangent*spread, right = mid + tangent*spread;
            V top = mid + V.up*(spread*.42f);
            V lower = mid - V.up*(spread*.56f);
            void Shell(Rect tex, V ridge, V a, V b)
            {
                int start = Point(root,tex,.5f,0);
                int p = Point(a,tex,0,.49f);
                int q = Point(b,tex,1,.5f);
                int tip = Point(end,tex,.5f,1);
                if (level == 2 && ridge.y > mid.y)
                {
                    Tri(start,p,q);
                    Tri(p,tip,q);
                    return;
                }
                int r = Point(ridge,tex,.5f,.53f);
                Tri(start,p,r); Tri(start,r,q);
                Tri(p,tip,r); Tri(r,tip,q);
            }
            Shell(Snow,top,left,right);
            Shell(Needles,lower,right,left);
        }

        private void Leader()
        {
            for (int i=0;i<6;i++)
                Spray(i*Tau/6+shape,8.78f,.34f+.06f*Sin(i),.62f,.17f);
            int tiers = level == 2 ? 2 : 3;
            for (int row=0;row<tiers;row++)
            for (int i=0;i<4;i++)
            {
                float a = i*Tau/4 + row*2.39f + shape;
                float y = 8.43f - row*.43f;
                Spray(a, y, .51f+.17f*row+.1f*Sin(a), .69f+.09f*Cos(a), .25f+.06f*row);
            }
        }

        private void Distant()
        {
            for (int j=0;j<8;j++)
            {
                float t = j/7f;
                int n = RoundToInt(7-3*t);
                for (int i=0;i<n;i++)
                {
                    float a = j*2.397f + shape + i*Tau/n;
                    float length = (2.33f+.12f*Sin(a*3))*(1-.81f*t);
                    Spray(a, 2.94f+5.16f*t+.14f*Cos(5*a),
                          length, 1.35f-.68f*t, length*.32f+.1f);
                }
            }
        }
        public Mesh Build()
        {
            Trunk();
            Leader();
            if (level < 2) Crown();
            else Distant();
            var mesh = new Mesh { name = "Fir"+shape+"_"+level };
            mesh.SetVertices(vertices);
            mesh.SetUVs(0,uv);
            mesh.SetTriangles(faces,0);
            mesh.RecalculateNormals();
            mesh.RecalculateTangents();
            return mesh;
        }
    }
}
