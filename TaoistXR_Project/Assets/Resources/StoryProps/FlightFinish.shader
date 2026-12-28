Shader "Taoist/FlightFinish"
{
    Properties
    {
        [MainTexture] _BaseMap ("Model atlas", 2D) = "white" {}
        _Tail ("E06-E08 final frame", 2D) = "black" {}
        _PrizeFrame ("E19-E21 final frame", 2D) = "black" {}
        _ReturnFrame ("F01 opening frame", 2D) = "black" {}
        _Contact ("Near the lining (-1 outside F01)", Float) = -1
        _Handoff ("Filmed prize", Range(0,1)) = 0
        [HideInInspector] _DstBlend ("Destination blend", Float) = 0
        _Part ("Lid, tray, orb or sword", Float) = 0
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Opaque" }
        Pass
        {
            Blend One [_DstBlend]
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_instancing
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            TEXTURE2D(_BaseMap); SAMPLER(sampler_BaseMap);
            TEXTURE2D(_Tail); SAMPLER(sampler_Tail);
            TEXTURE2D(_PrizeFrame); SAMPLER(sampler_PrizeFrame);
            TEXTURE2D(_ReturnFrame); SAMPLER(sampler_ReturnFrame);
            CBUFFER_START(UnityPerMaterial)
                float _Part, _Contact, _Handoff;
            CBUFFER_END
            struct Attributes
            {
                float3 pos : POSITION;
                float3 normal : NORMAL;
                float2 uv : TEXCOORD0;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };
            struct Varyings
            {
                float4 clipPos : SV_POSITION;
                float3 pos : TEXCOORD0;
                float2 uv : TEXCOORD1;
                float3 normalWS : TEXCOORD2;
                float3 world : TEXCOORD3;
                UNITY_VERTEX_OUTPUT_STEREO
            };
            Varyings Vert(Attributes i)
            {
                Varyings o;
                UNITY_SETUP_INSTANCE_ID(i);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
                o.world = TransformObjectToWorld(i.pos);
                o.clipPos = TransformWorldToHClip(o.world);
                o.normalWS = TransformObjectToWorldNormal(i.normal);
                o.pos = i.pos;
                o.uv = i.uv;
                return o;
            }

            // All coordinates measured on the original square VR180 take, before
            // the dome projection. Sample the same sRGB texture as the backdrop.
            half3 Film(float2 pixel)
            {
                return SAMPLE_TEXTURE2D(_Tail, sampler_Tail, pixel * float2(1,-1)/1440 + float2(0,1)).rgb;
            }

            half3 Walnut(float3 p, float3 n, half sheen)
            {
                // Perspective-correct the tilted box and keep both gloves outside
                // the source patch. The upper highlight is part of the actual shot.
                float u = saturate(.5 + p.x/.23);
                float v = saturate(.5 - p.y/.16);
                float2 panel = float2(715 + 79*u + 2*v, 799.8 - 3.6*u + 47*v);
                float2 front = float2(720 + 75*u, 854 - 3.6*u + 18*saturate(p.z/.051));
                float side = saturate((max(abs(p.x)/.115, abs(p.y)/.08) - .93)*16);
                half3 wood = Film(_Part < .5 ? panel : lerp(panel, front, side));
                float band = smoothstep(.104,.112,abs(p.x)) + smoothstep(.069,.077,abs(p.y));
                half edge = saturate(band);
                half shade = .92 + .20*saturate(n.y) + .20*saturate(-n.x);
                if (_Part > .5)
                {
                    // The take doesn't show the inside of the lower tray. Reuse
                    // its walnut, darkening the well and contact recess toward the centre.
                    float inset = max(abs(p.x)/.098, abs(p.y)/.061);
                    shade *= lerp(.52, 1, smoothstep(.32,.98,inset));
                    shade *= lerp(.46, 1, smoothstep(.022,.046,length(p.xy)));
                }
                return wood * shade + half3(1,.72,.51) * sheen * (.008 + edge*.12);
            }

            half3 Prize(float3 p, float3 n, half3 atlas, half sheen)
            {
                // The gold body samples the spherical highlight field in world
                // space. It stays lit from the left as the mesh rotates in hand.
                float x = abs(p.x);
                float t = saturate((x-.247)/.314);
                float2 sphere = float2(743,745) + n.xy * float2(24.7,-24.7);
                // Follow the centreline of a single filmed silver vane, avoiding
                // gaps between feathers. Retain the per-feather seams of the GLB.
                float2 wing = float2(779 + t*38, 740 - 19*t - 2*t*t);
                half silver = smoothstep(.238,.258,x);
                half3 sampleColor = Film(x > .248 ? wing : sphere);
                half3 body = sampleColor * (.68 + .39*atlas.r);
                half3 vane = lerp(sampleColor,atlas * half3(.99,.90,.84),.38);
                half side = .76 + .24 * saturate(n.y - n.x*.55 + .38);
                return lerp(body,vane*side,silver) + half3(1,.84,.60)*sheen*.16;
            }

            half3 Blade(float3 p, float3 n, half3 atlas, half sheen)
            {
                // Unbend the equirectangular blade on the GLB's local +Y axis.
                // A quadratic through the engraved groove keeps both cutting
                // edges silver without sampling the grass or the broom below.
                float along = saturate((1.2-p.y)/.80);
                float x = 210 + along * 770;
                float dx = x-700;
                float centre = 1267 - .000294*dx*dx;
                float across = clamp(p.x/.037, -1, 1);
                float width = lerp(10,15,smoothstep(0,.17,along));
                float2 steel = float2(x, centre + across * width);
                // The leather wrap curves toward the brass pommel.
                float grip = saturate((.31-p.y)/.24);
                float2 leather = float2(1120+131*grip,1213-43*grip + clamp(p.x*245,-6,6));
                float2 guard = float2(1055+p.x*250,1227+p.x*148);
                float2 metal = p.y > .38 ? steel : (p.y > .295 || p.y < .065 ? guard : leather);
                half3 filmed = Film(metal);
                half3 base = lerp(atlas, filmed, p.y > .38 ? .73 : .32);
                half daylight = .71 + .31*saturate(n.y) + .17*saturate(-n.x);
                return base * daylight + half3(1,.79,.61)*sheen*.31;
            }

            half3 HingedGold(float3 n, float3 eye, half sheen)
            {
                // Sample the sunset reflected in the filmed sphere, inside
                // the silhouette. The star, seam and wing pivots are mesh detail.
                float3 right = SafeNormalize(cross(eye, float3(0,1,0)));
                float3 up = cross(right,eye);
                float2 normal = float2(dot(n,right),dot(n,up));
                float2 uv = (float2(742,814) + normal*36.8)/1440;
                // Average across the photographed seam to keep just the one
                // physical engraving, even when the player turns the ball.
                float y = uv.y*1440;
                half3 metal;
                if (y > 811 && y < 821)
                {
                    half3 lower = SAMPLE_TEXTURE2D_LOD(_PrizeFrame,sampler_PrizeFrame,float2(uv.x,811.0/1440),0).rgb;
                    half3 upper = SAMPLE_TEXTURE2D_LOD(_PrizeFrame,sampler_PrizeFrame,float2(uv.x,821.0/1440),0).rgb;
                    metal = lerp(lower,upper,(y-811)*.1);
                }
                else metal = SAMPLE_TEXTURE2D_LOD(_PrizeFrame,sampler_PrizeFrame,uv,0).rgb;
                half rim = 1-saturate(dot(n,eye));
                return metal + half3(1,.69,.28)*(.085h*sheen+.09h*rim*rim);
            }

            half3 HingedSilver(float3 p, float3 n, half sheen, float across)
            {
                half t = saturate(abs(p.x)/.041);
                half shine = 1-smoothstep(0,.34,abs(t-.47+.24*n.x));
                half3 metal = lerp(half3(.33,.246,.21),half3(.92,.855,.803),shine);
                half rim = smoothstep(.69,.94,abs(2*across-1));
                return metal * (.67+.47*saturate(n.y-.4*n.x+.4)) + half3(1,.91,.79)*(sheen*.39+rim*.43);
            }

            half4 Frag(Varyings i) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i);
                float3 n = SafeNormalize(i.normalWS);
                float3 eye = GetWorldSpaceNormalizeViewDir(i.world);
                float3 sunset = normalize(float3(-.83,.47,.24));
                half sheen = pow(saturate(dot(n,SafeNormalize(eye+sunset))),30);
                if (_Part < 1.5) return half4(Walnut(i.pos,n,sheen),1);
                half3 atlas = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, i.uv).rgb;
                if (_Part < 2.5) return half4(Prize(i.pos,n,atlas,sheen),1);
                if (_Part < 3.5) return half4(Blade(i.pos,n,atlas,sheen),1);
                half3 colour = _Part >= 4.5 && _Part < 5.5 ? HingedSilver(i.pos,n,sheen,i.uv.y) : HingedGold(n,eye,sheen);
                if (_Contact < 0) return half4(colour,1);
                // Ease the hard raster edge against the softer VR180 plate.
                half facing = saturate(dot(n,eye));
                half opacity = 1 - _Handoff;
                if (_Part < 4.5)
                {
                    // F01 has a darker underside and two strong gold highlights.
                    // Sample in the tangent frame of the seated sphere.
                    float2 normal = float2(dot(n,float3(.997,0,-.080)), dot(n,float3(.021,.964,.266)));
                    float2 pixel = float2(756.6,843.7) + normal * float2(13,-13);
                    half3 gold = SAMPLE_TEXTURE2D(_ReturnFrame,sampler_ReturnFrame,float2(pixel.x,1440-pixel.y)/1440).rgb;
                    colour = lerp(colour,gold,lerp(.28,.92,_Contact));
                    opacity *= lerp(.38,1,smoothstep(0,.37,facing));
                }
                else
                {
                    colour *= half3(1,.94,.88) * (.68+.32*saturate(.45+n.y-.35*n.x)) * (1-.76*_Contact);
                    opacity *= lerp(.65,1,smoothstep(0,.33,facing));
                }
                return half4(colour*opacity,opacity);
            }
            ENDHLSL
        }
    }
}
