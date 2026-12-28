Shader "Taoist/FlightSky"
{
    Properties { [MainTexture] _BaseMap ("E19 close-up", 2D) = "black" {} }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Opaque" "Queue"="Background" }
        Pass
        {
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_instancing
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            TEXTURE2D(_BaseMap); SAMPLER(sampler_BaseMap);
            struct Input { float3 pos : POSITION; float2 uv : TEXCOORD0; UNITY_VERTEX_INPUT_INSTANCE_ID };
            struct Output { float4 pos : SV_POSITION; float2 uv : TEXCOORD0; UNITY_VERTEX_OUTPUT_STEREO };
            Output Vert(Input v)
            {
                Output o;
                UNITY_SETUP_INSTANCE_ID(v);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
                o.pos = TransformObjectToHClip(v.pos);
                o.uv = v.uv;
                return o;
            }
            half3 Sky(float2 p)
            {
                return SAMPLE_TEXTURE2D_LOD(_BaseMap, sampler_BaseMap, float2(p.x,1440-p.y)/1440,0).rgb;
            }
            half4 Frag(Output i) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i);
                float2 p = float2(i.uv.x,1-i.uv.y)*1440;
                half3 original = SAMPLE_TEXTURE2D(_BaseMap,sampler_BaseMap,i.uv).rgb;
                // Last frame only. The wings flare upwards, well beyond the sphere.
                float2 d = p - float2(743,622);
                if (abs(d.x)>173 || abs(d.y)>98) return half4(original,1);
                float sphere = 1-smoothstep(44,68,length(d));
                float2 tip = float2(max(abs(d.x)-98,0), d.y+10+max(abs(d.x)-70,0)*.16);
                float wing = 1-smoothstep(39,70,length(tip));
                // Follow the cloud bank diagonally with clean strips on both sides.
                // Rendering from the same plate keeps the sky fixed to the headset dome.
                float slope = d.x*.11 + 4*sin(p.x*.052);
                float t = smoothstep(560,677,p.y-slope);
                half3 high = Sky(float2(p.x+9,548-(p.y-555)*.37+slope*.5));
                half3 low = Sky(float2(p.x-6,686+(685-p.y)*.39+slope*.35));
                half3 left = Sky(float2(593-(p.x-593)*.13,p.y));
                half3 right = Sky(float2(894+(894-p.x)*.13,p.y));
                half3 band = lerp(left,right,smoothstep(580,839,p.x));
                float2 edge = abs(d)/float2(156,73);
                half3 sky = lerp(band,lerp(high,low,t),.75*smoothstep(-.8,.9,edge.y-edge.x));
                return half4(lerp(original,sky,max(wing,sphere)),1);
            }
            ENDHLSL
        }
    }
}
