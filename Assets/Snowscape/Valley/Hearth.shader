Shader "Snowscape/Hearth"
{
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "Queue"="Transparent" "RenderType"="Transparent" }
        Pass
        {
            Blend One OneMinusSrcAlpha
            ZWrite Off
            Cull Off
            HLSLPROGRAM
            #pragma target 3.0
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_instancing
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            struct Input
            {
                float3 positionOS : POSITION;
                float2 uv : TEXCOORD0;
                half4 color : COLOR;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };
            struct Output
            {
                float4 positionCS : SV_POSITION;
                float2 uv : TEXCOORD0;
                half4 state : TEXCOORD1;
                UNITY_VERTEX_OUTPUT_STEREO
            };
            Output Vert(Input v)
            {
                Output o = (Output)0;
                UNITY_SETUP_INSTANCE_ID(v);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
                float3 world = TransformObjectToWorld(v.positionOS);
                o.positionCS = TransformWorldToHClip(world);
                o.uv = v.uv;
                float dist = distance(world, GetCameraPositionWS());
                o.state = half4(v.color.rg, smoothstep(.12, .52, dist) *
                    (1.0 - smoothstep(36.0, 56.0, dist)), v.color.a);
                return o;
            }
            half4 Frag(Output i) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i);
                float2 p = i.uv * 2 - 1;
                float life = i.state.a;
                float visibility = i.state.b * smoothstep(0, .34, life) * (1 - smoothstep(.86, 1, life));
                float phase = i.state.r * 12.57;
                if (i.state.g > .5)
                {
                    float d = saturate(1 - dot(p,p));
                    float glow = d*d;
                    float coal = glow*glow*glow;
                    half3 heat = lerp(half3(1,.073,.004),half3(1.8,.72,.11),life*coal);
                    return half4(heat*(.35*glow+coal),.52*coal)*visibility;
                }

                // A rising, narrowing sheet. Both eyes sample the same particle-local flow.
                float y = i.uv.y;
                float t = _Time.y * 10.2 + phase;
                float curl = sin(8.1*y-t) + .39*sin(18.2*y-1.53*t+phase);
                float x = p.x - (.052 + .24*y*y)*curl;
                float edge = sin(13*x + 16*y - 1.74*t) * .054 + sin(7*x-9*y+t)*.069;
                float radius = (.72 - .62*y*y + edge) * smoothstep(.015,.31,y);
                float field = radius - abs(x);
                float envelope = smoothstep(0,.14,y)*(1-smoothstep(.76,1,y))
                    * (1-smoothstep(.76,1,abs(p.x)));
                float body = smoothstep(-.135,.092,field);
                float halo = smoothstep(-.45,.18,field);
                float hot = smoothstep(.045,.54,field) * smoothstep(.13,.70,life) *
                    (1-smoothstep(.27,.85,y));
                half3 tint = lerp(half3(.76,.048,.002),half3(1.2,.28,.009),body*life);
                tint = lerp(tint,half3(1.52,1.02,.19),hot);
                float alpha = (.61*body+.078*halo) * envelope * visibility;
                return half4(tint*alpha,alpha*.86);
            }
            ENDHLSL
        }
    }
}
