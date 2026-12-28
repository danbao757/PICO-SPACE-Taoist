Shader "Taoist/DuelFire"
{
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "Queue"="Transparent+130" "RenderType"="Transparent" }
        Pass
        {
            Cull Off ZWrite Off Blend One One
            HLSLPROGRAM
            #pragma target 3.0
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_instancing
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            struct Input
            {
                float3 pos : POSITION;
                float3 uv : TEXCOORD0;
                half4 color : COLOR;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };
            struct Output
            {
                float4 pos : SV_POSITION;
                float3 uv : TEXCOORD0;
                half4 light : TEXCOORD1;
                UNITY_VERTEX_OUTPUT_STEREO
            };
            Output Vert(Input v)
            {
                Output o;
                UNITY_SETUP_INSTANCE_ID(v);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
                o.pos = TransformObjectToHClip(v.pos);
                o.uv = v.uv;
                o.light = v.color;
                return o;
            }
            half coverage(float2 ends, float fade)
            {
                float2 mask = smoothstep(-fade,fade,ends);
                return mask.x-mask.y;
            }

            half4 Frag(Output i) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i);
                // A ribbon carries the hot channel and both falloffs together.
                // Preserve the return stroke even with bloom disabled on mobile.
                half d = abs(i.uv.x);
                half aa = clamp(fwidth(i.uv.x)*.48h,.01h,.45h);
                UNITY_BRANCH if (i.uv.z > 0)
                {
                    float2 ends = float2(i.uv.y, i.uv.y-i.uv.z);
                    half core = (1-smoothstep(.04h-aa,.086h+aa,d))*coverage(ends,.12);
                    half inner = exp2(-d*d*50)*coverage(ends,.27);
                    half outer = exp2(-d*d*6.0h)*coverage(ends,.77);
                    half3 emission = core*half3(1.23h,1.39h,1.7h) +
                        inner*i.light.rgb + outer*(i.light.rgb*.245h);
                    return half4(emission*i.light.a,0);
                }
                half a = saturate(1 - dot(i.uv,i.uv));
                return half4(i.light.rgb*a*a*a,0);
            }
            ENDHLSL
        }
    }
}
