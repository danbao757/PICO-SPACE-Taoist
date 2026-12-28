Shader "Taoist/FlightSwordPatch"
{
    Properties
    {
        [MainTexture] _BaseMap ("E06 live take", 2D) = "black" {}
        [HideInInspector] _VideoDetail ("Moving frame", Float) = 0
        _GrassTex ("Clean E01 grass", 2D) = "black" {}
        _SwordShift ("Vertical pixel drift", Float) = 0
        _CloakBridge ("Kneeling cloak bridge", Range(0, 1)) = 0
        _ClearBroom ("Erase broom artifact under blade", Range(0, 1)) = 1
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Opaque" }
        Pass
        {
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_instancing
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            TEXTURE2D(_BaseMap); SAMPLER(sampler_BaseMap);
            #include "SceneDetail.hlsl"
            TEXTURE2D(_GrassTex); SAMPLER(sampler_GrassTex);

            CBUFFER_START(UnityPerMaterial)
                float4 _BaseMap_TexelSize;
                float _VideoDetail;
                float _SwordShift;
                float _CloakBridge;
                float _ClearBroom;
            CBUFFER_END

            struct Attributes
            {
                float3 positionOS : POSITION;
                float2 uv : TEXCOORD0;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float2 uv : TEXCOORD0;
                UNITY_VERTEX_OUTPUT_STEREO
            };

            Varyings Vert(Attributes v)
            {
                Varyings o;
                UNITY_SETUP_INSTANCE_ID(v);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
                o.positionCS = TransformObjectToHClip(v.positionOS);
                o.uv = v.uv;
                return o;
            }

            static float2 PixelToUV(float px, float py)
            {
                return float2(saturate(px / 1440.0), saturate(1.0 - py / 1440.0));
            }

            static half3 SampleBlurX(TEXTURE2D_PARAM(tex, samp), float px, float py)
            {
                half3 c0 = SAMPLE_TEXTURE2D(tex, samp, PixelToUV(px - 4.0, py)).rgb;
                half3 c1 = SAMPLE_TEXTURE2D(tex, samp, PixelToUV(px, py)).rgb;
                half3 c2 = SAMPLE_TEXTURE2D(tex, samp, PixelToUV(px + 4.0, py)).rgb;
                return c0 * 0.25h + c1 * 0.5h + c2 * 0.25h;
            }

            static half3 Perceptual(half3 c)
            {
                return sqrt(max(c, 0.0h));
            }

            static half Max3(half3 v)
            {
                return max(v.x, max(v.y, v.z));
            }

            half4 Frag(Varyings i) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i);
                half3 live = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, i.uv).rgb;
                // Keep the clean grass and cloak-matching taps outside the video filter.
                [branch] if (_VideoDetail > .5)
                    live = SceneDetail(i.uv, abs(_BaseMap_TexelSize.xy) * 2.25, live, 1.2h);

                // All measurements are in the original 1440-square E06_E08 frame (top-left origin).
                float px = i.uv.x * 1440.0;
                float py = (1.0 - i.uv.y) * 1440.0;
                if (py < 1060.0 || py > 1380.0 || px < 105.0 || px > 1365.0)
                    return half4(live, 1.0h);

                float dx = px - 700.0;
                float yc = 1266.0 - 0.000294 * dx * dx + _SwordShift
                         - 14.0 * smoothstep(1050.0, 1320.0, px)
                         - 12.0 * (1.0 - smoothstep(130.0, 260.0, px));

                float profZone = smoothstep(500.0, 565.0, px) * (1.0 - smoothstep(865.0, 930.0, px));
                float hwWing = 28.0
                    + 26.0 * smoothstep(960.0, 1020.0, px) * (1.0 - smoothstep(1090.0, 1140.0, px))
                    + 18.0 * smoothstep(1210.0, 1255.0, px);
                float hw = lerp(hwWing, 22.0, profZone);

                float broomSpan = smoothstep(480.0, 525.0, px) * (1.0 - smoothstep(1015.0, 1060.0, px));
                float broomExtra = 26.0 * _ClearBroom * broomSpan;

                float dy = py - yc;
                float halfSpan = dy < 0.0 ? hw : (hw + broomExtra);
                float xMask = smoothstep(115.0, 145.0, px) * (1.0 - smoothstep(1320.0, 1355.0, px));
                float swordMask = xMask * (1.0 - smoothstep(halfSpan - 3.0, halfSpan + 8.5, abs(dy)));

                if (swordMask <= 0.001)
                    return half4(live, 1.0h);

                half3 grass = SAMPLE_TEXTURE2D(_GrassTex, sampler_GrassTex, i.uv).rgb;
                half3 fill = grass;

                // While the professor kneels behind the blade, preserve her crimson cloak folds
                // across the narrow center band without streaking the surrounding static grass.
                if (_CloakBridge > 0.001 && profZone > 0.001)
                {
                    float yUp = yc - hw - 10.0;
                    float yDn = yc + hw + 10.0;
                    half3 colUp = SampleBlurX(TEXTURE2D_ARGS(_BaseMap, sampler_BaseMap), px, yUp);
                    half3 colDn = SampleBlurX(TEXTURE2D_ARGS(_BaseMap, sampler_BaseMap), px, yDn);
                    half3 bgUp = SampleBlurX(TEXTURE2D_ARGS(_GrassTex, sampler_GrassTex), px, yUp);
                    half3 bgDn = SampleBlurX(TEXTURE2D_ARGS(_GrassTex, sampler_GrassTex), px, yDn);

                    half3 pUp = Perceptual(colUp);
                    half3 pDn = Perceptual(colDn);
                    half3 pBgUp = Perceptual(bgUp);
                    half3 pBgDn = Perceptual(bgDn);

                    half diffUp = Max3(abs(pUp - pBgUp));
                    half diffDn = Max3(abs(pDn - pBgDn));
                    half redUp = smoothstep(0.015h, 0.055h, pUp.r - pUp.g);
                    half redDn = smoothstep(0.015h, 0.055h, pDn.r - pDn.g);

                    half upNonBg = max(smoothstep(0.035h, 0.095h, diffUp), redUp);
                    half dnNonBg = max(smoothstep(0.035h, 0.095h, diffDn), redDn);
                    half sim = 1.0h - smoothstep(0.12h, 0.28h, Max3(abs(pUp - pDn)));
                    half bridge = (half)_CloakBridge * upNonBg * dnNonBg * max(sim, redUp * redDn);

                    half tv = (half)saturate((py - yUp) / max(1.0, yDn - yUp));
                    half3 vertFill = lerp(colUp, colDn, tv);
                    fill = lerp(grass, vertFill, (half)profZone * bridge);
                }

                return half4(lerp(live, fill, (half)swordMask), 1.0h);
            }
            ENDHLSL
        }
    }
}
