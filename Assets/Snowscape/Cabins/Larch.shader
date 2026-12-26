Shader "Snowscape/Weathered Larch"
{
    Properties
    {
        _Fiber("Grain, mineral, stain, pits", 2D) = "gray" {}
        [HideInInspector] _Cull("Cull", Float) = 2
        [HideInInspector] _ZWrite("Depth", Float) = 1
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
            #pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            #include "Packages/com.unity.render-pipelines.core/ShaderLibrary/Color.hlsl"
            TEXTURE2D(_Fiber); SAMPLER(sampler_Fiber);
            struct Vertex
            {
                float3 p : POSITION;
                float3 n : NORMAL;
                half4 tint : COLOR;
                float2 uv : TEXCOORD0;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };
            struct Pixel
            {
                float4 pos : SV_POSITION;
                float3 world : TEXCOORD0;
                half3 normal : TEXCOORD1;
                float2 uv : TEXCOORD2;
                half4 tint : TEXCOORD3;
                half4 skyFog : TEXCOORD4;
                half3 room : TEXCOORD5;
                UNITY_VERTEX_OUTPUT_STEREO
            };
            Pixel Vert(Vertex v)
            {
                Pixel o = (Pixel)0;
                UNITY_SETUP_INSTANCE_ID(v);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
                o.world = TransformObjectToWorld(v.p);
                o.pos = TransformWorldToHClip(o.world);
                o.normal = TransformObjectToWorldNormal(v.n);
                o.uv = v.uv;
                o.tint = v.tint;
                // Derive lamps from the house position and the aperture's packed index.
                // All four vertices see the same room, even when its LOD changes.
                float3 home = TransformObjectToWorld(float3(0,0,0));
                float house = frac(dot(home.xz, float2(.3087,.1681)));
                if (v.tint.a > .85h)
                {
                    float id = floor(v.uv.x * .5);
                    o.uv.x = v.uv.x - 2 * id;
                    float room = frac((id + 7.276*house) * .618034);
                    o.room = half3(room, frac(id*.417+house*.63), frac(id*.247+house*3.117));
                }
                else if (v.tint.a < .2h)
                    o.tint.rgb *= lerp(half3(.87,.91,.94),half3(1.12,1.06,.99),house);
                #if !defined(UNITY_COLORSPACE_GAMMA)
                    o.tint.rgb = SRGBToLinear(o.tint.rgb);
                #endif
                o.skyFog = half4(SampleSH(o.normal), ComputeFogFactor(o.pos.z));
                return o;
            }

            half4 Frag(Pixel input) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(input);
                float3 p = input.world;
                half3 n = normalize(input.normal);
                half3 tint = input.tint.rgb;
                float2 uv = input.uv;
                half4 grain = SAMPLE_TEXTURE2D(_Fiber, sampler_Fiber, uv * .42);
                half4 patina = SAMPLE_TEXTURE2D(_Fiber, sampler_Fiber, (p.xz + float2(.51,.88)*p.y) * .135);
                half snow = 0;
                half3 glazing = 0;
                half bump = 0;
                // Vertex alpha encodes wood, masonry, snow and glazed panes.
                if (input.tint.a < .2h)
                {
                    half streak = SAMPLE_TEXTURE2D(_Fiber,sampler_Fiber,uv * float2(.19,.6)).r;
                    half erosion = saturate(1.1h*patina.g - .37h + .24h*(grain.b-.5h));
                    half weather = smoothstep(.43h,.82h,erosion);
                    half soot = smoothstep(.21h,.53h,grain.r);
                    tint = lerp(tint, half3(.24,.217,.19), weather*.52h);
                    tint *= (.30h + 1.20h*grain.r + .20h*soot) *
                            (.55h + .72h*streak + .21h*patina.b + .09h*grain.a);
                    bump = (grain.r - .5h) * .37h + (streak - .47h)*.16h;
                }
                else if (input.tint.a < .5h)
                {
                    float2 block = uv * float2(1.63,3.37);
                    block.x += floor(block.y)*.5;
                    float2 edge = .5 - abs(frac(block + .085*(grain.ga-.5))-.5);
                    float seam = min(edge.x * 2, edge.y);
                    float aa = min(.15, fwidth(uv.y)*1.5);
                    half mortar = smoothstep(.016-aa, .054+aa, seam);
                    half stain = frac(dot(floor(block), float2(.347,.803)));
                    tint *= (.51h + grain.g*.54h + .36h*stain + .16h*patina.b) * lerp(.53h,1.h,mortar);
                    bump = (grain.g-.5h)*.32h + (.8h-mortar)*.18h;
                }
                else if (input.tint.a < .85h)
                {
                    tint *= .85h + .2h*patina.b + .08h*grain.a;
                    snow = 1;
                    bump = (grain.g-.5h)*.07h;
                }
                else
                {
                    float2 arch = abs(uv * 2 - 1);
                    half shade = 1.h - .54h * saturate(dot(arch,arch)*.64h);
                    half3 viewDir = GetWorldSpaceNormalizeViewDir(p);
                    half rim = 1.h-saturate(dot(viewDir,n));
                    half frost = smoothstep(.76h,1.04h,max(arch.x,arch.y)+grain.g*.18h);
                    half reflection = smoothstep(.3h,.7h,uv.y + .14h*viewDir.y + .18h*(patina.b-.5h));
                    half3 sky = lerp(half3(.023,.039,.058),half3(.113,.175,.225),reflection);
                    sky *= .68h + rim*rim + .43h*patina.b;
                    half3 fire = lerp(half3(1,.298,.072),half3(1,.75,.425),input.room.y);
                    half power = (.33h + .92h*input.room.z) * (tint.r < .65h ? .63h : 1.h);
                    half curtain = 1.h - smoothstep(.35h,.71h,uv.x + .11h*uv.y)*step(.72h,input.room.z)*.46h;
                    half lit = step(.245h,input.room.x);
                    glazing = sky*(1.h-lit*.81h) + lit*fire*power*curtain*shade*(.78h+.37h*grain.b);
                    glazing = lerp(glazing,half3(.58,.65,.69),.27h*frost);
                    if (input.tint.a < .95h) glazing = tint * shade * 1.65h;
                }
                n = normalize(n + half3(bump * n.z, bump * .67h, -bump * n.x));
                #if defined(_MAIN_LIGHT_SHADOWS_SCREEN)
                    float4 shadow = ComputeScreenPos(TransformWorldToHClip(p));
                #else
                    float4 shadow = TransformWorldToShadowCoord(p);
                #endif
                Light sun = GetMainLight(shadow);
                half3 key = sun.color * (sun.shadowAttenuation * sun.distanceAttenuation);
                half3 view = GetWorldSpaceNormalizeViewDir(p);
                half glint = pow(saturate(dot(n, SafeNormalize(view+sun.direction))), 43.h);
                half3 color = tint * (max(input.skyFog.rgb, half3(.13,.15,.18)) +
                                  key * saturate(dot(n,sun.direction)+snow*.1h));
                color += key * glint * (.018h + snow*.052h);
                color = lerp(color, glazing, step(.85h,input.tint.a));
                return half4(MixFog(color, input.skyFog.a), 1);
            }
            ENDHLSL
        }
        UsePass "Universal Render Pipeline/Lit/ShadowCaster"
        UsePass "Universal Render Pipeline/Lit/DepthOnly"
        UsePass "Universal Render Pipeline/Lit/DepthNormals"
    }
}
