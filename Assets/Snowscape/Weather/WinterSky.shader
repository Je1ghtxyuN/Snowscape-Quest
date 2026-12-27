Shader "Snowscape/High Altitude Sky"
{
    Properties
    {
        [NoScaleOffset] _Polar ("Curtains RGB and stars A", 2D) = "black" {}
        [NoScaleOffset] _Tex ("Daylight panorama", Cube) = "grey" {}
    }
    SubShader
    {
        Tags { "Queue"="Background" "RenderType"="Background" "PreviewType"="Skybox" "RenderPipeline"="UniversalPipeline" }
        Cull Off ZWrite Off
        Pass
        {
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_instancing
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            float4 _ValleySun, _ValleyMoon;
            float _ValleyNight, _ValleyWind;
            TEXTURE2D(_Polar);
            SAMPLER(sampler_Polar);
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
            // Latitude/longitude only for the aurora lookup. Gradients at the
            // longitude wrap would otherwise leave a blurred stripe in stereo.
            float3 PolarSky(float3 ray, float cloud)
            {
                float lat = saturate(ray.y);
                float2 uv = float2(.5 + atan2(ray.x, ray.z)*.159154943,
                    asin(lat)*.63661977);
                float2 dx = ddx(uv);
                float2 dy = ddy(uv);
                dx.x -= round(dx.x);
                dy.x -= round(dy.x);
                float stars = SAMPLE_TEXTURE2D_GRAD(_Polar,sampler_Polar,uv,dx,dy).a;
                float t = _ValleyWind;
                float2 wave = sin(ray.xz*7 + t*float2(.071,-.052));
                float sway = dot(wave, float2(.006,.004)) + .002*sin(28*ray.x - .134*t);
                float2 drift = float2(sway + .016*sin(t*.041), sway*.54 + .004*cos(t*.079 + 9*ray.z));
                float3 field = SAMPLE_TEXTURE2D_GRAD(_Polar,sampler_Polar,uv+drift,dx,dy).rgb;
                float pulse = .83 + .17*sin(4*ray.z + t*.215 + 2*wave.x);
                float3 light = field*field*pulse*_ValleyMoon.w;
                float3 base = lerp(float3(.014,.038,.092),float3(.0016,.004,.021),
                    smoothstep(.035,.77,lat));
                base += .013 * cloud * float3(.35,.61,.94);
                float3 moon = _ValleyMoon.xyz;
                float radius = length(ray-moon);
                float halo = .00021 / (.0016 + radius*radius);
                float disk = 1 - smoothstep(.0165,.0185,radius);
                float3 lunar = float3(.69,.86,1) * (halo + disk*(1.46-.44*smoothstep(.006,.018,radius)));
                float3 air = light * float3(.84,.94,1.15) + stars * sqrt(stars) * float3(.75,.89,1.12);
                return base + lunar + air * smoothstep(.04,.27,lat) * (1-smoothstep(.97,1.,lat));
            }

            half4 Frag(Varyings i) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i);
                float3 ray = normalize(i.direction);
                half3 sky = SAMPLE_TEXTURECUBE(_Tex,sampler_Tex,ray).rgb;
                half cloud = dot(sky,half3(.22,.68,.10));
                float3 sun = dot(_ValleySun.xyz,_ValleySun.xyz) > .5 ?
                    _ValleySun.xyz : _MainLightPosition.xyz;
                float glow = saturate(dot(ray,sun));
                half veil = smoothstep(.015,.39,ray.y);
                half3 blue = lerp(cloud.xxx,sky,.74h)*.94h + half3(.035,.063,.09);
                half3 horizon = lerp(unity_FogColor.rgb,half3(.88,.84,.74),.52*Pow4(glow));
                half3 day = lerp(horizon,blue,veil*.94h) + half3(.57,.45,.31)*pow(glow,33.);
                float towards = .42 + .58*Pow4(glow);
                float rim = exp2(-4.3*max(0,ray.y));
                float3 dusk = lerp(float3(.045,.067,.162),float3(1,.32,.093),rim*towards);
                float3 cloudColor = lerp(float3(.33,.15,.23),float3(1.24,.47,.14),towards);
                dusk += cloud*cloudColor*(.65+rim*.32);
                dusk += float3(1,.44,.09) * (.68*pow(glow,16.) + 1.5*pow(glow,280.));
                float3 result = lerp(day,dusk,_ValleySun.w);
                result += float3(2.4,1.8,.91)*(1 - smoothstep(.014,.016,length(ray-sun)));
                UNITY_BRANCH if (_ValleyNight > .001)
                    result = lerp(result,PolarSky(ray,cloud),_ValleyNight);
                return half4(lerp(unity_FogColor.rgb,result,smoothstep(-.02,.165,ray.y)),1);
            }
            ENDHLSL
        }
    }
}
