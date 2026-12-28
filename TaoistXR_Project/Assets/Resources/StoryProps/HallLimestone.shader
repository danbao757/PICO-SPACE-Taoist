Shader "Taoist/HallLimestone"
{
    Properties
    {
        [MainTexture] _BaseMap ("Landing", 2D) = "white" {}
        _Reveal ("Return from the portraits", Range(0,1)) = 1
        _DoorBlend ("Doorway at docking", Range(0,1)) = 0
        _Runes ("Charge / lifted / pulse / fade", Vector) = (0,0,1,0)
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Opaque" "Queue"="Geometry+30" }
        Pass
        {
            Cull Off
            ZWrite On
            Blend SrcAlpha OneMinusSrcAlpha
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_instancing
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            TEXTURE2D(_BaseMap); SAMPLER(sampler_BaseMap);
            CBUFFER_START(UnityPerMaterial)
                half _Reveal;
                half _DoorBlend;
                half4 _Runes;
            CBUFFER_END
            struct Attributes
            {
                float3 vertex : POSITION;
                float2 uv : TEXCOORD0;
                float2 stone : TEXCOORD1;
                half4 shade : COLOR;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };
            struct Varyings
            {
                float4 clip : SV_POSITION;
                float2 uv : TEXCOORD0;
                float2 stone : TEXCOORD1;
                half4 shade : COLOR;
                float2 vein : TEXCOORD2;
                UNITY_VERTEX_OUTPUT_STEREO
            };
            Varyings Vert(Attributes i)
            {
                Varyings o;
                UNITY_SETUP_INSTANCE_ID(i);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
                o.clip = TransformObjectToHClip(i.vertex);
                o.uv = i.uv;
                o.stone = i.stone;
                o.shade = i.shade;
                o.vein = i.vertex.xz + i.vertex.y * float2(.36,1.6);
                return o;
            }
            half4 Frag(Varyings i) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i);
                half3 plate = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, i.uv).rgb;
                float x = i.stone.x, t = i.stone.y;
                if (t < -2.5)
                {
                    // A hidden doorway must not depth-mask the rising rail ends.
                    clip(_DoorBlend - .001h);
                    return half4(plate * i.shade.rgb, _Reveal * _DoorBlend);
                }
                if (t < -1) return half4(plate * i.shade.rgb, _Reveal);
                // Soft shadows from the pitched parapets and their pierced openings.
                half edge = smoothstep(.55, .91, abs(x));
                half pier = smoothstep(.12, .48, abs(frac(t + x * .54) - .5));
                half occlusion = 1 - edge * (.32h + .28h * pier) * i.shade.a;
                // Broken reflected light from the lamps on opposite walls.
                half glow = .5h + .5h * sin(.79 * t + x * 2.8);
                half3 lamp = lerp(half3(.90,.91,.93), half3(1.12,1.04,.95), glow);
                half3 stone = plate * lamp * occlusion * i.shade.rgb * half3(1.025,.927,.838);
                // Break up the even stone with details from the same warm
                // limestone. Reflect at the sample boundary to avoid UV seams.
                float2 grain = abs(frac(i.vein * float2(.90,1.12)) - .5);
                half3 detail = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap,
                    float2(.456,.194) + grain * float2(.31,.18)).rgb;
                half fleck = saturate((detail.g - .12h) * 3.5h);
                stone *= .82h + .34h * fleck;
                // Foot traffic polishes the centre of the lip. Along the
                // margins each pier shades the joint where it meets the stair.
                float run = frac(t);
                half wear = (1 - smoothstep(.05,.86,abs(x))) *
                            (1 - smoothstep(.01,.18,run)) * i.shade.a;
                half joint = smoothstep(.77,1,run) * i.shade.a;
                half root = smoothstep(.70,.95,abs(x)) *
                            (1 - smoothstep(.05,.43,min(run,1-run))) * i.shade.a;
                stone *= 1 - .23h * joint - .36h * root;
                stone += wear * (.55h + .45h * fleck) * half3(.045,.032,.018);
                half haze = saturate(t * .0025);
                stone = lerp(stone, half3(.18,.115,.08), haze);
                // A pair of gold inlays follows the physical step edges to the arch.
                float ring = abs(abs(x)-.82);
                float inlay = 1-smoothstep(.009,.031,ring);
                float lozenge = abs(ring+abs(run-.41)*.25-.067);
                float marks = 1-smoothstep(.007,.023,lozenge);
                half energy = _Runes.x*(.46+.32*sin(t*1.31-_Time.y*6.0)) +
                    (1-smoothstep(.3,2.5,abs(t-_Runes.z*13)))*_Runes.w*2.2;
                stone += half3(1.0,.52,.10)*max(inlay,marks)*energy*i.shade.a;
                return half4(stone, _Reveal);
            }
            ENDHLSL
        }
    }
}
