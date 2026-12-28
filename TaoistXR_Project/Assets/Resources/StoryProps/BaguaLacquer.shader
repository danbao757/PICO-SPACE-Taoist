Shader "Taoist/BaguaLacquer"
{
    Properties { _Flow ("Age, impact, left and right strokes", Vector) = (0,-1,-1,-1) }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Transparent" "Queue"="Transparent+90" }
        Pass
        {
            Cull Off ZWrite Off
            Blend One OneMinusSrcAlpha
            HLSLPROGRAM
            #pragma target 3.0
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_instancing
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
                float4 _Flow;
            CBUFFER_END
            struct Attributes
            {
                float3 positionOS : POSITION;
                float4 gate : TEXCOORD0;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };
            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float4 gate : TEXCOORD0;
                float2 plane : TEXCOORD1;
                UNITY_VERTEX_OUTPUT_STEREO
            };
            float halo(float d, float invWidth)
            {
                float x = d * invWidth;
                return exp2(-x*x);
            }

            Varyings Vert(Attributes v)
            {
                Varyings o;
                UNITY_SETUP_INSTANCE_ID(v);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
                if (_Flow.z < 0)
                {
                    float r = length(v.gate.xy);
                    float wake = r - _Flow.y * 3.45;
                    // The red shot depresses the centre first. The crest travels
                    // through the actual surface, visible from both eyes.
                    float bow = -.018 * saturate(r*r) * smoothstep(0,.31,_Flow.x);
                    float impulse = -.023 * halo(wake,5) + .013 * halo(wake+.25,6);
                    v.positionOS.z += bow + impulse * step(0,_Flow.y);
                }
                o.positionCS = TransformObjectToHClip(v.positionOS.xyz);
                o.gate = v.gate;
                o.plane = v.positionOS.xy / .42;
                return o;
            }

            // White-hot ridges, gold leaf, then a broad translucent amber falloff.
            half4 leaf(float light, float density)
            {
                half3 gold = half3(1,.39,.058) * min(light, 1.1);
                gold += half3(.22,.46,.38) * saturate(light - .76);
                return half4(gold, saturate(.56 * light + density));
            }

            float star(float2 p)
            {
                p = abs(p);
                return 1.4 * halo(length(p), 58)
                     + .58 * halo(min(p.x,p.y), 210) * halo(max(p.x,p.y), 14)
                     + .34 * halo(length(p), 17);
            }

            half4 traceArc(float2 q, float progress, float aa)
            {
                float age = _Flow.x;
                float radius = length(q);
                float x = radius - 1;
                float tip = q.x < 0 ? _Flow.z : _Flow.w;
                float walked = 1 - smoothstep(tip, tip+.004, progress);
                float sweep = frac(age * .49) * 1.24 - .12;
                float d = progress - sweep;
                float moving = halo(d, 10);
                float knot = (1 - smoothstep(.02,.14,progress)) + smoothstep(.88,1,progress);
                float strand = .034 * sin(progress * 15.708 - age*2.2);
                float light = (.31 + .67*walked + moving*.58 + .22*knot) *
                              (halo(x, 1/(aa+.002)) + .26 * halo(x,31));
                light += (.16+.25*moving+.19*walked) * halo(x-strand,1/aa);
                light += .35 * halo(abs(x) + 2*abs(frac(progress*6+.5)-.5)*.52 - .018,1/aa);
                light += star(float2(x,d*3.14)) * .92;
                light += star(float2(x,(progress-tip)*3.14)) * (.53 + .62*walked);
                return leaf(light, 0) * smoothstep(0,.22,age);
            }

            float fish(float2 p, float r, float aa)
            {
                float2 z = p.y >= 0 ? p : -p;
                float eye = length(z-float2(0,.157));
                float split = z.x > 0 ? abs(eye-.157) : min(r,abs(r-.314));
                float edge = min(abs(r-.314),split);
                float fillet = halo(edge,1/(aa+.0028)) + .26 * halo(edge,36);
                float beads = halo(eye-.035,1/(aa+.001)) + .48 * halo(eye,23);
                float side = (z.x < 0 || eye < .157) ? 1 : -1;
                float wash = .065 * saturate(side * sign(p.y)) * saturate((.314-r)*100);
                return fillet + beads + wash;
            }

            float trigrams(float2 q, float code, float aa)
            {
                float row = clamp(floor((q.y-.52) / .082),0,2);
                float broken = 1 - step(.5,frac((code+.01) * exp2(-row-1)));
                float y = abs(q.y - .561 - row*.082);
                float x = abs(q.x);
                float tip = max(x-.151,lerp(-.18,.034,broken) - x);
                float edge = max(max(tip,y-.022),tip + y-.015);
                return .65 * (1 - smoothstep(-aa,aa,edge))
                     + .62 * halo(edge+.004,1/aa)
                     + .29 * halo(max(edge,0),39);
            }

            half4 Frag(Varyings i) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i);
                float2 q = i.gate.xy;
                float r = length(q);
                float s = q.x / max(r,.001);
                // Angle as fractions of a 45-degree gate. Sectors are bounded to ±22.5 degrees.
                float sector = s * (1.27324 + s*s*.227);
                float angle = i.gate.z - sector;
                float aa = max(length(ddx(i.plane)) * (_Flow.z >= 0 ? 2.33333 : 1), .0026);
                if (_Flow.z >= 0)
                    return traceArc(i.plane * 2.33333,1 - abs(frac(angle*.125+.5)-.5)*2,aa);

                float age = _Flow.x;
                float impact = _Flow.y;
                float a = abs(sector);
                float2 p = i.plane;
                float sheen = sin(7*p.y + 5*p.x - age * 4);
                float band = halo(frac(angle*.25 - age*.53 + .5)-.5,8);
                float warm = .8 + sheen * .15 + band * .51;
                float glass = 1 - smoothstep(.87,.98,r);
                float light = 0;
                if (r < .39)
                {
                    float center = fish(p,r,aa) + .49 * halo(r-.341,1/aa);
                    light += center * smoothstep(.012,.16,age) * (.98 + .14*sheen);
                }
                // Two nested octagons with linked lozenges at their corners.
                float oct = min(abs(q.y-.422),abs(q.y-.796));
                float bevel = min(abs(q.y-.44),abs(q.y-.78));
                float gap = abs(.382683*q.y-.92388*abs(q.x));
                float diamond = abs(gap + .43 * abs(r-.651) - .066);
                float spine = halo(gap,1/aa) * smoothstep(.48,.56,r)*(1-smoothstep(.76,.84,r));
                float frame = .74 * halo(oct,1/(aa+.0012)) + .38*halo(bevel,1/aa)
                            + .36*spine + .58*halo(diamond,1/aa) + .45*halo(gap+.45*abs(r-.65),37);
                float engrave = .44 * halo(r-.376,1/aa) + .28 * halo(r-.875,1/aa);
                frame += engrave + .13*halo(oct,24);
                float birth = smoothstep(.035,.20,age);
                light += frame * warm * birth;
                float ignite = smoothstep(.09,.20,age - i.gate.z*.026);
                light += trigrams(q,i.gate.w,aa) * (warm + .2) * ignite;

                // Segmented compass, travelling gilt thread and eight nodal flares.
                if (r > .75)
                {
                    float carrier = angle * 16 - age * 1.54;
                    float marks = abs(frac(carrier+.5)-.5) * .043;
                    float major = abs(frac(carrier*.25+.5)-.5);
                    float dial = halo(marks,1/aa) * halo(r-.905,major < .1 ? 40 : 83);
                    float ridge = min(abs(r-.949),abs(r-.979));
                    float knot = abs(abs(r-.962) * .93 + a * .64 - .048);
                    float ribbon = sin(12.5664*angle-age*2.6)*.025;
                    float flare = star(float2(a*.74,r-.962));
                    float rim = .56*dial + .82 * halo(ridge,1/(aa+.0007))
                              + .21 * halo(ridge,19) + .42*halo(knot,1/aa)
                              + .29 * halo(r-1.022-ribbon,1/aa) + .75*flare;
                    float opened = smoothstep(0,.135,age);
                    // Keep the traced filament continuous across the input / cast boundary.
                    light += rim * warm * opened + (1-opened) *
                        (halo(r-1,1/(aa+.002)) + .23*halo(r-1,31));
                    // Motes are indexed by angle. Their phase remains continuous through impact.
                    float cell = angle*11;
                    float seed = frac(floor(cell)*.61803);
                    float fly = frac(seed + age*(.30+.22*seed));
                    float dy = r - .978 - .24*fly - max(impact,0)*.58;
                    float dx = (frac(cell)-.5)*.074;
                    light += halo(dx,165) * halo(dy, impact<0 ? 106 : 36)
                           * (1-fly) * birth * (1-smoothstep(1.21,1.30,r));
                }

                float wave = impact * 3.45;
                float wake = r - wave;
                float echo = r - wave*.70 + .08;
                float ripple = (halo(wake,67) + .42*halo(wake,9) + .47*halo(echo,97))
                             * (1-smoothstep(.84,1.15,r)) * step(0,impact);
                float flash = step(0,impact) * halo(impact,12);
                float spark = halo(r,4) + .66*halo(p.y,43)*halo(p.x,1.9);
                light = light * (1 + .68 * halo(wake,6)*step(0,impact)) + ripple;
                // Block and miss keep the seal up for the next beat. Only the
                // final returning spell carries its light back across the hall.
                float fade = _Flow.w < -1.5 ? 1 : 1 - smoothstep(.09,.46,impact-.12*r);
                half4 result = leaf(light,glass*.052*birth + .043*halo(r-.949,11)*birth);
                if (_Flow.w < -2.5 && impact >= 0)
                {
                    float split = abs(sector + .091*sin(r*35+angle) + .04*sin(72*r));
                    float fracture = halo(split,39) * smoothstep(.10,.37,r) * glass;
                    float restore = 1 - smoothstep(.12,.57,impact);
                    result.rgb *= lerp(half3(1,1,1),half3(.84,.22,.10),restore);
                    result.rgb += half3(1,.09,.011) * fracture * restore;
                }
                // A counter timed to the incoming shot sends a second white-gold
                // pressure ring back through the eight gates towards the source.
                float recoil = halo(r-(1.24-wave*.77),26) * step(0,impact) * step(0,_Flow.w);
                result.rgb += half3(.91,.65,.27) * recoil * (.45+.55*band);
                result.rgb += half3(1,.34,.12) * spark * flash;
                return result * fade;
            }
            ENDHLSL
        }
    }
}
