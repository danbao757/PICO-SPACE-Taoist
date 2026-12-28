Shader "Taoist/DragonSphere"
{
    Properties
    {
        _Pulse ("Seconds, shield mode, visibility, focus or impact", Vector) = (0,0,1,0)
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "Queue"="Transparent+35" "RenderType"="Transparent" }
        Pass
        {
            Cull Back ZWrite Off
            Blend One OneMinusSrcAlpha
            HLSLPROGRAM
            #pragma target 3.0
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_instancing
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
                float4 _Pulse;
            CBUFFER_END

            struct Attributes
            {
                float3 positionOS : POSITION;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };
            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float4 sphere : TEXCOORD0;
                UNITY_VERTEX_OUTPUT_STEREO
            };

            Varyings Vert(Attributes v)
            {
                Varyings o;
                UNITY_SETUP_INSTANCE_ID(v);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
                o.positionCS = TransformObjectToHClip(v.positionOS);
                // Work in sphere radii. Each eye sees the shell from a different angle.
                float3 eye = TransformWorldToObject(GetCameraPositionWS()) * 2;
                float invD = rsqrt(max(1.0001, dot(eye,eye)));
                float3 front = eye * invD;
                float3 right = abs(front.y) < .999 ? normalize(float3(-front.z,0,front.x)) : float3(1,0,0);
                float3 up = cross(right,front);
                float3 p = v.positionOS * 2;
                // The flattened guard faces local -Z. Lock the inlay to its shell
                // so both eyes see the same engraved marks with binocular depth.
                // Only the free-flying hostile orb faces the viewing ray.
                float3 sphere = _Pulse.y > .5 ? float3(p.xy,-p.z)
                                               : float3(dot(p,right),dot(p,up),dot(p,front));
                o.sphere = float4(sphere,invD);
                return o;
            }

            half Stroke(float distance, float width, float aa)
            {
                return 1 - smoothstep(width*.32, width + aa, abs(distance));
            }

            // Clockwise from Qian: Xun, Kan, Gen, Kun, Zhen, Li, Dui.
            // Read each trigram from the inner line outwards. Opposite
            // symbols complement each other, so four codes define the ring.
            half Trigram(float sector, float x, float y, float aa)
            {
                float index = frac(sector*.125)*8;
                float opposite = step(4,index);
                float k = index-4*opposite;
                float code = k < 2 ? 7-k : 2*k-2;
                code = lerp(code,7-code,opposite);
                float row = clamp(floor((y-.723)/.042),0,2);
                float bit = row < .5 ? .5 : (row < 1.5 ? .25 : .125);
                float broken = 1-step(.5,frac(code*bit));
                float end = max(x-.125,lerp(-.05,.025,broken)-x);
                float across = abs(y-.744-row*.042)-.0105;
                float bevel = max(max(end,across),end+across+.005);
                half face = 1-smoothstep(-aa,aa,bevel);
                return .78*face + .4*Stroke(bevel+.002,.002,aa) + .13*Stroke(max(0,bevel),.022,aa);
            }

            half Star(float2 p, float aa)
            {
                p = abs(p);
                float d = dot(p,p);
                half ray = Stroke(min(p.x,p.y),.002,aa)*(1-smoothstep(.003,.049,max(p.x,p.y)));
                return .75*ray + .72*saturate(1-d*6900) + .19*saturate(1-d*470);
            }

            half4 Engraving(float2 p, float r, half rim, float aa, half wake)
            {
                float t = _Pulse.x;
                half3 ice = half3(.28,.76,1);
                half3 cobalt = half3(.028,.29,.94);
                // Angular units are 45 degrees. The gold seal and inner lotus
                // counter-rotate, with one common angle for the entire ornament.
                float bearing = atan2(p.x,p.y)*(4*INV_PI);
                float turn = bearing-.248*t;
                float sector = floor(turn+.5);
                float a = abs(turn-sector);
                float angle = a*(PI*.25);
                float x = r*angle;
                float y = r*(1-.5*angle*angle);
                float gap = r*(.5-a)*(PI*.25);
                half glint = saturate(.5+.5*sin(1.570796*turn+1.83*t));
                glint *= glint;
                half3 gold = lerp(half3(.58,.224,.045),half3(1,.684,.228),glint);
                half band = smoothstep(.68,.734,r)*(1-smoothstep(.84,.901,r));
                // Enamel behind the eight gates keeps the bronze legible over fire.
                half3 rgb = half3(.003,.019,.072)*band + cobalt*(.075*Stroke(r-.895,.123,aa));
                half opacity = .33*band + .11*smoothstep(.835,.972,r);

                half bars = Trigram(sector,x,y,aa);
                float diamond = gap + .56*abs(r-.79);
                half jewel = Stroke(diamond-.043,.0036,aa);
                half clasp = Stroke(gap,.002,aa)*smoothstep(.04,.08,abs(r-.79))*
                             (1-smoothstep(.089,.105,abs(r-.79)));
                half spark = Star(float2(gap,r-.79),aa)*(.3+.62*glint+.42*wake);
                half gilding = bars + .74*jewel + .44*clasp;
                gilding += .55*Stroke(r-.707,.0036,aa) + .81*Stroke(r-.868,.0041,aa);
                rgb += gold*gilding*(.84+.44*wake) + half3(.91,.92,.82)*spark;
                opacity += .54*gilding + .24*spark;

                // Pairs of pointed leaves, separated by small suspended drops.
                // The negative space between strokes stays clear as the disc opens.
                float leaf = abs(frac(2*bearing+.68*t+.5)-.5)*2;
                float curve = leaf*(2-leaf);
                float vein = r-.554-.127*curve;
                half lotus = Stroke(vein,.003,aa)*.56 + Stroke(vein,.022,aa)*.085;
                lotus += Stroke(r-.597-.092*curve,.0023,aa)*.32;
                half drop = Stroke(.10*leaf+.64*abs(r-.632),.011,aa);
                rgb += ice*lotus + gold*(.62*drop);
                opacity += .18*lotus + .17*drop;

                // Chased silver lip, alternating lengths of ticks and travelling glints.
                float tick = abs(frac(12*turn+.5)-.5);
                float longTick = step(.25,abs(frac(6*turn)-.5));
                float cut = max(tick*.048-.0024,abs(r-.919)-(.008+.008*longTick));
                half ticks = (1-smoothstep(-aa,aa,cut))*saturate(.008/aa);
                half lip = .64*Stroke(r-.888,.003,aa) + .41*Stroke(r-.947,.002,aa)
                         + .94*Stroke(r-.968,.007,aa) + .24*Stroke(r-.965,.036,aa);
                half pin = Star(float2(x,r-.929),aa)*(.28+.7*glint);
                rgb += ice*(lip*(.52+.32*glint+.26*wake)+.74*pin)
                     + half3(.22,.51,.94)*(.54*ticks+.48*rim*rim);
                opacity += .27*lip+.16*ticks;
                return half4(rgb,opacity);
            }

            half4 Shield(float2 p, float r, half rim, float aa)
            {
                float h = saturate(_Pulse.w);
                half impact = step(0,_Pulse.w)*(1-smoothstep(.58,1,h));
                float wave = h*(1.99-.69*h)-r;
                half wake = impact*Stroke(wave-.04,.16,aa);
                half crest = impact*(Stroke(wave,.012,aa)+.41*Stroke(wave-.106,.006,aa));
                half3 rgb = half3(.028,.29,.94)*(.008 + .14*rim + .17*wake)
                          + half3(.28,.76,1)*(.66*crest);
                half4 lens = half4(rgb,.026+.28*rim+.076*wake+.19*crest);
                // Keep the dragon and fingers visible through the central lens.
                UNITY_BRANCH if (r >= .49) lens += Engraving(p,r,rim,aa,wake);
                lens.a = saturate(lens.a);
                return lens;
            }

            // Four neighbouring lattice samples in one vector. Only the small orb uses noise.
            float Noise(float2 p)
            {
                float2 cell = floor(p);
                float4 h = frac((cell.x + 113*cell.y + float4(0,1,113,114))*.1031);
                h *= h + 33.33;
                h = frac(2*h*h);
                float2 f = frac(p);
                f = f*f*(3-2*f);
                float2 v = lerp(h.xz,h.yw,f.x);
                return lerp(v.x,v.y,f.y)-.5;
            }

            half4 Orb(float2 p, float radius, half rim, float aa)
            {
                float age = _Pulse.x;
                half focus = saturate(_Pulse.w);
                float2 drift = float2(.46,-.75)*age;
                float grain = Noise(11*p + drift) + .38*Noise(31*p.yx - drift*2);
                // Turn successive layers of plasma at different speeds, keeping clear
                // glass between the moving violet core and the luminous outer rim.
                float s,c;
                sincos(1.63*age - 7.4*radius + .57*grain,s,c);
                float2 v = float2(c*p.x-s*p.y, s*p.x+c*p.y);
                float eddy = Noise(5.6*v + drift);
                float d = radius + .126*eddy + .064*grain + .044*v.x;
                half core = 1-smoothstep(.32,.68,d);
                half haze = 1-smoothstep(.45,.86,d);
                half flare = Stroke(d-.475,.14,aa);
                half filament = Stroke(v.y+.075*grain,.028,aa) * core;
                half tendril = Stroke(v.x+.16*eddy,.055,aa) * haze;
                half3 rgb = half3(.028,.003,.093)*core;
                rgb += half3(.31,.044,.86) * (.15*haze + .41*flare + .35*tendril);
                rgb += half3(.64,.32,1) * (filament*.87 + Stroke(d-.525,.016,aa)*.62);
                rgb += half3(.61,.15,1) * focus*(.16 + .55*core);
                // Two arcs of hot magenta curl beneath the violet surface.
                float inner = radius-.705+.133*v.x+.037*grain;
                half strands = Stroke(inner,.009,aa)*saturate(.6+v.y)
                             + Stroke(inner+.092,.006,aa)*saturate(.46-v.y);
                rgb += half3(.89,.17,.65)*strands*(.46+.33*focus);
                rgb += half3(.63,.44,1)*Star(v-float2(-.46,.57),aa)*.7;

                // Branches jump from the inner cloud to the shell, with a soft halo
                // so the bright strokes stay legible without a post-processing bloom.
                float2 crack = p + float2(.18*grain,.21*eddy+.09*grain);
                float arc = min(abs(crack.y-.58*crack.x),abs(crack.x+.29*crack.y-.13));
                half spark = smoothstep(.32,.6,radius) * saturate(.57 + grain + .68*focus);
                half bolt = Stroke(arc,.009,aa) * spark;
                rgb += half3(.29,.07,.96)*Stroke(arc,.064,aa)*spark;
                rgb += half3(.92,.76,1)*bolt;
                half glass = smoothstep(.53,.98,radius);
                half sheen = Stroke(dot(p,float2(.49,-.87))+.74,.046,aa)*glass;
                half glint = Stroke(length(p-float2(-.36,.71)),.079,aa);
                rgb += half3(.47,.37,1) * (rim + .68*sheen + .34*glass*glass);
                rgb += half3(.93,.9,1) * (.72*glint + rim*rim + .42*sheen);
                return half4(rgb, saturate(.085 + .81*core + .21*haze + .38*rim));
            }

            half4 Frag(Varyings i) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i);
                float3 n = normalize(i.sphere.xyz);
                float invD = i.sphere.w;
                // Closest approach of the eye ray to the orb centre. Perspective
                // correction keeps the impact ring circular even on a close shield.
                float invRay = rsqrt(max(.0001,1 + invD*invD - 2*invD*n.z));
                float2 p = n.xy*invRay;
                float r = length(p);
                float aa = clamp(fwidth(r),.001,.025);
                half rim = 1-saturate((n.z-invD)*invRay);
                rim *= rim;
                half4 color;
                UNITY_BRANCH if (_Pulse.y > .5)
                    color = Shield(p,r,rim,aa);
                else
                    color = Orb(p,r,rim,aa);
                return color*saturate(_Pulse.z);
            }
            ENDHLSL
        }
    }
}
