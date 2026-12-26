Shader "Snowscape/Alpine Ground"
{
    Properties
    {
        [Normal] _Snow("Wind-packed snow", 2D) = "bump" {}
        [Normal] _Cliff("Exposed rock", 2D) = "bump" {}
        _Drift("Drift pattern", 2D) = "gray" {}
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
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile_fragment _ _SHADOWS_SOFT
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            TEXTURE2D(_Snow);  SAMPLER(sampler_Snow);
            TEXTURE2D(_Cliff); SAMPLER(sampler_Cliff);
            TEXTURE2D(_Drift); SAMPLER(sampler_Drift);
            struct Attributes
            {
                float3 positionOS : POSITION;
                float3 normalOS : NORMAL;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };
            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                half3 normalWS : TEXCOORD1;
                half fog : TEXCOORD2;
                half3 ambient : TEXCOORD3;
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
                o.fog = ComputeFogFactor(o.positionCS.z);
                return o;
            }
            half4 Frag(Varyings i) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i);
                float3 p = i.positionWS;
                half3 n = normalize(i.normalWS);
                // Project in metres across the original palette-mapped meshes and their seams.
                half ripple = SAMPLE_TEXTURE2D(_Drift, sampler_Drift, (p.xz + p.y * float2(.36, .73)) * .043).r;
                half2 powder = UnpackNormal(SAMPLE_TEXTURE2D(_Snow, sampler_Snow, p.xz * .24)).xy;
                half2 crag = UnpackNormal(SAMPLE_TEXTURE2D(_Cliff, sampler_Cliff,
                    float2(p.x * .76 + p.z * .65, p.y + p.z * .13) * .046)).xy;
                half snow = smoothstep(.31h, .72h, n.y + (ripple - .5h) * .42h + crag.y * .25h);
                half3 rough = half3(crag.x * n.z, crag.y, -crag.x * n.x);
                n = normalize(n + lerp(rough * .64h, half3(powder.x, 0, powder.y) * .79h, snow));
                half3 rock = lerp(half3(.14,.17,.21), half3(.36,.37,.39), saturate(ripple + .32h * crag.x));
                half3 frost = lerp(half3(.69,.79,.88), half3(.94,.96,.98), ripple);
                half3 baseColor = lerp(rock, frost, snow);
                #if defined(_MAIN_LIGHT_SHADOWS_SCREEN)
                    float4 coord = ComputeScreenPos(TransformWorldToHClip(p));
                #else
                    float4 coord = TransformWorldToShadowCoord(p);
                #endif
                Light sun = GetMainLight(coord);
                half3 light = sun.color * sun.shadowAttenuation * sun.distanceAttenuation;
                half diffuse = saturate((dot(n, sun.direction) + snow * .12h) * (1 - snow * .10h));
                half3 view = GetWorldSpaceNormalizeViewDir(p);
                half glint = pow(saturate(dot(n, SafeNormalize(sun.direction + view))), 74.0h);
                half3 rgb = baseColor * (max(i.ambient, half3(.11,.15,.21)) + light * diffuse)
                    + light * (.055h + snow * .08h) * glint;
                return half4(MixFog(rgb, i.fog), 1);
            }
            ENDHLSL
        }
        UsePass "Universal Render Pipeline/Lit/ShadowCaster"
        UsePass "Universal Render Pipeline/Lit/DepthOnly"
        UsePass "Universal Render Pipeline/Lit/DepthNormals"
    }
}
