Shader "Taoist/ProfessorWard"
{
    Properties
    {
        _WardTime ("Age, inscription, impact", Vector) = (0,-1,-1,0)
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "Queue"="Transparent+30" "RenderType"="Transparent" }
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
                float4 _WardTime;
            CBUFFER_END

            struct Attributes
            {
                float3 positionOS : POSITION;
                float3 pane : TEXCOORD0; // original XY, distance to fracture
                float4 shard : TEXCOORD1; // pivot and two random phases
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };
            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 pane : TEXCOORD0;
                half4 motion : TEXCOORD1;
                UNITY_VERTEX_OUTPUT_STEREO
            };

            float2 Tilt(float2 p, float angle)
            {
                float s,c;
                sincos(angle,s,c);
                return float2(p.x*c-p.y*s, p.y*c+p.x*s);
            }

            Varyings Vert(Attributes v)
            {
                Varyings o;
                UNITY_SETUP_INSTANCE_ID(v);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
                float2 pivot = v.shard.xy;
                float2 seed = v.shard.zw;
                float strike = _WardTime.z;
                float delay = .07*(1-pivot.y) + .096*abs(pivot.x) + seed.y*.032;
                float flight = max(0, strike - delay - .080);
                float life = saturate(flight / (.31 + .18 * seed.x));
                float side = pivot.x >= 0 ? 1 : -1;
                float3 centre = float3(pivot * float2(.74,.885), .12-.18*dot(pivot,pivot));
                float3 local = v.positionOS - centre;
                float angle = (seed.y-.5) * 20 * flight;
                local.xz = Tilt(local.xz, angle);
                local.xy = Tilt(local.xy, side*flight*(2.6-6*seed.x));
                float3 pos = centre + local * (1-life*life);
                pos.x += side * flight * (1.15+1.75*seed.x);
                pos.y += flight * (.42+pivot.y*.78+seed.y-.55-2*flight);
                pos.z += flight * (1.15*seed.y-.58);
                // A travelling pressure wave flexes the dome under the seal.
                float pulse = _WardTime.y*3.2-length(v.pane.xy);
                pos.z += .023 * saturate(1-abs(pulse)*4) * step(0,_WardTime.y);
                o.positionCS = TransformObjectToHClip(pos);
                o.pane = v.pane;
                o.motion = half4(life, seed.x, sin(angle), smoothstep(.0,.08,strike-delay));
                return o;
            }

            // Fold the rosette into twelve lancets and their mirrored halves.
            // The curves remain smooth even at the seams between sectors.
            float2 Lancet(float2 p)
            {
                p = abs(p);
                p = float2(min(p.x,p.y),max(p.x,p.y));
                if (p.x > p.y * .267949)
                    p = float2(abs(.866025*p.x-.5*p.y), .5*p.x+.866025*p.y);
                return p;
            }

            half4 Frag(Varyings i) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i);
                float age = _WardTime.x;
                float charge = _WardTime.y;
                float strike = _WardTime.z;
                float2 p = i.pane.xy;
                float r = length(p);
                float aa = clamp(fwidth(r),.002,.018);
                half life = i.motion.x;
                half fade = (1-smoothstep(.32,1,life)) * (1-smoothstep(.72,.845,strike));
                float unfold = abs(p.x)*.41 + abs(p.y)*.09 + r*.075;
                float reveal = age-unfold;
                half visible = smoothstep(-.085,.025,reveal) * smoothstep(0,.09,age);
                half front = (1-smoothstep(.0,.08,abs(reveal))) * visible;
                half body = 1-smoothstep(.967,1.004,r);

                float2 a = Lancet(p);
                float2 b = float2(.258819*a.y-.965926*a.x, .965926*a.y+.258819*a.x);
                // Paired pointed arches with a rose between each pair of tips.
                float arch = length(float2(a.x+.178,a.y-.647))-.329;
                float rose = length(b-float2(0,.829));
                float oculus = length(a-float2(0,.803));
                float jewel = abs(b.x) + .64 * abs(b.y-.831);
                float major = min(abs(arch), min(abs(rose-.106),abs(r-.977)));
                float fine = min(abs(arch+.022),min(abs(rose-.086),abs(oculus-.055)));
                fine = min(fine,min(abs(jewel-.043),abs(r-.949)));
                half lead = 1-smoothstep(.001,.004+aa,major);
                half engraving = 1-smoothstep(.0001,.0019+aa,fine);

                // Refracted stripes of the hall's clerestory windows. Both
                // their light and the silver tracery follow the curved pane.
                float sway = sin(8*p.y - age*1.15 + sin(p.x*9 + age));
                float light = 4.3 * p.x - p.y * .88 + 2.5*r*r + .19*sway - .53*age;
                half shine = saturate(.5+.5*cos(light));
                shine *= shine;
                shine *= shine;
                half caustic = saturate(.5+.5*sin(53*r + 5*sway - 2*age));
                half glint = saturate(.5+.5*sin(7*p.y+4*p.x+age*2.4+sway));
                glint *= glint;
                half edge = smoothstep(.47,1,r);
                half bloom = 1-smoothstep(.0,.102,abs(r-.976));
                half seam = 1-smoothstep(.0,.038,major);
                half star = saturate(1 - 92*abs(b.x*(b.y-.83)) - 7*rose);
                star *= star;
                half localLight = (.30 + .35*glint + .64*shine + .35*front);
                half filigree = (lead*.69 + engraving*.34) * localLight;
                half3 blue = half3(.026,.31,.84);
                half3 silver = half3(.58,.86,1);
                half opacity = body * (.14 + .21*edge + .10*shine + .10*saturate(-arch*15));
                half3 rgb = half3(.012,.093,.28) * opacity;
                rgb += blue * (.086*bloom + .060*seam*localLight + .07*edge*caustic*body);
                rgb += half3(.27,.54,.77) * body * shine * (.033+.074*edge);
                rgb += silver * (filigree + .55*star*(glint+.08));
                rgb += half3(.23,.55,1) * front * (.29+seam*.34) * body;

                // When the paper attaches, a gold reflection ripples out,
                // followed by a cold, top-down fracture along the stress line.
                float wave = abs(3.2*charge-r);
                half touch = (1-smoothstep(.0,.125,wave)) * step(0,charge);
                half seal = (1-smoothstep(.0,.42,r)) * smoothstep(-.03,.08,charge);
                rgb += half3(1,.53,.14) * (.20*touch+.18*seal) * body;
                float fracture = strike - .07*(1-p.y) - .096*abs(p.x);
                half crack = smoothstep(-.006,.026,fracture) * step(0,strike);
                half vein = 1-smoothstep(.0004,.003+aa,i.pane.z);
                half halo = 1-smoothstep(.0,.037,i.pane.z);
                half release = i.motion.w;
                // Amber reflected from the seal returns from the rim and contracts
                // along the impending stress line before the cold crack opens.
                half rebound = (1-smoothstep(.0,.067,abs(1.72-2.05*charge-r)))
                    * step(.34,charge) * (1-step(0,strike));
                rgb += half3(.46,.22,.055)*rebound*body;
                half edgeSpark = (1-smoothstep(.0,.012+aa,i.pane.z)) * release
                    * saturate(.58+.42*i.motion.z) * (1-smoothstep(.04,.6,life));
                half flare = release * (1-smoothstep(.015,.105,fracture));
                half gleam = abs(i.motion.z);
                half3 prism = lerp(half3(.23,.58,1),half3(.82,.68,1),i.motion.y);
                rgb += body * edgeSpark * prism * .72;
                rgb += body * prism * (crack*(vein*(.3+.6*flare)+halo*.21)
                        + flare*.15 + release*(.055+.23*gleam*gleam));
                opacity += body * release * .18;
                return half4(rgb, opacity) * (visible*fade);
            }
            ENDHLSL
        }
    }
}
