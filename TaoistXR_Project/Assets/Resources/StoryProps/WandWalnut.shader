Shader "Taoist/WandWalnut"
{
    Properties { [MainTexture] _BaseMap ("D03 wood", 2D) = "white" {} }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Opaque" }
        Pass
        {
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_instancing
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            TEXTURE2D(_BaseMap); SAMPLER(sampler_BaseMap);
            struct Input
            {
                float3 pos : POSITION;
                float3 normal : NORMAL;
                float2 uv : TEXCOORD0;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };
            struct Output
            {
                float4 pos : SV_POSITION;
                float2 uv : TEXCOORD0;
                half3 normal : TEXCOORD1;
                half3 view : TEXCOORD2;
                float grain : TEXCOORD3;
                UNITY_VERTEX_OUTPUT_STEREO
            };
            Output Vert(Input v)
            {
                Output o;
                UNITY_SETUP_INSTANCE_ID(v);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
                o.pos = TransformObjectToHClip(v.pos);
                o.normal = TransformObjectToWorldNormal(v.normal);
                o.view = GetWorldSpaceNormalizeViewDir(TransformObjectToWorld(v.pos));
                o.uv = v.uv;
                o.grain = v.pos.x*1910+v.pos.y*1230+v.pos.z*26;
                return o;
            }
            half4 Frag(Output i) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i);
                half3 wood = SAMPLE_TEXTURE2D(_BaseMap,sampler_BaseMap,i.uv).rgb;
                half3 n = normalize(i.normal);
                half3 key = normalize(half3(-.48,.85,-.31));
                half light = saturate(dot(n,key));
                half glint = saturate(dot(n, normalize(i.view+key)));
                half vein = sin(i.grain+1.5*sin(i.uv.y*193));
                half3 color = max(wood*half3(1.15,.84,.68),half3(.075,.024,.008)) * (.55+.62*light+.07*vein);
                color += half3(.15,.092,.055)*pow(glint,16);
                color += half3(.027,.006,.002)*saturate(-n.y);
                return half4(color,1);
            }
            ENDHLSL
        }
    }
}
