Shader "Taoist/ThunderInk"
{
    Properties { _Phase ("Age or imprint, stroke, mode, charge", Vector) = (0,0,0,0) }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Transparent" "Queue"="Transparent+110" }
        Pass
        {
            Cull Off ZWrite Off Blend One OneMinusSrcAlpha
            HLSLPROGRAM
            #pragma target 3.0
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_instancing
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
                float4 _Phase;
            CBUFFER_END
            struct Input
            {
                float3 p:POSITION;
                half4 touched:COLOR;
                float4 brush:TEXCOORD0;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };
            struct Output
            {
                float4 pos:SV_POSITION;
                half paint:TEXCOORD1;
                float4 brush:TEXCOORD0;
                UNITY_VERTEX_OUTPUT_STEREO
            };
            Output Vert(Input v)
            {
                Output o;
                UNITY_SETUP_INSTANCE_ID(v);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
                o.pos = TransformObjectToHClip(v.p);
                o.brush = v.brush;
                o.paint = v.touched.r;
                return o;
            }

            half impression(float2 p, float aa)
            {
                // An incised square with a double-meander and central cross.
                // Space for the four negative shapes keeps it clear at small sizes.
                float2 q = abs(p);
                float d = max(q.x,q.y);
                float fold = min(abs(d-.79),min(q.x,q.y));
                float2 r = q-.4;
                float key = min(max(abs(r.x+.18),abs(r.y)-.17),
                               max(abs(r.x)-.18,abs(r.y-.17)));
                key = min(key,max(abs(r.x-.18),abs(r.y+.055)-.20));
                float chip = .018*sin(p.x*52+p.y*16)*sin(p.y*31);
                return (1-smoothstep(.96-aa,.96+aa,d+chip))
                     * smoothstep(.061-aa,.061+aa,min(fold,key)+chip);
            }

            half4 Frag(Output i):SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i);
                float u = i.brush.x;
                float x = abs(u);
                float aa = clamp(fwidth(u)*.46,.019,.38);
                float t = i.brush.y;
                float layer = i.brush.z;
                float distanceMM = i.brush.w;
                float stem = step(.5,layer);
                float energy = _Phase.w;

                if (layer>2.5)
                {
                    half a = impression(i.brush.xy,aa)*.89*smoothstep(.58,.96,_Phase.x);
                    return half4((half3(.33,.016,.005)+energy*half3(.38,.063,.006))*a,a);
                }

                if (_Phase.z>0)
                {
                    // Fibre gaps run along the stroke instead of shimmering in
                    // screen space. Drop high frequencies for the distant paper.
                    float detail = 1-smoothstep(.065,.23,aa);
                    float bristle = sin(.076*distanceMM+26*u);
                    float rough = .042*sin(.62*distanceMM+3*u)+.032*sin(1.2*distanceMM);
                    float pigment = 1-smoothstep(.65-aa,.65+aa,x+detail*rough);
                    float dry = smoothstep(.69,1,bristle)*smoothstep(.17,.61,x)*detail;
                    float density = layer>1.5 ? .46 : lerp(.80,.95,stem);
                    half a = pigment*(density-.47*dry);
                    if (layer>1.5) a *= smoothstep(.62,1,_Phase.x);
                    half3 baseInk = lerp(half3(.205,.009,.003),half3(.39,.029,.006),.52+.36*bristle*detail);
                    half3 colour = baseInk*a;
                    if (layer<1.5 && energy>0)
                    {
                        float delta = 7.0*(1.25*energy-.1-t);
                        float spark = exp2(-delta*delta);
                        float lit = (1-smoothstep(energy-.07,energy+.05,t))*energy;
                        float radiance = (.74*lit+1.54*spark*energy)*(.54+.46*stem);
                        colour += half3(1,.385,.035)*radiance*saturate(1-x*x);
                        colour += half3(.47,.69,.51)*radiance*exp2(-13*x*x);
                    }
                    return half4(colour,a);
                }

                float age = _Phase.x;
                float pen = _Phase.y>0 ? _Phase.y : frac(age*.44);
                float d = (pen-t)*18;
                half tip = exp2(-d*d)*stem;
                half swept = 1-smoothstep(_Phase.y-.006,_Phase.y+.021,t);
                half stroke = 1-smoothstep(.285-aa,.285+aa,x);
                half halo = saturate(1-x*x);
                // Hand mode uses only the part of the mesh swept by the fingertip.
                // The paper's remaining ornament fills during the final seal.
                if (_Phase.z<0)
                {
                    swept = lerp(i.paint,1,energy);
                    half outline = (.18+.22*stem)*stroke+.047*halo*halo;
                    half3 lit = half3(1,.475,.083)*(outline+swept*(1.19*stroke+.31*halo*halo));
                    lit += half3(.34,.53,.46)*swept*exp2(-33*x*x);
                    half alpha = saturate((.56+.38*swept)*stroke+.11*halo);
                    return half4(lit,alpha)*smoothstep(.08,.43,age);
                }
                half strength = .34+.32*stem+.64*swept+1.24*tip;
                half3 gold = half3(1,.446,.068)*(strength*stroke + halo*halo*(.09+.27*tip+.14*swept));
                gold += half3(.22,.54,.52)*stroke*(tip+.43*swept);
                return half4(gold,saturate(stroke*.86+.19*halo))*smoothstep(.08,.43,age);
            }
            ENDHLSL
        }
    }
}
