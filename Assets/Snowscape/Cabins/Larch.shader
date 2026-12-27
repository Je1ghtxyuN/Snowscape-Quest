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
            float _ValleyNight;
            float4 _ValleySun;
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
                half metal = 0;
                half night = saturate(_ValleyNight);
                half lamps = smoothstep(.02h,.38h,night + .18h*_ValleySun.w);
                half3 glazing = 0;
                half bump = 0;
                half3 bounce = 0;
                // Alpha bytes 0-48 carry porch lamp falloff on timber. The other
                // finishes use fixed IDs so the same pass covers the entire lodge.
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
                    bounce = half3(.59h,.196h,.046h) * (lamps * input.tint.a * 5.31h);
                }
                else if (input.tint.a < .41h)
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
                else if (input.tint.a < .5h)
                {
                    // Split stone with real recessed joints.
                    tint *= .53h + .59h*grain.g + .26h*patina.g + .1h*grain.a;
                    bump = (grain.g-.5h)*.32h;
                }
                else if (input.tint.a < .75h)
                {
                    tint *= .85h + .2h*patina.b + .08h*grain.a;
                    snow = 1;
                    bump = (grain.g-.5h)*.07h;
                }
                else if (input.tint.a < .85h)
                {
                    metal = 1;
                    tint *= .72h + .32h*grain.g + .18h*patina.b;
                    bump = (grain.g-.5h)*.09h;
                }
                else
                {
                    float2 arch = abs(uv * 2 - 1);
                    half shade = 1.h - .54h * saturate(dot(arch,arch)*.64h);
                    half3 viewDir = GetWorldSpaceNormalizeViewDir(p);
                    half rim = 1.h-saturate(dot(viewDir,n));
                    half frost = smoothstep(.76h,1.04h,max(arch.x,arch.y)+grain.g*.18h);
                    half horizon = smoothstep(-.13h,.16h,-viewDir.y + .18h*(patina.b-.5h));
                    half3 sky = lerp(half3(.044,.055,.07),half3(.135,.201,.26),horizon);
                    sky *= (.62h + rim*rim + .43h*patina.b) * (1.h - .92h*night);
                    // Shift the fabric behind the pane with the view, keeping the
                    // edge frost and sash fixed to the glass in both eyes.
                    float side = dot(viewDir.xz, float2(n.z,-n.x));
                    float behind = uv.x - .13*side / max(.32,1.-rim);
                    half pleats = SAMPLE_TEXTURE2D(_Fiber, sampler_Fiber, float2(.04*uv.y, .22*behind)).r;
                    half drape = smoothstep(.27h,.39h,abs(behind-.5h)+.15h*uv.y-.09h*input.room.y);
                    half curtain = lerp(1.h,.34h+.57h*pleats,drape);
                    half3 fire = lerp(half3(1,.294,.069),half3(1,.63,.263),input.room.y);
                    half power = (.43h + 1.21h*input.room.z) * (tint.r < .65h ? .63h : 1.h);
                    half lit = step(.245h,input.room.x) * lamps;
                    glazing = sky*(1.h-lit*.55h) + lit*fire*power*curtain*shade*(.78h+.37h*grain.b);
                    glazing = lerp(glazing,half3(.53,.61,.69)*(1.h-.92h*night),.24h*frost);
                    if (input.tint.a < .95h)
                        glazing = sky*.54h + tint * shade * (2.7h*lamps);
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
                half3 fill = max(input.skyFog.rgb, half3(.13,.157,.215)*(1.h-.72h*night));
                half3 color = tint * (fill + bounce +
                                  key * saturate(dot(n,sun.direction)+snow*.1h));
                color += key * glint * (.018h + snow*.052h + metal*.35h);
                half rimMetal = 1.h - saturate(dot(view,n));
                color += metal * fill * (.07h + .25h*rimMetal*rimMetal);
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
