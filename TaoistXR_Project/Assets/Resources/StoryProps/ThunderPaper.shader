Shader "Taoist/ThunderPaper"
{
    Properties
    {
        [MainTexture] _BaseMap ("Hall parchment", 2D) = "white" {}
        _Seal ("Paper coverage", Range(0,1)) = 1
    }
    SubShader
    {
        // Immediately behind the cinnabar print, in front of the ward.
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Transparent" "Queue"="Transparent+109" }
        Pass
        {
            Cull Off ZWrite Off Blend One OneMinusSrcAlpha
            HLSLPROGRAM
            #pragma target 3.0
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_instancing
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            TEXTURE2D(_BaseMap);
            SAMPLER(sampler_BaseMap);
            CBUFFER_START(UnityPerMaterial)
                float _Seal;
            CBUFFER_END
            struct Input
            {
                float3 p:POSITION;
                float2 uv:TEXCOORD0;
                half4 color:COLOR;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };
            struct Output
            {
                float4 pos:SV_POSITION;
                float4 uv:TEXCOORD0;
                half3 tint:COLOR;
                UNITY_VERTEX_OUTPUT_STEREO
            };
            Output Vert(Input v)
            {
                Output o;
                UNITY_SETUP_INSTANCE_ID(v);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
                o.pos = TransformObjectToHClip(v.p);
                o.uv = float4(v.uv,v.p.xy/float2(.07,.14));
                o.tint = v.color.rgb*half3(.955,.87,.73);
                return o;
            }
            half4 Frag(Output i):SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i);
                half3 grain = SAMPLE_TEXTURE2D(_BaseMap,sampler_BaseMap,i.uv.xy).rgb;
                half3 paper = grain*i.tint;
                if (_Seal>=1) return half4(paper,1);

                // Grow from the vertical stroke, picking up the fibres in the
                // photographed paper along the moving, incandescent edge.
                float2 p = abs(i.uv.zw);
                float front = .69*p.x + .31*p.y*p.y + .064*(.45-grain.g);
                float d = front-lerp(-.21,1.25,_Seal);
                half a = 1-smoothstep(-.17,.17,d);
                half glow = exp2(-145*d*d);
                return half4(paper*a + half3(1,.45,.083)*glow, a);
            }
            ENDHLSL
        }
    }
}
