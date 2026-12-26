Shader "Snowscape/Alpine Ground"
{
    Properties
    {
        [Normal] _Snow("Wind-packed snow", 2D) = "bump" {}
        [Normal] _Cliff("Mineral relief", 2D) = "bump" {}
        _Strata("Rock colour", 2D) = "gray" {}
        _Drift("Drift pattern", 2D) = "gray" {}
        [HideInInspector] _Backdrop("Distant untreated mesh", Float) = 0
        [HideInInspector] _Cull("Cull", Float) = 2
        [HideInInspector] _ZWrite("Write depth", Float) = 1
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Opaque" "Queue"="Geometry" }
        Pass
        {
            Tags { "LightMode"="UniversalForwardOnly" }
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma target 3.0
            #pragma multi_compile_instancing
            #pragma multi_compile_fog
            #pragma multi_compile_local_fragment _ _ALPINE_DISTANT
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            TEXTURE2D(_Snow);  SAMPLER(sampler_Snow);
            TEXTURE2D(_Cliff); SAMPLER(sampler_Cliff);
            TEXTURE2D(_Strata); SAMPLER(sampler_Strata);
            TEXTURE2D(_Drift); SAMPLER(sampler_Drift);
            CBUFFER_START(UnityPerMaterial)
                half _Backdrop;
            CBUFFER_END
            struct Attributes
            {
                float3 positionOS : POSITION;
                float3 normalOS : NORMAL;
                half4 stone : COLOR;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };
            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                half3 normalWS : TEXCOORD1;
                half fog : TEXCOORD2;
                half3 ambient : TEXCOORD3;
                half4 stone : TEXCOORD4;
                UNITY_VERTEX_OUTPUT_STEREO
            };
            Varyings Vert(Attributes v)
            {
                Varyings o = (Varyings)0;
                UNITY_SETUP_INSTANCE_ID(v);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
                o.positionWS = TransformObjectToWorld(v.positionOS);
                o.positionCS = TransformWorldToHClip(o.positionWS);
                o.normalWS = TransformObjectToWorldNormal(v.normalOS);
                o.ambient = SampleSH(o.normalWS);
                o.stone = lerp(v.stone, half4(1,.54,0,1), _Backdrop);
                o.fog = ComputeFogFactor(o.positionCS.z);
                return o;
            }
            half4 Frag(Varyings i) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i);
                float3 p = i.positionWS;
                half3 n = normalize(i.normalWS);
                // The importer stores concavity, strata, surface family and distant
                // peaks per vertex. Keeping the projection in metres hides FBX UV seams.
                half ao = i.stone.r;
                half bed = i.stone.g;
                half wall = 1 - step(.08h, abs(i.stone.b - .25h));
                half street = 1 - step(.08h, abs(i.stone.b - .50h));
                half ice = step(.8h, i.stone.b);
                half peak = i.stone.a;
                float2 windUV = p.xz + p.y * float2(.36, .73);
                half wind = SAMPLE_TEXTURE2D(_Drift, sampler_Drift, windUV * .058).r;
                half fleck = SAMPLE_TEXTURE2D(_Drift, sampler_Drift, windUV.yx * .36).r;
                half3 w = n*n;
                w *= w;
                w /= max(.001h, dot(w, half3(1,1,1)));
                float3 uv = p * ( .132 + .19 * wall + .28 * street - .107 * peak );
                uv.y = uv.y * 1.21 + uv.z * .13 - uv.x * .085;
                half3 stone = SAMPLE_TEXTURE2D(_Strata,sampler_Strata,uv.zy).rgb * w.x
                            + SAMPLE_TEXTURE2D(_Strata,sampler_Strata,uv.xz).rgb * w.y
                            + SAMPLE_TEXTURE2D(_Strata,sampler_Strata,uv.xy).rgb * w.z;
                half2 nx = UnpackNormal(SAMPLE_TEXTURE2D(_Cliff,sampler_Cliff,uv.zy)).xy;
                half2 nz = UnpackNormal(SAMPLE_TEXTURE2D(_Cliff,sampler_Cliff,uv.xy)).xy;
                // The horizontal projection contributes no Y to grain. Dropping it
                // and snow micro-normals leaves the distant snow line unchanged.
                #if defined(_ALPINE_DISTANT)
                    half2 ny = half2(0,0);
                    half3 pack = half3(0,0,0);
                #else
                    half2 ny = UnpackNormal(SAMPLE_TEXTURE2D(_Cliff,sampler_Cliff,uv.xz)).xy;
                    half2 powder = UnpackNormal(SAMPLE_TEXTURE2D(_Snow, sampler_Snow, p.xz * .28)).xy;
                    half2 crust = UnpackNormal(SAMPLE_TEXTURE2D(_Snow, sampler_Snow,
                        (p.xz + p.y * .61).yx * 1.72)).xy;
                    half3 pack = half3(powder.x*.64h + crust.y*.37h, 0, powder.y*.64h + crust.x*.37h);
                #endif
                half3 grain = half3(0,nx.y,nx.x)*w.x + half3(ny.x,0,ny.y)*w.y + half3(nz.x,nz.y,0)*w.z;
                half luminance = dot(stone,half3(.25,.65,.1));
                half3 rock = lerp(luminance.xxx, stone, .24h) * half3(.87,.91,1.0)
                    * (.64h + .49h*bed + wind*.23h);
                rock = lerp(rock, half3(.095,.235,.34) + luminance * half3(.45,.72,.84), ice*.86h);
                half deposited = n.y + (wind-.5h)*.55h + (fleck-.5h)*.26h
                    + grain.y*.18h + (.19h-luminance)*.48h + (1-ao)*.37h;
                // Wind-scoured vertical faces, snow caught in recesses and mortar.
                half edge = .64h + .12h*wall - peak * (.12h + .18h*saturate(p.y*.004h));
                half snow = smoothstep(edge-.10h,edge+.10h,deposited);
                snow = lerp(snow, smoothstep(.52h,.73h,wind*.68h + fleck*.39h +
                    (1-ao)*.48h - luminance*.6h), street);
                n = normalize(n + lerp(grain*.77h, pack, snow));
                half3 frost = lerp(half3(.595,.689,.775),half3(.89,.936,.98),
                    saturate(wind*.7h + fleck*.24h + .16h*bed));
                half3 baseColor = lerp(rock, frost, snow);
                #if defined(_ALPINE_DISTANT)
                    Light sun = GetMainLight();
                #elif defined(_MAIN_LIGHT_SHADOWS_SCREEN)
                    Light sun = GetMainLight(ComputeScreenPos(TransformWorldToHClip(p)));
                #else
                    Light sun = GetMainLight(TransformWorldToShadowCoord(p));
                #endif
                half3 light = sun.color * sun.shadowAttenuation * sun.distanceAttenuation;
                half diffuse = saturate((dot(n, sun.direction) + snow * .10h) / (1 + snow * .1h));
                half3 view = GetWorldSpaceNormalizeViewDir(p);
                half glint = pow(saturate(dot(n, SafeNormalize(sun.direction + view))), 62.0h + 64.0h*snow);
                half rim = Pow4(1.0h - saturate(dot(view,n)));
                half3 rgb = baseColor * (max(i.ambient, half3(.095,.117,.143))*ao + light*diffuse)
                    * ao + light*(.035h + ice*.14h + snow*.085h)*glint;
                rgb += rim * (.044h*snow + .072h*ice) * half3(.62,.79,1);
                // The backdrop is hundreds of metres out. Avoid uniformly blue
                // cut-outs even when exponential fog is saturated.
                return half4(lerp(MixFog(rgb,i.fog),rgb,.32h*peak), 1);
            }
            ENDHLSL
        }
        UsePass "Universal Render Pipeline/Lit/ShadowCaster"
        UsePass "Universal Render Pipeline/Lit/DepthOnly"
        UsePass "Universal Render Pipeline/Lit/DepthNormals"
    }
}
