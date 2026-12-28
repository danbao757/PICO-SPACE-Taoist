Shader "Taoist/HallSurround"
{
    Properties
    {
        [MainTexture] _BaseMap ("Hall frame", 2D) = "black" {}
        _HallLanding ("Gallery continuation", 2D) = "black" {}
        _Rear ("Peripheral extension", Float) = 0
        _HallBlend ("Return to stairs", Range(0,1)) = 0
        [HideInInspector] _VideoDetail ("Moving frame", Float) = 0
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
            TEXTURE2D(_HallLanding); SAMPLER(sampler_HallLanding);
            CBUFFER_START(UnityPerMaterial)
                float _Rear, _HallBlend, _VideoDetail;
                float4 _BaseMap_TexelSize;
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
                half flicker : TEXCOORD1;
                UNITY_VERTEX_OUTPUT_STEREO
            };
            Varyings Vert(Attributes v)
            {
                Varyings o;
                UNITY_SETUP_INSTANCE_ID(v);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
                o.positionCS = TransformObjectToHClip(v.positionOS);
                o.uv = v.uv;
                float phase = _Time.y * 3.7 + v.uv.x * 17.0;
                o.flicker = .052 * sin(phase) + .023 * sin(2.71 * phase);
                return o;
            }
            float2 SafeFrame(float2 uv)
            {
                // Upscaling has darkened the outermost decoded texels. Avoid
                // them and the importer's repeat wrap on BOTH hemispheres.
                float2 margin = 3.5 * abs(_BaseMap_TexelSize.xy);
                return clamp(uv, margin, 1 - margin);
            }
            half3 HallFrame(float2 uv)
            {
                return SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, SafeFrame(uv)).rgb;
            }
            half3 Extension(float edge, float v)
            {
                // Correspondences measured by local correlation on the two
                // 4096 plates, expressed in original 1440 coordinates. The
                // arches, middle rail and near stone have different parallax.
                float y = (1.0 - v) * 1440.0;
                float2 join = float2(878 + 38 * smoothstep(211,344,y), -6 - 4.5 * smoothstep(245,324,y));
                join.x += 2 * smoothstep(445,515,y) + 8 * smoothstep(522,605,y) - 3 * smoothstep(656,712,y);
                join.y -= 2.5 * smoothstep(535,608,y);
                join += float2(9,5) * smoothstep(720,750,y);
                join = lerp(join, float2(877,-47), smoothstep(819,895,y));
                join -= float2(2 * smoothstep(930,991,y), 4 * smoothstep(935,1003,y));
                // Preserve the near step's offset until we have cleared the
                // portrait. Relax it once, beyond the visible line of the tread.
                float floorWeight = smoothstep(1018,1052,y);
                join.y -= 23 * floorWeight;
                join = lerp(join, float2(915,-12), smoothstep(.074*floorWeight,.18+.05*floorWeight,edge));
                float2 landing = float2(edge, v) + float2(join.x, -join.y) / 1440.0;
                return SAMPLE_TEXTURE2D(_HallLanding, sampler_HallLanding, SafeFrame(landing)).rgb;
            }
            float Overlap(float v)
            {
                return lerp(.015,.088,smoothstep(1050,1190,(1-v)*1440));
            }
            half4 Frag(Varyings i) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i);
                float2 uv = i.uv;
                half3 shade = lerp(half3(.03,.016,.008), half3(.006,.004,.003), uv.y);
                if (_Rear > .5)
                {
                    float edge = min(uv.x, 1.0 - uv.x);
                    if (edge >= .35) return half4(shade, 1);
                    // Blend across a true overlap. At the physical join both
                    // surfaces use the same incoming sample and the same weight.
                    half3 gallery = 0;
                    if (_Rear > 2.5 && uv.x < .5)
                    {
                        gallery = lerp(HallFrame(float2(1,uv.y)), Extension(edge,uv.y),
                                      smoothstep(-Overlap(uv.y),.002,edge));
                        gallery = lerp(gallery, shade, smoothstep(.20,.35,edge));
                        if (_HallBlend <= 0) return half4(gallery,1);
                    }
                    float offset = min(edge,.003);
                    if (_Rear > 1.5 && _Rear < 2.5)
                    {
                        float desk = 1.0 - smoothstep(.30,.46,uv.y);
                        offset = min(edge,lerp(.072,.003,desk));
                    }
                    uv.x = lerp(1.0 - offset, offset, step(.5, uv.x));
                    float2 blur = float2(.002,.045) * smoothstep(0,.08,edge);
                    half3 surround;
                    if (_HallBlend > 0)
                    {
                        surround = SAMPLE_TEXTURE2D(_HallLanding,sampler_HallLanding,SafeFrame(uv)).rgb * .4h;
                        surround += SAMPLE_TEXTURE2D(_HallLanding,sampler_HallLanding,SafeFrame(uv+blur)).rgb * .3h;
                        surround += SAMPLE_TEXTURE2D(_HallLanding,sampler_HallLanding,SafeFrame(uv-blur)).rgb * .3h;
                    }
                    else surround = HallFrame(uv) * .4h + (HallFrame(uv + blur) + HallFrame(uv - blur)) * .3h;
                    surround = lerp(surround,shade,smoothstep(0,.18,edge));
                    if (_Rear > 2.5 && uv.x > .5) surround = lerp(gallery,surround,_HallBlend);
                    else if (_HallBlend > 0)
                    {
                        half3 previous = HallFrame(uv) * .4h + (HallFrame(uv+blur)+HallFrame(uv-blur)) * .3h;
                        surround = lerp(lerp(previous,shade,smoothstep(0,.18,edge)),surround,_HallBlend);
                    }
                    return half4(surround,1);
                }
                half3 color = HallFrame(uv);
                [branch] if (_VideoDetail > .5)
                {
                    // The short F04 courtyard take is 1440 square. Use a narrower
                    // kernel there to avoid outlines on the report and masonry.
                    bool smallFrame = _BaseMap_TexelSize.z < 2048;
                    float radius = smallFrame ? 1.1 : 2.25;
                    color = SceneDetail(SafeFrame(uv), abs(_BaseMap_TexelSize.xy) * radius,
                                        color, smallFrame ? .8h : 1.2h);
                }
                if (_Rear < -.5)
                {
                    float width = Overlap(uv.y);
                    if (_Rear > -1.5 && uv.x > 1-width)
                        color = lerp(color, Extension(uv.x-1, uv.y), smoothstep(1-width,1.002,uv.x));
                    if (_HallBlend > 0)
                        color = lerp(color,SAMPLE_TEXTURE2D(_HallLanding,sampler_HallLanding,SafeFrame(uv)).rgb,_HallBlend);
                    return half4(color,1);
                }
                // Keep the poster stationary. Modulate only warm pools of light
                // near the filmed lamps while the player is looking around.
                float2 a = uv - float2(.67, .534);
                float2 b = uv - float2(.46, .625);
                float2 c = uv - float2(.944, .448);
                float d2 = min(min(dot(a,a), dot(b,b)), dot(c,c));
                color *= 1.0h + (1.0h - smoothstep(.0, .011, d2)) * i.flicker;
                return half4(color, 1);
            }
            ENDHLSL
        }
    }
}
