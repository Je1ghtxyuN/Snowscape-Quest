Shader "Snowscape/High Altitude Sky"
{
    Properties
    {
        [NoScaleOffset] _Tex ("Daylight panorama", Cube) = "grey" {}
    }
    SubShader
    {
        Tags { "Queue"="Background" "RenderType"="Background" "PreviewType"="Skybox" "RenderPipeline"="UniversalPipeline" }
        Cull Off ZWrite Off
        Pass
        {
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_instancing
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            TEXTURECUBE(_Tex);
            SAMPLER(sampler_Tex);
            struct Attributes {
                float4 vertex : POSITION;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };
            struct Varyings {
                float4 clip : SV_POSITION;
                float3 direction : TEXCOORD0;
                UNITY_VERTEX_OUTPUT_STEREO
            };
            Varyings Vert(Attributes v)
            {
                Varyings o = (Varyings)0;
                UNITY_SETUP_INSTANCE_ID(v);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
                o.clip = TransformObjectToHClip(v.vertex.xyz);
                o.direction = v.vertex.xyz;
                return o;
            }
            half4 Frag(Varyings i) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i);
                half3 ray = normalize(i.direction);
                half3 sky = SAMPLE_TEXTURECUBE(_Tex,sampler_Tex,ray).rgb;
                half cloud = dot(sky,half3(.22,.68,.10));
                half3 blue = lerp(cloud.xxx,sky,.74h)*.94h + half3(.035,.063,.09);
                half glow = saturate(dot(ray,_MainLightPosition.xyz));
                half veil = smoothstep(.015h,.39h,ray.y);
                half3 horizon = lerp(unity_FogColor.rgb,half3(.88,.84,.74),.52h*Pow4(glow));
                half3 color = lerp(horizon,blue,veil*.94h);
                color += half3(.57,.45,.31)*pow(glow,33.0h);
                return half4(color,1);
            }
            ENDHLSL
        }
    }
}
