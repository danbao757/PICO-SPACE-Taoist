Shader "Taoist/HallGallery"
{
    Properties
    {
        [MainTexture] _BaseMap ("Picture", 2D) = "white" {}
        [MainColor] _BaseColor ("Tint", Color) = (1,1,1,1)
        _Reveal ("Opacity", Range(0,1)) = 0
        _Kind ("Surface", Float) = 0
        _ZWrite ("Write depth", Float) = 1
        _ImageWidth ("Horizontal crop", Float) = 1
        _Metallic ("Trim metal", Range(0,1)) = 0
        _Gilt ("Warm gilt", Range(0,1)) = 0
        _Guide ("Guide light", Range(0,1)) = 0
        _Plaster ("Wall sample in tail pixels", Vector) = (1050,534,104,48)
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "Queue"="Transparent-50" "RenderType"="Transparent" }
        Pass
        {
            Cull Off
            ZWrite [_ZWrite]
            Blend SrcAlpha OneMinusSrcAlpha
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_instancing
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            TEXTURE2D(_BaseMap); SAMPLER(sampler_BaseMap);
            #include "SceneDetail.hlsl"
            CBUFFER_START(UnityPerMaterial)
                float4 _BaseMap_ST;
                float4 _BaseMap_TexelSize;
                float4 _Plaster;
                half4 _BaseColor;
                half _Reveal;
                half _Kind;
                half _ImageWidth;
                half _Metallic;
                half _Gilt;
                half _Guide;
            CBUFFER_END
            struct Attributes
            {
                float3 position : POSITION;
                float3 normal : NORMAL;
                float2 uv : TEXCOORD0;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };
            struct Varyings
            {
                float4 clip : SV_POSITION;
                float2 uv : TEXCOORD0;
                half2 light : TEXCOORD1;
                UNITY_VERTEX_OUTPUT_STEREO
            };
            Varyings Vert(Attributes i)
            {
                Varyings o;
                UNITY_SETUP_INSTANCE_ID(i);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
                o.clip = TransformObjectToHClip(i.position);
                o.uv = TRANSFORM_TEX(i.uv, _BaseMap);
                half3 n = TransformObjectToWorldNormal(i.normal);
                // A fixed warm key matches the lamps in the recorded wall.
                // The highlights move with the relief, never with the voice cue.
                o.light.x = .33h + .84h * saturate(dot(n, half3(.36,.67,-.65)));
                half glint = saturate(dot(n, half3(.20,.37,-.907)));
                glint *= glint;
                glint *= glint;
                glint *= glint;
                o.light.y = glint * glint;
                return o;
            }
            half4 Frag(Varyings i) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i);
                float2 p = i.uv;
                if (_Kind >= 3)
                {
                    // Soft contact beneath the standing frame and behind the hanging frames.
                    float2 q = abs(2*p-1);
                    half edge = _Kind > 3.5 ? length(q) : max(q.x,q.y);
                    half density = (1-smoothstep(.50,1,edge)) * .60 + (1-smoothstep(.57,.78,edge)) * .40;
                    return half4(.009,.004,.002,_Reveal*_BaseColor.a*density);
                }
                if (_Kind > 1.5)
                {
                    // Project a bare strip of plaster between the original gilt frames.
                    float2 tile = _Plaster.xy + abs(frac(p * float2(.75,1.55))-.5) * _Plaster.zw;
                    half3 wall = SAMPLE_TEXTURE2D(_BaseMap,sampler_BaseMap,float2(tile.x,1440-tile.y)/1440).rgb;
                    float2 margins = min(p, 1-p);
                    half feather = smoothstep(0,.16,margins.x) * smoothstep(0,.12,margins.y);
                    return half4(wall * _BaseColor.rgb * (.77h+.28h*p.y), _Reveal * feather);
                }
                if (_Kind < .5)
                {
                    // Keep the crop centre set by the portrait, including the off-centre Count.
                    float centre = _BaseMap_ST.z + .5 * _BaseMap_ST.x;
                    p.x = centre + (p.x - centre) * _ImageWidth;
                }
                half3 rgb = SAMPLE_TEXTURE2D(_BaseMap,sampler_BaseMap,p).rgb;
                if (_Kind < .5)
                    rgb = SceneDetail(p, abs(_BaseMap_TexelSize.xy) * 1.35, rgb, .85h);
                rgb *= _BaseColor.rgb;
                if (_Kind > .5)
                {
                    rgb *= i.light.x * half3(1.15,.95,.76);
                    rgb += _Metallic * i.light.y * half3(.24,.155,.07);
                    // The Gothic frame is gilt throughout. Preserve its
                    // stamped relief even where the baked map has cool sky light.
                    half luminance = dot(rgb, half3(.24,.66,.10));
                    half3 gold = luminance * half3(1.53,.87,.30) +
                                 half3(.045,.025,.007) * i.light.x;
                    rgb = lerp(rgb,gold,_Gilt);
                    rgb += half3(1,.55,.115) * (_Guide * (.17h + i.light.y * .38h));
                }
                else
                {
                    // A little reflected amber at the centre, soft recess
                    // where the canvas slips under the frame's inner bevel.
                    float2 q = (i.uv - _BaseMap_ST.zw) / max(.001, _BaseMap_ST.xy);
                    float2 margins = min(q,1-q);
                    half falloff = smoothstep(.0,.105,min(margins.x,margins.y));
                    rgb = lerp(rgb,half3(.105,.052,.023),.05h) * lerp(.62h,.98h,falloff);
                }
                return half4(rgb, _Reveal);
            }
            ENDHLSL
        }
    }
}
