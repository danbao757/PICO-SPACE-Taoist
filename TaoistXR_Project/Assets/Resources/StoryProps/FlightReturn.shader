Shader "Taoist/FlightReturn"
{
    Properties
    {
        [MainTexture] _BaseMap ("F01 opening frame", 2D) = "black" {}
        [HideInInspector] _VideoDetail ("Moving frame", Float) = 0
        _Shadow ("Tray XZ, height and contact", Vector) = (0,0,0,0)
        _Handoff ("Filmed prize", Range(0,1)) = 0
        _SeatDistance ("Case distance in metres", Float) = .68
        _NearWeight ("Case stereo depth", Range(0,1)) = 1
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "Queue"="Background" "RenderType"="Opaque" }
        Pass
        {
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_instancing
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            TEXTURE2D(_BaseMap); SAMPLER(sampler_BaseMap);
            #include "SceneDetail.hlsl"
            CBUFFER_START(UnityPerMaterial)
                float4 _BaseMap_TexelSize;
                float4 _Shadow;
                float _VideoDetail;
                float _Handoff, _SeatDistance, _NearWeight;
            CBUFFER_END
            struct Input
            {
                float3 position : POSITION;
                float2 uv : TEXCOORD0;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };
            struct Output
            {
                float4 position : SV_POSITION;
                float2 uv : TEXCOORD0;
                UNITY_VERTEX_OUTPUT_STEREO
            };

            Output Vert(Input v)
            {
                Output o;
                UNITY_SETUP_INSTANCE_ID(v);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
                // Bring the photographed hands and case to the prize's binocular
                // depth. Preserve centre-eye UV interpolation across the shoulders.
                float2 pixel = float2(v.uv.x, 1-v.uv.y) * 1440;
                float radius = length((pixel - float2(756.6,843.7)) / float2(109,100));
                float nearWeight = _NearWeight * (1-smoothstep(.86,2.15,radius));
                float invScale = lerp(1, length(v.position)/_SeatDistance, nearWeight);
                o.position = TransformObjectToHClip(v.position / invScale) * invScale;
                // The poster is a background, never a cut plane through the wings.
                o.position.z = lerp(UNITY_RAW_FAR_CLIP_VALUE, UNITY_NEAR_CLIP_VALUE, .0001) * o.position.w;
                o.uv = v.uv;
                return o;
            }

            half3 Frame(float2 p)
            {
                return SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, float2(p.x,1440-p.y)/1440).rgb;
            }

            half4 Frag(Output i) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i);
                float2 p = float2(i.uv.x, 1-i.uv.y) * 1440;
                half3 original = Frame(p);
                // F01 keeps this material as playback takes over from the static case.
                // Do not filter the held poster, the repaired lining or the contact shadow.
                [branch] if (_VideoDetail > .5)
                    original = SceneDetail(i.uv, abs(_BaseMap_TexelSize.xy) * 2.25, original, 1.2h);
                float2 d = p - float2(756.6,843.7);
                if (_Handoff >= 1 || abs(d.x) > 46 || abs(d.y) > 23)
                    return half4(original,1);

                // Work along the slanted hinge. Only replace the sphere and
                // the little gold detail to its right, stopping at the front lip.
                float row = d.y - .086*d.x;
                float mask = 1-smoothstep(15.5,18.2,length(d));
                float detail = length((d-float2(15.5,9.5))/float2(10,7.5));
                mask = max(mask, 1-smoothstep(.82,1.15,detail));
                float rim = 1-smoothstep(13.9,15.2,row);
                float sampleX = 779 + .19*d.x;
                half3 lid = Frame(float2(sampleX, p.y+.086*(sampleX-p.x)));
                half3 lining = lerp(Frame(float2(734,clamp(842+row,845,854))),
                                     Frame(float2(785,clamp(846+row,849,859))),
                                     smoothstep(-18,25,d.x));
                half3 empty = lerp(lid,lining,smoothstep(-.6,2.2,row));
                half3 colour = lerp(original,empty,mask*rim);

                // Project the ball's soft contact shadow onto the velvet only.
                float2 centre = float2(_Shadow.x*620 + 2, 10 - _Shadow.y*150);
                float2 q = (float2(d.x,row)-centre) / float2(18,5.5);
                float shadow = exp2(-1.6*dot(q,q)) * _Shadow.w;
                colour *= 1 - .76*shadow*rim*smoothstep(1,5,row)*(1-smoothstep(28,40,abs(d.x)));
                return half4(lerp(colour,original,_Handoff),1);
            }
            ENDHLSL
        }
    }
}
