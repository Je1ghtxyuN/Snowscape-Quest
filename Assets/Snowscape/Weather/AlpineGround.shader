Shader "Snowscape/Alpine Ground"
{
    Properties
    {
        [Normal] _Snow("Wind-packed snow", 2D) = "bump" {}
        [Normal] _Cliff("Mineral relief", 2D) = "bump" {}
        _Strata("Rock colour", 2D) = "gray" {}
        _Drift("Drift pattern", 2D) = "gray" {}
        [NoScaleOffset] _Porches("Window and fire spill", 2D) = "black" {}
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
            #pragma multi_compile_local_fragment _ _ALPINE_DISTANT _ALPINE_FORT
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            TEXTURE2D(_Snow);  SAMPLER(sampler_Snow);
            TEXTURE2D(_Cliff); SAMPLER(sampler_Cliff);
            TEXTURE2D(_Strata); SAMPLER(sampler_Strata);
            TEXTURE2D(_Drift); SAMPLER(sampler_Drift);
            TEXTURE2D(_Porches); SAMPLER(sampler_Porches);
            float _ValleyNight;
            float4 _ValleySun;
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
                o.stone = v.stone;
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
                // Align the long drifts across the valley. Rotate the finer relief
                // independently to avoid repeating square patches on the flats.
                windUV = float2(dot(windUV, float2(.54, .26)), dot(windUV, float2(-.53, 1.08)));
                half wind = SAMPLE_TEXTURE2D(_Drift, sampler_Drift, windUV * .058).r;
                half fleck = SAMPLE_TEXTURE2D(_Drift, sampler_Drift, windUV.yx * .36 + wind*.052h).r;
                half3 w = n*n;
                w *= w;
                w /= max(.001h, dot(w, half3(1,1,1)));
                float3 uv = p * ( .132 + .19 * wall + .28 * street - .107 * peak );
                uv.y = uv.y * (1.21 + .91 * ice) + uv.z * .13 - uv.x * .085 + wind * .042h;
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
                    half2 powder = UnpackNormal(SAMPLE_TEXTURE2D(_Snow, sampler_Snow, windUV * .28)).xy;
                    half2 crust = UnpackNormal(SAMPLE_TEXTURE2D(_Snow, sampler_Snow,
                        (p.xz + p.y * .61).yx * 1.72)).xy;
                    half3 pack = half3(powder.x*.54h - powder.y*.53h, 0,
                        powder.x*.26h + powder.y*1.08h) * .74h + half3(crust.y, 0, crust.x)*.42h;
                #endif
                half3 grain = half3(0,nx.y,nx.x)*w.x + half3(ny.x,0,ny.y)*w.y + half3(nz.x,nz.y,0)*w.z;
                half luminance = dot(stone,half3(.25,.65,.1));
                half3 rock = lerp(luminance.xxx, stone, .34h) *
                    lerp(half3(.68h,.76h,.94h), half3(1.09h,1.04h,.97h), bed)
                    * (.53h + .62h*bed + wind*.25h);
                #if !defined(_ALPINE_DISTANT)
                    // Deep glacial blue in fractures, milky compressed ice on
                    // the bright seams. The same baked strata field follows both.
                    half vein = saturate(1.0h - 13.0h * abs(bed + fleck*.17h + grain.y*.13h - .61h));
                    half3 blueIce = lerp(half3(.028h,.122h,.21h), half3(.29h,.56h,.68h),
                        saturate(bed * .76h + .32h * wind + vein*.53h));
                    rock = lerp(rock, blueIce + luminance * .19h, ice);
                    grain *= 1.0h - ice * .68h;
                #endif
                #if defined(_ALPINE_FORT)
                    // Dress only the ramparts above the underlying natural cliff. The
                    // courses stay horizontal through tower corners. Filter the joints
                    // by pixel footprint, so mortar lines do not shimmer in the HMD.
                    float course = p.y * 1.97 + .12 * (luminance-.25) + .071 * (wind-.5);
                    float row = floor(course);
                    float jog = frac(row * .497 + .137 * sin(row * 7.71));
                    float x = (abs(n.z) > abs(n.x) ? p.x : p.z) * .87 + jog + .09*grain.x;
                    float2 brick = float2(x, course);
                    float2 dist = .5 - abs(frac(brick) - .5);
                    float2 thickness = max(float2(.012,.022), fwidth(float2(p.x+p.z,p.y))*.46);
                    float2 joint = 1-smoothstep(float2(.012,.020)-thickness, float2(.022,.041)+thickness,dist);
                    half fade = saturate(1.-max(thickness.x,thickness.y)*4) * smoothstep(21.,24.,p.y);
                    half mortar = max(joint.x,joint.y) * fade;
                    half tint = frac(52.982 * frac(dot(floor(brick),float2(.06711,.00584))));
                    half3 stoneBlock = lerp(rock,luminance*half3(.93,.89,.82),.53h) * (.95h + tint*.59h);
                    rock = lerp(rock,stoneBlock,fade) * (1-.67h*mortar);
                    grain.y += fade * sign(frac(course)-.5) * joint.y * .73;
                    grain.xz += sign(frac(x)-.5) * half2(n.z,-n.x) * joint.x * fade * .55;
                #endif
                #if defined(_ALPINE_DISTANT)
                    // Large scale drift and rock breaks survive the coarse mips
                    // of the close-up surface maps at the far side of the valley.
                    float2 folds = (p.xz + p.y * float2(.33,.54)) * .012;
                    half crest = SAMPLE_TEXTURE2D(_Drift, sampler_Drift, folds).r;
                    half channel = SAMPLE_TEXTURE2D(_Strata,sampler_Strata,folds*.34).r;
                    bed = saturate(.65h*bed + .55h*crest);
                    wind = saturate(.56h*wind + .87h*crest - .19h);
                    fleck = saturate(.45h*fleck + 1.32h*channel);
                    rock *= .54h + .61h*bed + channel;
                #endif
                half deposited = n.y + (wind-.5h)*.55h + (fleck-.5h)*.26h
                    + grain.y*.18h + (.19h-luminance)*.48h + (1-ao)*.37h;
                // Wind-scoured vertical faces, snow caught in recesses and mortar.
                half edge = .65h + .11h*wall + ice*.082h - peak * (.09h + .18h*saturate(p.y*.004h));
                half snow = smoothstep(edge-.10h,edge+.10h,deposited);
                #if !defined(_ALPINE_DISTANT)
                    // Wind packs snow into paving joints and leaves worn stone exposed.
                    half packed = wind*.62h + fleck*.31h + (1-ao)*.72h - luminance*.37h + bed*.12h;
                    snow = lerp(snow, smoothstep(.44h,.68h,packed)*saturate(n.y*2.0h), street);
                #endif
                n = normalize(n + lerp(grain*.77h, pack, snow));
                half3 frost = lerp(half3(.52h,.646h,.76h),half3(.91h,.952h,.99h),
                    saturate(wind*.60h + fleck*.28h + .24h*bed)) * (1.0h - .105h*street);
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
                half daylight = 1.0h - .91h * saturate(_ValleyNight);
                half3 sky = max(i.ambient, half3(.095h,.117h,.143h)*daylight);
                half3 rgb = baseColor * (sky*ao + light*diffuse) * ao;
                #if !defined(_ALPINE_DISTANT)
                    // One shared, world-aligned light footprint, including mirrored façades.
                    half lamps = smoothstep(.02h,.38h,_ValleyNight + .18h*_ValleySun.w);
                    half spill = SAMPLE_TEXTURE2D(_Porches,sampler_Porches,(p.xz + float2(256,144)) / 409.6).r;
                    rgb += baseColor * half3(.57,.196,.054) * (lamps * spill * saturate(n.y) * ao);
                    half3 view = GetWorldSpaceNormalizeViewDir(p);
                    half glint = pow(saturate(dot(n, SafeNormalize(sun.direction + view))),
                        42.0h + 75.0h*snow + 96.0h*ice);
                    half rim = Pow4(1.0h - saturate(dot(view,n)));
                    rgb += light * (.032h + ice*.19h + snow*(.06h + .076h*fleck))*glint*diffuse;
                    rgb += rim * (.043h*snow + .13h*ice) * half3(.62h,.79h,1) * daylight * ao;
                #endif
                // Keep the V2 haze on the backdrop. At full fog, retain 32% of
                // the lit mountain colour. The valley's peak mask is zero.
                return half4(lerp(MixFog(rgb,i.fog),rgb,.32h*peak), 1);
            }
            ENDHLSL
        }
        UsePass "Universal Render Pipeline/Lit/ShadowCaster"
        UsePass "Universal Render Pipeline/Lit/DepthOnly"
        UsePass "Universal Render Pipeline/Lit/DepthNormals"
    }
}
