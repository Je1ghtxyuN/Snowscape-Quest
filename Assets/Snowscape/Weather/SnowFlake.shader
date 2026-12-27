Shader "Snowscape/Drifting Snow"
{
    Properties
    {
        [MainTexture] _BaseMap("Snowflake atlas", 2D) = "white" {}
        _Powder("Powder", Range(0, 1)) = 0
        _Near("Near fade start", Float) = 0.65
        _Far("Far fade end", Float) = 24
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "Queue"="Transparent" "RenderType"="Transparent" }
        Pass
        {
            Blend SrcAlpha OneMinusSrcAlpha
            Cull Off
            ZWrite Off
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_instancing
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            TEXTURE2D(_BaseMap);
            SAMPLER(sampler_BaseMap);
            CBUFFER_START(UnityPerMaterial)
                float _Powder, _Near, _Far;
            CBUFFER_END
            float _ValleyNight;
            struct Attributes
            {
                float4 positionOS : POSITION;
                float2 uv : TEXCOORD0;
                half4 color : COLOR;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };
            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float2 uv : TEXCOORD0;
                half4 color : COLOR;
                UNITY_VERTEX_OUTPUT_STEREO
            };
            Varyings Vert(Attributes v)
            {
                Varyings o = (Varyings)0;
                UNITY_SETUP_INSTANCE_ID(v);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
                float3 world = TransformObjectToWorld(v.positionOS.xyz);
                float d = distance(world, GetCameraPositionWS());
                o.positionCS = TransformWorldToHClip(world);
                o.uv = v.uv;
                o.color = v.color;
                o.color.rgb *= lerp(half3(1,1,1),half3(.18,.31,.51),_ValleyNight);
                // 近眼淡出，避免雪花在左右眼前突然闪过。远景在发射盒边缘之前淡出。
                o.color.a *= smoothstep(_Near, _Near + 0.9, d) * (1.0 - smoothstep(_Far * 0.63, _Far, d));
                return o;
            }
            half4 Frag(Varyings i) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i);
                half4 flake = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, i.uv);
                half2 p = i.uv * 2.0h - 1.0h;
                half powder = saturate(1.0h - dot(p,p));
                return half4(i.color.rgb, i.color.a * lerp(flake.a, powder * powder, _Powder));
            }
            ENDHLSL
        }
    }
}
