Shader "Taoist/SilkHand"
{
    Properties
    {
        [MainTexture] [NoScaleOffset] _BaseMap ("Hand and sleeve albedo", 2D) = "white" {}
        [NoScaleOffset] _MetallicGlossMap ("glTF roughness (G) metallic (B)", 2D) = "black" {}
        [Normal] [NoScaleOffset] _BumpMap ("Tangent normal", 2D) = "bump" {}
        [NoScaleOffset] _RobeWeave ("Robe thread masks", 2D) = "black" {}
        _Opacity ("Visibility", Range(0,1)) = 1
    }

    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "Queue"="Transparent-90" "RenderType"="Transparent" }
        Pass
        {
            Cull Back
            ZTest LEqual
            ZWrite On
            Blend SrcAlpha OneMinusSrcAlpha, One OneMinusSrcAlpha

            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_instancing
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.core/ShaderLibrary/Color.hlsl"

            TEXTURE2D(_BaseMap);          SAMPLER(sampler_BaseMap);
            TEXTURE2D(_MetallicGlossMap); SAMPLER(sampler_MetallicGlossMap);
            TEXTURE2D(_BumpMap);          SAMPLER(sampler_BumpMap);

            TEXTURE2D(_RobeWeave); SAMPLER(sampler_RobeWeave);

            CBUFFER_START(UnityPerMaterial)
                float4 _RobeWrist, _RobeAxis;
                float4 _RobeCenter[25];
                float4 _RobeRotation[25];
                half _Opacity;
            CBUFFER_END

            // Sculptural key light (upper-left-front) + opposite hemisphere fill for 360-deg VR readability.
            static const half3 KeyDir  = half3(-0.422h, 0.761h, -0.493h);
            static const half3 FillDir = half3( 0.548h, -0.265h,  0.793h);

            struct AppData
            {
                float3 position : POSITION;
                float3 normal   : NORMAL;
                float4 tangent  : TANGENT;
                float2 uv       : TEXCOORD0;
                half4  color    : COLOR;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varyings
            {
                float4 position  : SV_POSITION;
                float2 uv        : TEXCOORD0;
                half3  normalWS  : TEXCOORD1;
                half4  tangentWS : TEXCOORD2;
                half4  viewAndOp : TEXCOORD3;
                half4  meta      : TEXCOORD4;
                UNITY_VERTEX_OUTPUT_STEREO
            };

            float3 RotateCloth(float4 q, float3 v)
            {
                return v + 2.0 * cross(q.xyz,cross(q.xyz,v) + q.w*v);
            }

            Varyings Vert(AppData i)
            {
                Varyings o;
                UNITY_SETUP_INSTANCE_ID(i);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
                float3 world = TransformObjectToWorld(i.position);
                float3 nrm = SafeNormalize(TransformObjectToWorldNormal(i.normal));
                float3 tanWS = SafeNormalize(TransformObjectToWorldDir(i.tangent.xyz));
                float tail = 1.0;
                // The GLB still uses the original 26 XR joints. The robe alone follows
                // the visual elbow and shoulder, after Unity has skinned the wrist.
                if (i.color.b > .9 && _RobeWrist.w > 0)
                {
                    float3 offset = world - _RobeWrist.xyz;
                    float d = dot(offset, _RobeAxis.xyz);
                    float along = d * _RobeWrist.w;
                    float u = clamp(along / .03, 0.0, 24.0);
                    int index = min(23, (int)u);
                    float w = u - index;
                    float4 frame = lerp(_RobeCenter[index], _RobeCenter[index+1], w);
                    float4 q = normalize(lerp(_RobeRotation[index], _RobeRotation[index+1], w));
                    float3 radial = offset - d * _RobeAxis.xyz;
                    world = _RobeWrist.xyz + frame.xyz + RotateCloth(q, radial) * frame.w;
                    nrm = RotateCloth(q, nrm);
                    tail = 1.0 - smoothstep(.654, .710, along);
                }
                o.position = TransformWorldToHClip(world);
                o.uv = i.uv;
                o.normalWS = nrm;
                o.tangentWS = half4(tanWS, i.tangent.w * GetOddNegativeScale());

                float3 eye = GetCameraPositionWS();
                o.viewAndOp.xyz = SafeNormalize(eye - world);
                #if defined(USING_STEREO_MATRICES)
                    eye = 0.5 * (unity_StereoWorldSpaceCameraPos[0] + unity_StereoWorldSpaceCameraPos[1]);
                #endif
                o.viewAndOp.w = _Opacity * tail * smoothstep(0.085, 0.19, length(eye - world));
                // Vertex color channels baked by build_r01_hands.py:
                //   r = 3D solid-angle AO, g = skin SSS thinness, b = material class (0 skin, 0.5 beads, 1 sleeve), a = cavity
                o.meta = i.color;
                return o;
            }

            half GGXApprox(half ndoth, half rough)
            {
                half a = max(0.045h, rough * rough);
                half a2 = a * a;
                half d = ndoth * ndoth * (a2 - 1.0h) + 1.0h;
                return a2 / max(3.14159h * d * d, 0.001h);
            }

            // R01-Robe material numbers are packed into the green channel on cloth faces only.
            // One linear atlas contains metallic embroidery, jade stitching and the subtle damask.
            half3 Robe(Varyings i)
            {
                half slot = floor(i.meta.g * 8.0h + 0.5h);
                half3 thread = SAMPLE_TEXTURE2D(_RobeWeave, sampler_RobeWeave, i.uv).rgb;
                half3 ink = half3(.003h,.013h,.009h);
                half3 gold = half3(.73h,.47h,.167h);
                half3 dye;
                half shine = 0;
                if (slot < 1.5h)
                    dye = half3(.68h,.665h,.517h);
                else if (slot < 3.5h)
                {
                    bool band = slot > 2.5h;
                    dye = band ? half3(.003h,.022h,.014h) : half3(.004h,.053h,.027h);
                    dye = lerp(dye,half3(.021h,.099h,.054h),thread.b);
                    dye = lerp(dye,band ? half3(.134h,.355h,.210h) : half3(.056h,.142h,.064h),thread.g);
                    shine = thread.r;
                    dye = lerp(dye,gold,shine);
                }
                else if (slot < 4.5h) dye = ink;
                else if (slot < 5.5h) dye = half3(.045h,.182h,.096h);
                else if (slot < 6.5h) { dye = gold; shine = 1; }
                else dye = half3(.003h,.009h,.005h);

                half3 normal = SafeNormalize(i.normalWS);
                half3 view = SafeNormalize(i.viewAndOp.xyz);
                half key = saturate(dot(normal,KeyDir));
                half fill = saturate(dot(normal,FillDir));
                half rim = 1.0h - saturate(dot(view,normal));
                half3 color = dye * i.meta.r * (.43h + .72h*key + .27h*fill);
                half spec = saturate(dot(normal,SafeNormalize(KeyDir+view)));
                half silk = pow(spec,12.0h) * .205h + rim*rim*rim * .14h;
                color += i.meta.r * (silk * half3(.051h,.158h,.103h) +
                         shine * half3(.38h,.32h,.195h) * (.23h + pow(spec,30.0h)));
                #if defined(UNITY_COLORSPACE_GAMMA)
                    color = LinearToSRGB(color);
                #endif
                return color;
            }

            half4 Frag(Varyings i) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i);
                half opacity = i.viewAndOp.w;
                clip(opacity - 0.008h);
                if (i.meta.b > .9h) return half4(Robe(i),opacity);

                half3 albedo = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, i.uv).rgb;
                #if defined(UNITY_COLORSPACE_GAMMA)
                    albedo = SRGBToLinear(albedo);
                #endif

                half2 rm = SAMPLE_TEXTURE2D(_MetallicGlossMap, sampler_MetallicGlossMap, i.uv).gb;
                half roughness = saturate(rm.x);
                half metallic = saturate(rm.y);

                half3 tangentNormal = UnpackNormal(SAMPLE_TEXTURE2D(_BumpMap, sampler_BumpMap, i.uv));
                half3 nrm = SafeNormalize(i.normalWS);
                half3 tan = SafeNormalize(i.tangentWS.xyz);
                half3 bitan = cross(nrm, tan) * i.tangentWS.w;
                half3 n = SafeNormalize(nrm * max(0.05h, tangentNormal.z) +
                                        tan * tangentNormal.x +
                                        bitan * tangentNormal.y);

                half3 view = SafeNormalize(i.viewAndOp.xyz);
                half ndotv = saturate(dot(n, view));
                half fresnel = pow(1.0h - ndotv, 4.0h);

                // Baked per-vertex geometric occlusion & material class.
                half ao = saturate(i.meta.r);
                half sssMask = saturate(i.meta.g);
                half matId = i.meta.b;
                half cavity = saturate(i.meta.a);

                half isSkin   = 1.0h - smoothstep(0.15h, 0.35h, matId);
                half isSleeve = smoothstep(0.70h, 0.90h, matId);
                half isBead   = saturate(1.0h - isSkin - isSleeve);
                half isNail   = saturate((0.32h - roughness) * 7.5h) * isSkin;

                // Dual-light irradiance with natural sculptural contrast.
                half ndotlRaw = dot(n, KeyDir);
                half ndotl = saturate(ndotlRaw);
                half wrap = saturate((ndotlRaw + 0.36h) * 0.735h);
                half fill = saturate((dot(n, FillDir) + 0.25h) * 0.80h);
                half sky  = 0.5h + 0.5h * n.y;

                // Multi-bounce colored AO: skin crevices scatter warm flesh light instead of turning muddy grey.
                half3 skinAO = lerp(half3(0.58h, 0.26h, 0.20h), half3(1.0h, 1.0h, 1.0h), ao);
                half3 neutralAO = lerp(half3(0.32h, 0.32h, 0.34h), half3(1.0h, 1.0h, 1.0h), ao);
                half3 bounceAO = lerp(neutralAO, skinAO, isSkin);

                half3 ambient = lerp(half3(0.24h, 0.20h, 0.18h), half3(0.30h, 0.32h, 0.36h), sky) * bounceAO;
                half3 keyDiff = half3(0.76h, 0.72h, 0.67h) * lerp(ndotl, wrap, isSkin * 0.62h);
                half3 fillDiff = (half3(0.18h, 0.16h, 0.16h) * fill + half3(0.10h, 0.095h, 0.09h) * ndotv) * bounceAO;

                // Hemoglobin Subsurface Scattering across the skin terminator (living warmth!).
                half sssBand = saturate(wrap - ndotl) * (1.0h - 0.55h * isNail) * sssMask * isSkin;
                // Subtle back-lit translucency through thin fingertips and webs.
                half trans = pow(saturate(dot(view, -KeyDir) + 0.35h), 3.0h) * sssMask * isSkin * 0.14h;
                half3 sssTint = half3(0.95h, 0.32h, 0.18h) * (sssBand * 0.42h + trans);

                // Subtle cavity darkening along deep palm hollow & finger webs.
                half creaseShade = 1.0h - cavity * (0.10h * isSkin + 0.16h * (1.0h - isSkin));
                half3 diffuse = albedo * ((ambient + keyDiff * lerp(0.55h, 1.0h, ao) + fillDiff) * creaseShade + sssTint) * (1.0h - metallic);

                // Material-specific physically-based specular & grazing sheen.
                half3 halfKey = SafeNormalize(view + KeyDir);
                half3 halfFill = SafeNormalize(view + FillDir);
                half ndothKey = saturate(dot(n, halfKey));
                half ndothFill = saturate(dot(n, halfFill));

                half f0Scalar = isSkin * lerp(0.028h, 0.048h, isNail) + isBead * 0.044h + isSleeve * 0.015h;
                half3 f0 = lerp(f0Scalar.xxx, albedo, metallic);
                half3 F = f0 + (1.0h - f0) * fresnel;

                // Dual-lobe specular: crisp primary (nails/beads/skin micro-highlights) + soft skin oil sheen.
                half specPrimary = GGXApprox(ndothKey, roughness) * (0.28h + 0.72h * ndotl) * 0.24h;
                half specFill = GGXApprox(ndothFill, min(0.85h, roughness + 0.12h)) * fill * 0.07h;
                half specSkinBroad = GGXApprox(ndothKey, min(0.92h, roughness + 0.24h)) * wrap * 0.10h * isSkin;
                half specScale = lerp(1.0h, 0.22h, isSleeve);
                half3 specular = F * (specPrimary + specFill + specSkinBroad) * specScale * lerp(0.35h, 1.0h, ao);

                // Subtle peach micro-velvet rim on skin, soft teal cloth fuzz on robe sleeve.
                half rimPow = pow(1.0h - ndotv, 3.2h) * ao * (0.35h + 0.65h * wrap);
                half3 skinRim = half3(1.0h, 0.84h, 0.74h) * (rimPow * 0.095h * isSkin * (1.0h - isNail));
                half3 clothSheen = half3(0.10h, 0.30h, 0.32h) * (rimPow * 0.26h * isSleeve);

                half3 rgb = diffuse + specular + skinRim + clothSheen;
                #if defined(UNITY_COLORSPACE_GAMMA)
                    rgb = LinearToSRGB(rgb);
                #endif
                return half4(rgb, opacity);
            }
            ENDHLSL
        }
    }
}
