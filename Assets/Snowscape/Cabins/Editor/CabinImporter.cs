using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.AssetImporters;
using UnityEngine;
using static UnityEngine.Mathf;
using V = UnityEngine.Vector3;

namespace Snowscape.Cabins.Editor
{
    [ScriptedImporter(5, "cabin")]
    public sealed class CabinImporter : ScriptedImporter
    {
        [System.Serializable]
        private class Recipe { public int seed = 2519; }

        public override void OnImportAsset(AssetImportContext ctx)
        {
            const string path = "Assets/Snowscape/Cabins/Larch.shader";
            ctx.DependsOnArtifact(path);
            var shader = AssetDatabase.LoadAssetAtPath<Shader>(path);
            if (!shader) { ctx.LogImportError("Missing Larch shader."); return; }
            int seed = JsonUtility.FromJson<Recipe>(File.ReadAllText(ctx.assetPath)).seed;
            var fiber = Surface(seed);
            var material = new Material(shader) { name = "Lodge", enableInstancing = true };
            material.SetTexture("_Fiber", fiber);
            ctx.AddObjectToAsset("Fiber", fiber);
            ctx.AddObjectToAsset("Lodge", material);
            ctx.SetMainObject(material);
            var lodges = new ValleyLibrary(ctx, "Lodges");
            for (int style = 0; style < 4; style++)
                for (int lod = 0; lod < 2; lod++)
                {
                    var mesh = lod == 0 ? lodges.Get($"Lodge{style}_0") : new Carpenter(style, lod, seed).Build();
                    ctx.AddObjectToAsset(mesh.name, mesh);
                }
        }

        // One repeating, mipmapped lookup shared by every house. Warp the summerwood
        // rings around knots rather than repeating straight bands on the beams.
        private static Texture2D Surface(int seed)
        {
            const int size = 512;
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, true, true)
            {
                name = "Sawn larch", wrapMode = TextureWrapMode.Repeat,
                filterMode = FilterMode.Trilinear, anisoLevel = 4
            };
            var rng = new System.Random(seed);
            var pixels = new Color32[size * size];
            for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
            {
                float u = (float)x / size, v = (float)y / size;
                float Noise(float a, float b)
                {
                    float s = SmoothStep(0,1,u), t = SmoothStep(0,1,v);
                    float P(float i, float j) => PerlinNoise(127.7f + (u-i)*a, 203.2f + (v-j)*b);
                    return Lerp(Lerp(P(0,0),P(1,0),s),Lerp(P(0,1),P(1,1),s),t);
                }
                float grain = Noise(5, 65), broad = Noise(6,6), pit = (float)rng.NextDouble();
                float knot = 0;
                foreach (var point in Knots)
                {
                    float dx = (u-point.x)*9f, dy = (v-point.y)*19f;
                    knot += Exp(-3.5f*(dx*dx+dy*dy));
                }
                float phase = 2*PI*(v*54 + 2*Noise(2,6) + .22f*grain + knot*2.7f);
                float fiber = .36f + .39f*grain + .065f*Sin(phase) - .26f*knot +
                              .08f*(pit-.5f) - .13f*Pow(.5f+.5f*Cos(phase*2), 5);
                float stone = .39f*Noise(19,19)+.27f*Noise(73,73)+.24f*broad+.1f*pit;
                pixels[y*size+x] = new Color(Clamp01(fiber),Clamp01(1.7f*stone-.35f),broad,pit);
            }
            tex.SetPixels32(pixels);
            tex.Apply(true, true);
            return tex;
        }

