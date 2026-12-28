Shader "Taoist/FlightSpire"
{
    Properties { [HideInInspector] _Visibility ("Course visibility", Range(0,1)) = 1 }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "Queue"="Geometry+40" "RenderType"="Opaque" }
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

            CBUFFER_START(UnityPerMaterial)
                float _Visibility;
            CBUFFER_END
            struct Attributes
            {
                float3 positionOS : POSITION;
                float3 normalOS : NORMAL;
                float4 tile : TEXCOORD0;
                float2 grid : TEXCOORD1;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };
            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float4 tile : TEXCOORD0;
                float2 grid : TEXCOORD1;
                half4 sun : TEXCOORD2;
                half4 mist : TEXCOORD3;
                UNITY_VERTEX_OUTPUT_STEREO
            };

            Varyings Vert(Attributes v)
            {
                Varyings o;
                UNITY_SETUP_INSTANCE_ID(v);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
                float3 p = v.positionOS;
                if (v.tile.z > 3.5)
                {
                    float wave = p.z * .81 + v.grid.x * 6.3 - _Time.y * 7;
                    p.z += sin(wave) * v.grid.x * .36;
                    p.y += sin(wave * 1.31) * v.grid.x * .1;
                }
                float3 view = GetCameraPositionWS();
                float3 ray = TransformObjectToWorld(p) - view;
                float dist = length(ray);
                // Preserve the physical stereo projection and perspective UVs.
                // Only clip depth is compressed to fit inside the 35 m dome.
                float k = 1 + max(0, dist - 10) / 28;
                o.positionCS = TransformWorldToHClip(view + ray / k) * k;
                o.tile = v.tile;
                o.grid = v.grid;

                half3 n = v.normalOS;
                half sun = saturate(dot(n, half3(-.756,.354,.55)));
                half sky = saturate(.5h + n.y * .5h);
                half edge = 1 - saturate(abs(dot(n, ray / max(dist, .1))));
                o.sun = half4(sun, sky, edge * edge * sun, saturate(-ray.x / max(dist, .1)));
                half haze = smoothstep(5, 185, dist);
                // The cloud bank is at course height -5.5 m even as the rider climbs.
                // Interpolate height before evaluating mist on the long tower shafts.
                half altitude = p.y + 1.24 * sin(p.x * .11 + p.z * .075);
                o.mist = half4(haze, altitude, smoothstep(140,285,dist), 0);
                return o;
            }

            half BlockNoise(float2 p)
            {
                float3 t = frac(p.xyx * float3(.0917,.0791,.137));
                t += dot(t, t.yzx + 19.19);
                return frac((t.x + t.y) * t.z);
            }

            // A staggered bond in real metres. At distance the mortar converges
            // to the stone tone before individual joints become subpixel streaks.
            half Masonry(float2 uv, float2 dd)
            {
                uv.x += floor(uv.y) * .5;
                float2 edge = min(frac(uv), 1 - frac(uv));
                float2 grout = smoothstep(.016 - dd, .038 + dd, edge);
                half relief = grout.x * grout.y;
                half pattern = (.81h + .33h * BlockNoise(floor(uv))) * (.67h + .33h * relief);
                return lerp(pattern, .97h, smoothstep(.18,.85,max(dd.x,dd.y)));
            }

            // Recessed pointed arches with a central mullion and tracery.
            half3 Lancet(float2 grid, float aa, float seed, half3 stone)
            {
                float2 p = frac(grid) - .5;
                p.x = abs(p.x);
                float arch = min(min(.23 - p.x, p.y + .334), .382 - p.y - p.x * (.51 + 1.8 * p.x));
                float mask = smoothstep(-aa, aa, arch);
                half frame = smoothstep(-.060-aa, -.060+aa, arch) - mask;
                half lit = BlockNoise(floor(grid) + floor(seed * 48));
                half3 glow = lerp(half3(.018,.026,.052), half3(1.45,.55,.095),
                                  smoothstep(.21,.36,lit) * (.31h + .69h * lit));
                float split = min(p.x - .014, abs(p.y - .076) - .012);
                half panes = smoothstep(-aa,aa,split);
                half3 glass = lerp(stone * .36h, glow, panes);
                half3 detailed = lerp(stone * (1 + .58h * frame), glass, mask);
                detailed += glow * (.078h * saturate(1.0 - 6.4 * abs(arch)));
                return lerp(detailed, stone, smoothstep(.08,.35,aa));
            }

            half4 Frag(Varyings i) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i);
                float kind = i.tile.z;
                float2 tile = i.tile.xy * float2(1.37,2.69);
                float2 dd = fwidth(tile) * .5;
                float2 footprint = fwidth(i.grid);
                float aa = max(.001, .48 * max(footprint.x,footprint.y));
                half sun = i.sun.x;
                half3 daylight = half3(.03,.049,.081) * (.42h + i.sun.y);
                half3 amber = half3(.30,.135,.059) * sun;
                half3 color;
                UNITY_BRANCH if (kind < 1.5)
                {
                    color = (daylight + amber) * Masonry(tile,dd);
                    if (kind > .5) color = Lancet(i.grid,aa,i.tile.w,color);
                }
                else if (kind < 2.5)
                {
                    half ribs = 1 - smoothstep(.004-aa, .021+aa, abs(frac(i.grid.x + .5) - .5));
                    color = (daylight * half3(.47,.60,.74) + amber * .55h) * Masonry(tile * 1.82, dd * 1.82);
                    color += ribs * half3(.13,.062,.021) * (.46h + sun);
                }
                else if (kind < 3.5)
                {
                    color = half3(.27,.103,.018) + half3(.92,.48,.118) * sun;
                }
                else
                {
                    half hem = smoothstep(.39,.46,abs(i.grid.y-.5));
                    color = lerp(half3(.28,.016,.031), half3(.84,.36,.073), hem) *
                        (.79h + .22h * sin(7 * i.grid.x - _Time.y * 7));
                }
                color += half3(.48,.225,.082) * i.sun.z;
                half3 distanceTint = lerp(half3(.31,.216,.31),half3(.73,.375,.238),i.sun.w);
                color = lerp(color, distanceTint, .88h * i.mist.x);
                color = lerp(color, half3(.68,.396,.351), .88h * (1 - smoothstep(-6.8, -.55, i.mist.y)));
                half alpha = _Visibility * (1 - i.mist.z) * smoothstep(-7.4,-4.1,i.mist.y);
                return half4(color,alpha);
            }
            ENDHLSL
        }
    }
}
