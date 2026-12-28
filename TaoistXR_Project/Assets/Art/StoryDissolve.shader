Shader "Taoist/StoryDissolve"
{
    Properties
    {
        [MainTexture] _BaseMap ("New shot", 2D) = "black" {}
        _Previous ("Last frame", 2D) = "black" {}
        _Progress ("Progress", Range(0, 1)) = 1
        [HideInInspector] _Sunlight ("Courtyard light", Range(0,1)) = 0
        [HideInInspector] _Opacity ("Opacity", Range(0,1)) = 1
        [HideInInspector] _ZTest ("Depth comparison", Float) = 4
        [HideInInspector] _ZWrite ("Write depth", Float) = 1
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Opaque" }
        Pass
        {
            ZTest [_ZTest]
            ZWrite [_ZWrite]
            Blend SrcAlpha OneMinusSrcAlpha
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_instancing
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            TEXTURE2D(_BaseMap); SAMPLER(sampler_BaseMap);
            TEXTURE2D(_Previous); SAMPLER(sampler_Previous);
            CBUFFER_START(UnityPerMaterial)
                float _Progress;
                float _Sunlight;
                float _Opacity;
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
            half4 Frag(Varyings i) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i);
                half3 a = SAMPLE_TEXTURE2D(_Previous, sampler_Previous, i.uv).rgb;
                half3 b = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, i.uv).rgb;
                half3 colour = lerp(a, b, _Progress);
                float2 toSun = i.uv - float2(.5,.50);
                half light = .66h * _Sunlight * _Sunlight * exp2(-14 * dot(toSun, toSun));
                return half4(lerp(colour, half3(1,.67,.34), light), _Opacity);
            }
            ENDHLSL
        }
    }
}
