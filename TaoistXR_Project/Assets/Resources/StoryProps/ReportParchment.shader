Shader "Taoist/ReportParchment"
{
    Properties
    {
        [MainTexture] _BaseMap ("Report card", 2D) = "white" {}
        _PaperOpacity ("Paper opacity", Range(0,1)) = 1
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "Queue"="Transparent" "RenderType"="Transparent" }
        Pass
        {
            ZWrite Off
            Blend SrcAlpha OneMinusSrcAlpha, One OneMinusSrcAlpha
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_instancing
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            TEXTURE2D(_BaseMap); SAMPLER(sampler_BaseMap);
            CBUFFER_START(UnityPerMaterial)
                float _PaperOpacity;
            CBUFFER_END
            struct Attributes
            {
                float3 position : POSITION;
                float2 uv : TEXCOORD0;
                half2 ply : TEXCOORD1;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };
            struct Varyings
            {
                float4 position : SV_POSITION;
                float2 uv : TEXCOORD0;
                half2 ply : TEXCOORD1;
                UNITY_VERTEX_OUTPUT_STEREO
            };
            Varyings Vert(Attributes v)
            {
                Varyings o;
                UNITY_SETUP_INSTANCE_ID(v);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
                o.position = TransformObjectToHClip(v.position);
                o.uv = v.uv;
                o.ply = v.ply;
                return o;
            }
            half4 Frag(Varyings i) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i);
                half4 paper = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, i.uv);
                // Preserve dark lettering and cinnabar. Only reflected light varies.
                half3 tint = lerp(half3(1.015,.995,.965)*i.ply.x,half3(.36,.20,.105),i.ply.y);
                paper.rgb *= tint;
                paper.a *= _PaperOpacity;
                float2 dx = ddx(i.uv), dy = ddy(i.uv);
                // The four 864 x 1152 RGB scans share a black surround. Only
                // the outer band can contain it. Never key ink or a seal.
                float2 toCentre = .5 - i.uv;
                float2 band = step(float2(.365,.405), abs(toCentre));
                UNITY_BRANCH if (!any(band)) return paper;

                // Sample just inside the cut edge. This keeps the dark folds
                // intact and removes black from bilinear and mip-filtered edges.
                float2 inset = max(3.0 / float2(864,1152), 1.5 * (abs(dx)+abs(dy)));
                float2 offset = sign(toCentre) * band * inset;
                half3 inside = SAMPLE_TEXTURE2D_GRAD(_BaseMap, sampler_BaseMap, i.uv + offset, dx, dy).rgb;
                // A dark fold behind a bright rim is still solid parchment.
                // Use the outward sample to distinguish it from the surround.
                half outer = SAMPLE_TEXTURE2D_GRAD(_BaseMap, sampler_BaseMap, i.uv - .6 * offset, dx, dy).r;
                half3 reds = half3(paper.r, inside.r, outer);
                #ifdef UNITY_COLORSPACE_GAMMA
                    reds = SRGBToLinear(reds);
                #endif
                half coverage = smoothstep(.05h, clamp(.82h * reds.y, .10h, .42h), reds.x);
                coverage = max(coverage, smoothstep(.025h, .055h, reds.z));
                half3 colour = lerp(inside*tint, paper.rgb, coverage);
                return half4(colour, paper.a * coverage);
            }
            ENDHLSL
        }
    }
}
