Shader "Snowscape/Winter Workshop"
{
    Properties
    {
        _Surfaces("Pigment, relief XY, gloss", 2DArray) = "" {}
        [HideInInspector] _Cull("Cull",Float) = 2
        [HideInInspector] _ZWrite("Depth",Float) = 1
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Opaque" "Queue"="Geometry" }
        Pass
        {
            Tags { "LightMode"="UniversalForwardOnly" }
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_instancing
            #pragma multi_compile_fog
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            #include "Packages/com.unity.render-pipelines.core/ShaderLibrary/Color.hlsl"

            TEXTURE2D_ARRAY(_Surfaces); SAMPLER(sampler_Surfaces);

            float _ValleyNight;
            struct App
            {
                float4 p : POSITION;
                float3 n : NORMAL;
                float4 t : TANGENT;
                half4 tint : COLOR;
                float2 uv : TEXCOORD0;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };
            struct Varyings
            {
                float4 pos : SV_POSITION;
                float3 world : TEXCOORD0;
                half3 normal : TEXCOORD1;
                half4 tangent : TEXCOORD2;
                float3 st : TEXCOORD3;
                half4 tint : TEXCOORD4;
                half4 sky : TEXCOORD5;
                half3 response : TEXCOORD6;
                UNITY_VERTEX_OUTPUT_STEREO
            };

            Varyings Vert(App v)
            {
                Varyings o=(Varyings)0;
                UNITY_SETUP_INSTANCE_ID(v);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
                o.world=TransformObjectToWorld(v.p.xyz);
                o.pos=TransformWorldToHClip(o.world);
                o.normal=TransformObjectToWorldNormal(v.n);
                o.tangent=half4(TransformObjectToWorldDir(v.t.xyz),v.t.w*GetOddNegativeScale());
                o.sky=half4(SampleSH(o.normal),ComputeFogFactor(o.pos.z));

                // Layers are shared by different finishes. Only a single filtered
                // lookup is needed to read the grain, tangent slopes and gloss.
                uint kind=(uint)round(v.tint.a*255);
                float slice=0, scale=.92;
                half metal=0, frost=0, emission=0;
                if(kind==1 || kind==6) {slice=1; scale=1.7; metal=kind==6?.74h:.57h;}
                else if(kind==2 || kind==11) {slice=2; scale=.96; emission=kind==11?1:0;}
                else if(kind==3) {slice=3; scale=1.7; frost=1;}
                else if(kind==4 || kind==5) {slice=4; scale=kind==4?1.08:3.1;}
                else if(kind==7 || kind==8) {slice=5; scale=2.0;}
                else if(kind==9) {slice=3; scale=.32; metal=.72h;}
                else if(kind==10) {slice=6; scale=1.25;}
                o.st=float3(v.uv*scale,slice);
                float3 pivot=TransformObjectToWorld(float3(0,0,0));
                half variation=frac(dot(pivot.xz,float2(.37,.132)));
                o.tint=v.tint;
                if(kind==0 || kind==10)
                    o.tint.rgb*=lerp(half3(.87,.91,.95),half3(1.08,1.06,1.02),variation);
                #if !defined(UNITY_COLORSPACE_GAMMA)
                    o.tint.rgb=SRGBToLinear(o.tint.rgb);
                #endif
                o.tint.a=kind==9?1:0;
                o.response=half3(metal,frost,emission);
                return o;
            }
            half4 Frag(Varyings i) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i);
                half4 detail=SAMPLE_TEXTURE2D_ARRAY(_Surfaces,sampler_Surfaces,i.st.xy,round(i.st.z));
                half3 n=normalize(i.normal);
                half3 b=cross(n,i.tangent.xyz)*i.tangent.w;
                half2 slope=detail.gb*2-1;
                n=normalize(n+slope.x*i.tangent.xyz+slope.y*b);
                half3 eye=GetWorldSpaceNormalizeViewDir(i.world);
                half3 base=i.tint.rgb*(detail.r*1.84h+.08h);
                half metal=i.response.x;
                half frost=i.response.y;
                half gloss=lerp(detail.a,.91h,i.tint.a);
                #if defined(_MAIN_LIGHT_SHADOWS_SCREEN)
                    float4 shadow=ComputeScreenPos(TransformWorldToHClip(i.world));
                #else
                    float4 shadow=TransformWorldToShadowCoord(i.world);
                #endif
                Light light=GetMainLight(shadow);
                half3 key=light.color*light.shadowAttenuation*light.distanceAttenuation;
                half diffuse=saturate(dot(n,light.direction)+frost*.075h);
                half daylight=1-.72h*saturate(_ValleyNight);
                half3 ambient=max(half3(.115,.132,.16)*daylight,i.sky.rgb);
                half3 lit=base*(ambient+key*diffuse)*(1-.46h*metal);
                half3 h=SafeNormalize(light.direction+eye);
                half shine=pow(saturate(dot(n,h)),lerp(9.h,138.h,gloss*gloss));
                half rim=1-saturate(dot(n,eye));
                half3 spec=lerp(half3(.035h,.035h,.035h),base,metal);
                lit+=shine*key*diffuse*spec*(.46h+3.4h*gloss);
                half horizon=saturate(reflect(-eye,n).y*2+.48h);
                half3 env=lerp(half3(.09,.095,.105),half3(.55,.73,.94),horizon);
                lit+=env*daylight*(metal*gloss)*lerp(spec,.73h,rim*rim);
                lit+=i.response.z*half3(1.7h,.23h,.022h)*smoothstep(.34h,.7h,detail.r);
                return half4(MixFog(lit,i.sky.a),1);
            }
            ENDHLSL
        }
        UsePass "Universal Render Pipeline/Lit/ShadowCaster"
        UsePass "Universal Render Pipeline/Lit/DepthOnly"
        UsePass "Universal Render Pipeline/Lit/DepthNormals"
    }
}