        private static readonly Vector2[] Knots = { new Vector2(.23f,.27f), new Vector2(.63f,.69f),
            new Vector2(.79f,.14f), new Vector2(.40f,.83f) };
    }

    internal sealed class Carpenter
    {
        private static readonly V X = V.right, Y = V.up, Z = V.forward;
        private readonly List<V> vertices = new List<V>();
        private readonly List<Vector2> uv = new List<Vector2>();
        private readonly List<Color32> colors = new List<Color32>();
        private readonly List<int> indices = new List<int>();
        private readonly int style, lod;
        private readonly System.Random random;
        private Quaternion turn = Quaternion.identity;
        private V anchor;

        private static readonly Color32 Oak = new Color32(101, 64, 43, 0);
        private static readonly Color32 Shadow = new Color32(55, 39, 33, 0);
        private static readonly Color32 Frame = new Color32(137, 95, 63, 0);
        private static readonly Color32 Rock = new Color32(137, 132, 124, 90);
        private static readonly Color32 Snow = new Color32(230, 240, 247, 170);
        private static readonly Color32 Ice = new Color32(186, 206, 221, 170);
        private static readonly Color32 Lit = new Color32(255, 183, 94, 255);
        private static readonly Color32 Dim = new Color32(161, 111, 69, 255);
        private static readonly Color32 Lantern = new Color32(255, 193, 104, 230);
        private Color32 planks;
        private bool Near => lod == 0;

        public Carpenter(int style, int lod, int seed)
        {
            this.style = style;
            this.lod = lod;
            random = new System.Random(seed+style);
            planks = style == 0 ? new Color32(163,115,78,0) : style == 1 ?
                new Color32(147,92,61,0) : style == 2 ? new Color32(174,136,95,0) :
                new Color32(121,92,72,0);
        }

        private float Rand(float a, float b) => Lerp(a,b,(float)random.NextDouble());
        private static Color32 Shade(Color32 color, float k) => new Color32(
            (byte)(color.r*k), (byte)(color.g*k), (byte)(color.b*k), color.a);

        private void Quad(V a, V b, V c, V d, Color32 tint)
        {
            int i = vertices.Count;
            vertices.Add(anchor+turn*a); vertices.Add(anchor+turn*b);
            vertices.Add(anchor+turn*c); vertices.Add(anchor+turn*d);
            float width = (b-a).magnitude, height = (d-a).magnitude;
            Vector2 o = new Vector2(Rand(0,2), Rand(0,2));
            Vector2 u = Vector2.right*width, v = Vector2.up*height;
            if (tint.a == 0 && height > width)
            {
                u = Vector2.up*width;
                v = Vector2.right*height;
            }
            if (tint.a == 90) o.y = a.y;
            if (tint.a > 220)
            {
                // Stable per-window seed. Both LODs encode the same address, without
                // allocating per-house materials or a runtime property block.
                V p = anchor+turn*((a+c)*.5f);
                float key = Abs(RoundToInt(p.x*23+p.y*37+p.z*59))%167;
                o = new Vector2(key*2,0);
                u = Vector2.right; v = Vector2.up;
            }
            uv.Add(o); uv.Add(o+u); uv.Add(o+u+v); uv.Add(o+v);
            for (int j = 0; j < 4; j++) colors.Add(tint);
            indices.Add(i); indices.Add(i+1); indices.Add(i+2);
            indices.Add(i); indices.Add(i+2); indices.Add(i+3);
        }

        private void Face(V center, V a, V b, Color32 tint)
        {
            V corner = center-(a+b)*.5f;
            Quad(corner, corner+a, corner+a+b, corner+b, tint);
        }

        private void Box(V center, V a, V b, V c, Color32 tint)
        {
            Face(center+c*.5f, a,b,tint); Face(center-c*.5f, -a,b,tint);
            Face(center+a*.5f, -c,b,tint); Face(center-a*.5f, c,b,tint);
            Face(center+b*.5f, c,a,tint); Face(center-b*.5f, a,c,tint);
        }

        private void Block(float x, float y, float z, float w, float h, float d, Color32 tint) =>
            Box(new V(x,y,z), X*w, Y*h, Z*d, tint);

        // Coordinates are in the local facade plane, with +Z facing outdoors.
        private void Window(float x, float y, float width, float h, bool glow)
        {
            V center = new V(x,y,.078f);
            Face(center, X*(width+.28f), Y*(h+.30f), Shadow);
            Face(center+Z*.02f, X*width, Y*h, glow ? Lit : Dim);
            if (!Near) return;
            for (int side = -1; side <= 1; side += 2)
            {
                Block(x+side*(width*.5f+.06f),y,.14f,.115f,h+.26f,.18f,Frame);
                Block(x,y+side*(h*.5f+.065f),.14f,width+.25f,.13f,.18f,Oak);
            }
            Block(x,y,.135f,.059f,h,.065f,Shadow);
            for (int j = -1; j <= 1; j+=2)
                Block(x,y+j*h/6,.133f,width,.046f,.06f,Shadow);
            Block(x,y-h*.5f-.15f,.18f,width+.46f,.11f,.38f,Frame);
            Block(x,y-h*.5f-.067f,.292f,width+.39f,.068f,.186f,Snow);
            Block(x,y+h*.5f+.17f,.16f,width+.39f,.08f,.28f,Oak);
        }

        private void Door(float x, float ground)
        {
            float y = ground+1.33f;
            Block(x,y,.087f,1.83f,2.67f,.16f,Shadow);
            if (!Near) return;
            for (int i=0; i<7; i++)
                Block(x+(i-3)*.22f,y-.04f,.181f,.21f,2.54f,.05f,Shade(Frame,Rand(.7f,.94f)));
            for(int s=-1; s<=1; s+=2)
            {
                Block(x+s*.88f,y,.171f,.19f,2.65f,.26f,Oak);
                Block(x,y+s*.84f,.23f,1.43f,.095f,.052f,Shadow);
            }
            Block(x,y+1.37f,.15f,2.15f,.22f,.31f,Frame);
            Block(x+.55f,y-.09f,.264f,.086f,.29f,.12f,Shadow);
        }

        private void Facade(V center, float angle, float width, float h, bool entrance)
        {
            anchor = center;
            turn = Quaternion.Euler(0,angle,0);
            float baseY = style == 0 ? 1f : 1.28f;
            float edge = width*.5f;
            bool passThrough = entrance && style==0;
            void Siding(float left, float right, float bottom, float top)
            {
                V centerLine = new V(.5f*(left+right),.5f*(bottom+top),0);
                Face(centerLine, X*(right-left), Y*(top-bottom), Near ? Shadow : planks);
                if (style==0)
                    Face(centerLine-Z*.079f,-X*(right-left),Y*(top-bottom),Frame);
                if (!Near) return;
                int rows = Max(1,RoundToInt((top-bottom)/.28f));
                float step = (top-bottom)/rows;
                for(int i=0; i<rows; i++)
                {
                    float y = bottom+i*step;
                    V l = X*left, r = X*right, lo = Y*y+Z*.052f, hi = Y*(y+step-.009f)+Z*.018f;
                    Quad(l+lo,r+lo,r+hi,l+hi, Shade(planks, Rand(.79f,1.08f)*Lerp(1f,.71f,Clamp01(y-h+1.35f))));
                    Quad(l+lo-Z*.045f,r+lo-Z*.045f,r+lo,l+lo,Oak);
                }
            }
            if (passThrough)
            {
                // The original mesh collider has two 1.35 m openings, at -Z and +X.
                Siding(-edge,-.68f,baseY,3.21f);
                Siding(.68f,edge,baseY,3.21f);
                Siding(-edge,edge,3.21f,h);
                Block(0,3.33f,0,2.05f,.26f,.43f,Frame);
                for (int s=-1; s<=1; s+=2)
                {
                    Block(s*.805f,2.11f,0,.25f,2.24f,.36f,Oak);
                    if (Near) Block(s*.838f,2.11f,.195f,.11f,2.24f,.061f,Frame);
                    if (width>5.5f) Window(s*1.84f,2.43f,.91f,1.24f,true);
                }
            }
            else Siding(-edge,edge,baseY,h);
            for(int side=-1; side<=1; side+=2)
                Block(side*(edge-.12f),h*.5f,.032f,.242f,h,.204f,Oak);
            Block(0,passThrough?.96f:baseY,.05f,width,.17f,.23f,Oak);
            Block(0,h-.15f,.06f,width,.27f,.25f,Oak);
            // A continuous wall plate closes the underside of the overhanging rafters.
            if (style!=0 || width>=5.9f || width<3.1f)
                Block(0,h+.177f,-.005f,width,.385f,.18f,Frame);
            if (entrance && !passThrough) Door(0,.12f);
            int levels = passThrough ? 0 : style==0 ? 1 : style==3 ? 3 : 2;
            for(int level=0;level<levels;level++)
            {
                float y = (style==0 ? 2.94f : 2.58f) + level*4.02f;
                if(level>0) Block(0,y-2f,.092f,width,.24f,.27f,Frame);
                if (width < 4.2f)
                {
                    if(!entrance) Window(0,y,1.12f,1.45f,true);
                }
                else
                {
                    int n=width>7.5f ? 3 : 2;
                    for(int i=0; i<n; i++)
                    {
                        float x=(i-(n-1)*.5f)*(width-.55f)/n;
                        if(level==0 && entrance && Abs(x)<1.29f) continue;
                        Window(x,y,n==2 ? 1.18f : 1.28f,1.59f,(i+level+style)%4!=1);
                    }
                    if (Near && !entrance && n==2)
                        Block(0,y,.076f,.17f,3.81f,.19f,Oak);
                }
            }
            anchor = V.zero;
            turn = Quaternion.identity;
        }

        private void Gable(float x, float z, float halfWidth, float baseY, float peak, bool back)
        {
            anchor = new V(x,baseY,z);
            turn = Quaternion.Euler(0,back?180:0,0);
            float h = peak-baseY-.32f;
            anchor += Y*.32f;
            // Split the triangle at the ridge for the two vertical timber panels.
            Quad(-X*halfWidth, X*halfWidth, Y*h+X*.02f, Y*h-X*.02f,planks);
            if (Near)
            {
                Block(0,h*.5f,.092f,.19f,h,.19f,Oak);
                for(int s=-1;s<=1;s+=2)
                {
                    V line = new V(s*halfWidth*.54f,h*.62f,0);
                    Box(new V(s*halfWidth*.27f,h*.31f,.085f),line,
                        V.Cross(Z,line).normalized*.145f,Z*.15f,Oak);
                    Block(s*halfWidth*.53f,h*.19f,.078f,.115f,h*.38f,.15f,Frame);
                }
            }
            anchor = V.zero;
            turn = Quaternion.identity;
        }

        private void Roof(float left, float right, float low, float high, float front, float rear)
        {
            // End heights follow the actual roof pitches, including lean-to roofs.
            float width = right-left, depth=rear-front;
            V run = new V(width,high-low,0);
            V normal = V.Cross(Z,run).normalized;
            V start = new V(left,low,front);
            Box(start+.5f*(run+Z*depth)-Y*.13f,run,Y*.26f,Z*depth,Shadow);
            for(int s=0;s<2;s++)
                Box(start+run*.5f+(s==0?-.025f:depth+.025f)*Z-Y*.12f,run,Y*.33f,Z*.16f,Frame);
            if (Near)
            {
                int count = CeilToInt(depth/.8f);
                for(int k=0;k<count;k++)
                {
                    V center = start+Z*((k+.5f)*depth/count)+run*.5f-Y*.33f;
                    Box(center,run*1.008f,normal*.16f,Z*.139f,Oak);
                }
            }
            // Round the snow back beneath the fascia. Adjacent strips meet on the ridge.
            int nx = Near ? 10 : 3, nz = Near ? 14 : 4;
            V Point(int i,int j)
            {
                float u = (float)i/nx, v = (float)j/nz;
                V p = start+run*u+Z*(depth*v);
                float drift = PerlinNoise(61.7f+p.x*.51f,40.1f+p.z*.58f);
                float lip = (i==0 && low<high) || (i==nx && low>high) ? .115f : 0;
                return p+Y*(.235f+.29f*drift-lip-((j==0||j==nz) ? .083f:0));
            }
            for(int j=0;j<nz;j++)
            for(int i=0;i<nx;i++)
            {
                V a=Point(i,j), b=Point(i,j+1), c=Point(i+1,j+1), d=Point(i+1,j);
                Quad(a,b,c,d,Snow);
                if(j==0) Lip(a,d,-Z);
                if(j==nz-1) Lip(c,b,Z);
                if(i==0 && low<high) Lip(b,a,-X);
                if(i==nx-1 && low>high) Lip(d,c,X);
            }
        }

        private void Lip(V a,V b,V outwards)
        {
            V Rim(V p) => p + outwards*(.13f+.04f*Sin(4*p.x+2*p.z)) - Y*.089f;
            V Foot(V p) => p - Y*(.34f+.073f*Cos(3*p.x-3*p.z));
            V ra=Rim(a), rb=Rim(b);
            Quad(a,b,rb,ra,Snow);
            Quad(ra,rb,Foot(b),Foot(a),Ice);
        }

        private void Porch(float x,float z,float floor,float width,float depth,float yaw,float top)
        {
            anchor = new V(x,0,z);
            turn = Quaternion.Euler(0,yaw,0);
            Block(0,floor-.095f,depth*.5f,width,.19f,depth,Frame);
            if (Near && floor>.4f)
            {
                for(int i=0;i<8;i++)
                    Block(0,floor+.01f,depth*(i+.5f)/8,width,.035f,depth/8-.008f,Shade(Frame,Rand(.74f,1.08f)));
            }
            for(int s=-1;s<=1;s+=2)
            {
                float px=s*(width*.5f-.2f);
                Block(px,top*.5f,depth-.21f,.21f,top,.21f,Oak);
                if (!Near) continue;
                Block(px,.23f,depth-.21f,.42f,.59f,.42f,Rock);
                V brace=new V(-s*.91f,.88f,0);
                Box(new V(px-s*.44f,top-.55f,depth-.21f),brace,
                    V.Cross(Z,brace).normalized*.148f,Z*.16f,Frame);
            }
            Block(0,top-.13f,depth-.21f,width,.24f,.26f,Oak);
            Block(0,top+.015f,depth*.52f,width+.34f,.2f,depth+.48f,Frame);
            Block(0,top+.209f,depth*.51f,width+.42f,.21f,depth+.57f,Snow);
            if (Near)
            {
                // An irregular apron catches the snow at the outer edge of the porch.
                const int cuts=40;
                V Crest(float x) => new V(x, top+.323f+.034f*PerlinNoise(19+x*1.3f,4.8f), depth*1.01f+.115f);
                V Roll(V p)
                {
                    float drift=PerlinNoise(p.x*.84f+3,14.36f);
                    return p + Z*(.18f+.079f*drift) - Y*(.036f+.034f*drift);
                }
                V Drop(V p) => p - Y*(.116f+.071f*PerlinNoise(27+p.x*1.46f,3.43f));
                for (int i=0;i<cuts;i++)
                {
                    V a=Crest((width+.42f)*(i/(float)cuts-.5f));
                    V b=Crest((width+.42f)*((i+1f)/cuts-.5f));
                    V c=Roll(b), d=Roll(a), e=Drop(d), f=Drop(c);
                    Quad(a,d,c,b,Snow);
                    Quad(e,f,c,d,Snow);
                    Quad(e-Z*.11f,f-Z*.11f,f,e,Ice);
                    Quad(a-Y*.055f,a,b,b-Y*.055f,Snow);
                    if (i==0) Quad(a,a-Y*.22f,e,d,Ice);
                    if (i==cuts-1) Quad(b,c,f,b-Y*.22f,Ice);
                    if(i==4 || i==5 || i==8 || i==33 || i==35)
                    {
                        V tip = e-Y*Rand(.13f,.33f);
                        Quad(tip-X*.004f,tip+X*.004f,e+X*.035f+Y*.035f,e-X*.035f+Y*.035f,Ice);
                    }
                }
            }
            if(floor>.4f)
            {
                int steps = CeilToInt(floor/.22f);
                for(int i=0;i<steps;i++)
                {
                    float y=floor*(1f-(i+1f)/(steps+1));
                    Block(0,y*.5f,depth+.13f+i*.27f,width*.49f,y,.28f,Oak);
                }
            }
            anchor = V.zero;
            turn = Quaternion.identity;
        }

        private void Cottage()
        {
            // pCone26: stepped L plan, recessed porch on -Z, side wing on +X.
            const float eave=5.19f;
            Block(-2.17f,.1f,1.05f,6.08f,1.85f,8.1f,Rock);
            Block(2.84f,.095f,2.55f,4.07f,1.85f,5.12f,Rock);
            Facade(new V(-2.17f,0,-2.92f),180,6f,eave,true);
            Facade(new V(-2.17f,0,5.02f),0,6f,eave,false);
            Facade(new V(-5.17f,0,1.05f),-90,7.94f,eave,false);
            Facade(new V(.83f,0,-1.44f),90,2.96f,eave,false);
            Facade(new V(2.83f,0,.04f),180,4f,eave,false);
            Facade(new V(2.83f,0,5.02f),0,4f,eave,false);
            Facade(new V(4.83f,0,2.53f),90,4.98f,eave,true);
            Gable(-2.17f,-2.92f,3,eave,7.32f,true);
            Gable(-2.17f,5.02f,3,eave,7.32f,false);
            Roof(-6.24f,-2.17f,5.13f,7.52f,-3.88f,5.97f);
            Roof(-2.17f,1.77f,7.52f,5.13f,-3.88f,5.97f);
            Roof(.18f,5.59f,5.94f,5.13f,-.54f,5.91f);
            for(int j=0;j<2;j++)
            {
                float z=j==0?.04f:5.02f;
                V a=new V(.83f,eave,z), b=new V(4.83f,eave,z);
                if(j==0) Quad(b,a,a+Y*.65f,b+Y*.03f,planks);
                else Quad(a,b,b+Y*.03f,a+Y*.65f,planks);
            }
            Porch(-2.17f,-2.92f,1,5.89f,1.78f,180,4.58f);
            Block(5.45f,.32f,2.52f,1.25f,.63f,5.21f,Rock);
            Block(5.15f,.8f,2.52f,.65f,.4f,5.21f,Oak);
            // Walkable floorboards, rafters and ceiling behind the two open doors.
            if (Near)
            {
                Face(new V(-2.17f,1.031f,1.05f),X*6,-Z*7.94f,Shadow);
                Face(new V(2.83f,1.031f,2.53f),X*4,-Z*4.98f,Shadow);
                int count=30;
                float step=7.94f/count;
                for(int i=0;i<count;i++)
                {
                    float z=-2.92f+step*(i+.5f);
                    float end=z<.04f ? .83f : 4.83f;
                    Face(new V((end-5.17f)*.5f,1.048f,z),X*(end+5.17f),-Z*(step-.012f),
                         Shade(Frame,Rand(.68f,.94f)));
                }
                for(float z=-2.68f;z<4.96f;z+=1.19f)
                    Block(-2.17f,4.57f,z,6,.24f,.19f,Oak);
            }
            Block(-2.17f,4.76f,1.05f,6,.16f,7.94f,Frame);
            Block(2.83f,4.76f,2.53f,4,.16f,4.98f,Frame);
            Chimney(-3.89f,2.65f,6.09f,8.22f);
        }

        private void Chimney(float x,float z,float bottom,float top)
        {
            Block(x,.5f*(top+bottom),z,.86f,top-bottom,.8f,Rock);
            Block(x,top-.25f,z,1.05f,.13f,1.02f,Shadow);
            Block(x,top-.105f,z,1.13f,.17f,1.09f,Snow);
            Block(x,top,z,.61f,.05f,.52f,Shadow);
        }

        private void Town()
        {
            bool tower = style==3;
            float x=style==2?-.18f:-.08f;
            float z=tower?.78f:-.79f;
            float half=tower?2.7f:4.12f;
            float eave=tower?12.65f:8.57f;
            float ridge=eave+2.72f;
            Block(x,.16f,z,6.81f,2.4f,half*2+.16f,Rock);
            Facade(new V(x,0,z-half),180,6.67f,eave,style==1);
            Facade(new V(x,0,z+half),0,6.67f,eave,style!=1);
            Facade(new V(x-3.335f,0,z),-90,half*2,eave,false);
            Facade(new V(x+3.335f,0,z),90,half*2,eave,false);
            Gable(x,z-half,3.335f,eave,ridge,true);
            Gable(x,z+half,3.335f,eave,ridge,false);
            Roof(x-4.08f,x,eave+.01f,ridge+.11f,z-half-.79f,z+half+.79f);
            Roof(x,x+4.08f,ridge+.11f,eave+.01f,z-half-.79f,z+half+.79f);
            if (style==1) Porch(x,z-half,.14f,4.54f,1.97f,180,4.46f);
            if (style!=2) Porch(x,z+half,.14f,4.98f,1.61f,0,3.23f);
            if (!tower)
            {
                Chimney(x+2.1f,z+(style==1 ? 1.93f:-1.89f),eave,12.22f);
                return;
            }
            // Raised belfry with open dark reveals, corner pillars and steep metal cap.
            Block(x,15.44f,z,1.91f,1.32f,1.91f,Rock);
            Block(x,16.12f,z,2.15f,.24f,2.15f,Frame);
            Block(x,16.94f,z,1.29f,1.69f,1.29f,Shadow);
            for (int s=-1;s<=1;s+=2)
            for (int t=-1;t<=1;t+=2)
                Block(x+s*.79f,16.94f,z+t*.79f,.18f,1.75f,.18f,Oak);
            Block(x,17.79f,z,2.36f,.19f,2.36f,Shadow);
            for(int i=0;i<4;i++)
            {
                turn=Quaternion.Euler(0,i*90,0);
                anchor=new V(x,17.87f,z);
                Quad(new V(-1.19f,0,1.19f),new V(1.19f,0,1.19f),
                     new V(.04f,1.66f,.04f),new V(-.04f,1.66f,.04f),Snow);
            }
            turn=Quaternion.identity;
            anchor=V.zero;
            Block(x,19.56f,z,.14f,.48f,.14f,Oak);
        }

        public Mesh Build()
        {
            if (style==0) Cottage(); else Town();
            var mesh=new Mesh { name = $"Lodge{style}_{lod}" };
            mesh.SetVertices(vertices);
            mesh.SetUVs(0,uv);
            mesh.SetColors(colors);
            mesh.SetTriangles(indices,0);
            mesh.RecalculateNormals();
            // Smooth shared snow points only. Timber corners and joints stay sharp.
            var normals = mesh.normals;
            var drifts = new Dictionary<V,V>();
            for (int i=0; i<vertices.Count; i++)
            {
                if (colors[i].a!=Snow.a || normals[i].y<.25f) continue;
                drifts.TryGetValue(vertices[i],out V sum);
                drifts[vertices[i]] = sum + normals[i];
            }
            for (int i=0; i<vertices.Count; i++)
                if (colors[i].a==Snow.a && normals[i].y>=.25f)
                    normals[i] = drifts[vertices[i]].normalized;
            mesh.normals = normals;
            mesh.RecalculateBounds();
            return mesh;
        }
    }
}
