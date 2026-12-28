Shader "Taoist/DuelHall"
{
    Properties
    {
        [MainTexture] _BaseMap ("Film", 2D) = "white" {}
        [HideInInspector] _VideoDetail ("Moving frame", Float) = 0
        _EmptyTable ("D02 clean velvet", 2D) = "black" {}
        _WandMask ("D03 frame, D04, fingers, withdrawal", Vector) = (0,0,0,0)
        _WandShadow ("Contact centre, slope, opacity", Vector) = (0,0,0,0)
        _Light ("Spell or wand, seal, ward, lightning", Vector) = (0,0,0,0)
    }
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
            #include "SceneDetail.hlsl"
            TEXTURE2D(_EmptyTable);
            CBUFFER_START(UnityPerMaterial)
                half4 _Light;
                float4 _WandMask, _WandShadow;
                float4 _BaseMap_TexelSize;
                float _VideoDetail;
            CBUFFER_END
            struct Input
            {
                float4 pos : POSITION;
                float2 uv : TEXCOORD0;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };
            struct Output
            {
                float4 pos : SV_POSITION;
                float2 uv : TEXCOORD0;
                UNITY_VERTEX_OUTPUT_STEREO
            };
            Output Vert(Input v)
            {
                Output o;
                UNITY_SETUP_INSTANCE_ID(v);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
                o.pos = TransformObjectToHClip(v.pos.xyz);
                o.uv = v.uv;
                return o;
            }
            half glow(float2 p, float2 centre, float2 radius)
            {
                float2 d = (p - centre) / radius;
                half a = saturate(1.0-dot(d,d));
                return a*a;
            }
            half4 Frag(Output i) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i);
                half3 film = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, i.uv).rgb;
                // Keep the replacement cloth, wand shadow and added spell light out of this filter.
                UNITY_BRANCH if (_VideoDetail > .5)
                    film = SceneDetail(i.uv, abs(_BaseMap_TexelSize.xy) * 2.25, film, 1.2h);
                float2 p = float2(i.uv.x,1-i.uv.y)*1440;
                // Replace only the strip of cloth occupied by the filmed prop.
                // The live sleeve and closing fingers stay above the new shaft.
                UNITY_BRANCH if (_WandMask.x <= 0 && _WandMask.y == 0 && _WandShadow.w > 0)
                {
                    float2 clothDelta = p-_WandShadow.xy;
                    clothDelta.x += clothDelta.y*_WandShadow.z + 4;
                    film *= 1-.42*_WandShadow.w*glow(clothDelta,0,float2(12,68));
                }
                UNITY_BRANCH if (_WandMask.x > 0 && p.y > 783 && p.y < 1120 && p.x > 630 && p.x < 1040)
                {
                    float dropped = smoothstep(8,12,_WandMask.x);
                    float2 d = abs(p-lerp(float2(933,854),float2(818,1016),dropped));
                    float2 edge = 1-smoothstep(lerp(float2(52,47),float2(142,80),dropped),
                                               lerp(float2(85,68),float2(179,103),dropped),d);
                    half3 clean = SAMPLE_TEXTURE2D(_EmptyTable,sampler_BaseMap,i.uv).rgb;
                    film = lerp(film,clean,edge.x*edge.y);
                    float2 offset = p-_WandShadow.xy;
                    offset.x += offset.y*_WandShadow.z + 4;
                    film *= 1-.46*_WandShadow.w*glow(offset,0,float2(11,71));
                }
                UNITY_BRANCH if (_WandMask.y > 0 && p.y > 938 && p.y < 1100 && p.x > 749 && p.x < 920)
                {
                    float f = _WandMask.w;
                    float centre = 791 + f*(3.5+2.5*f) + (p.y-1008)*(-.06+.08*f);
                    float width = 10 + 3*f;
                    float mask = 1-smoothstep(width,width+10,abs(p.x-centre));
                    float top = 951+55*_WandMask.z-4*f;
                    mask *= smoothstep(top,top+6,p.y)*(1-smoothstep(1077,1094,p.y));
                    float span = width + 12;
                    half3 left = SAMPLE_TEXTURE2D(_BaseMap,sampler_BaseMap,float2((centre-span)/1440.,i.uv.y)).rgb;
                    half3 right = SAMPLE_TEXTURE2D(_BaseMap,sampler_BaseMap,float2((centre+span)/1440.,i.uv.y)).rgb;
                    film = lerp(film,lerp(left,right,saturate(.5+.5*(p.x-centre)/span)),mask);
                }
                UNITY_BRANCH if (!any(_Light)) return half4(film,1);
                // Light in the footage's coordinates. Keep the pile of the red
                // carpet, highlights of the stone and folds of black robes intact.
                half3 pool = max(_Light.x,0) * half3(.45,.022,.008) * glow(p,float2(470,689),float2(198,183));
                pool += _Light.y * half3(.58,.25,.045) * glow(p,float2(576,965),float2(338,195));
                pool += _Light.z * half3(.047,.21,.49) * glow(p,float2(902,710),float2(306,297));
                half r = glow(p,float2(902,633),float2(370,440)) + .84 * glow(p,float2(860,914),float2(460,140));
                // Let the bright windows fall into shade as lightning gathers,
                // leaving the professor and the carpet readable at contact.
                half sky = glow(p,float2(964,590),float2(410,346));
                film *= 1 - min(.68h,_Light.w*1.7h)*sky;
                // Keep the floating gold lettering readable against the
                // side window as the room falls into the ward's blue shade.
                film *= 1-.74h*_Light.z*glow(p,float2(1106,702),float2(116,215));
                pool += _Light.w * half3(.30,.19,.83) * r;
                half luma = dot(film,half3(.28,.58,.14));
                // The physical tip touches the outer edge of the take. Carry
                // the light up the filmed shaft even when the tip is cropped.
                UNITY_BRANCH if (_Light.x < 0)
                {
                    float u = saturate((1+_Light.x)*1.46);
                    float2 wand = lerp(float2(1285,643),float2(1436,496),u);
                    half hot = glow(p,wand,float2(17,17));
                    half haze = glow(p,wand,float2(55,55));
                    film += (half3(.82,.95,1)*hot + half3(.032,.11,.31)*haze)*saturate(-_Light.x*3.5);
                }
                return half4(film + pool * (.066 + luma*1.55) * saturate(1-film),1);
            }
            ENDHLSL
        }
    }
}
