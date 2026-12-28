Shader "Taoist/DragonRift"
{
    Properties
    {
        [MainTexture] _MainTex ("Dragon film", 2D) = "black" {}
        _Plate ("Empty cavern", 2D) = "black" {}
        _Move ("Yaw, elevation, impact, film seconds", Vector) = (0,0,0,0)
        _Hit ("Target UV, slipstream, exposed core", Vector) = (0.5,0.5,0,0)
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Opaque" }
        Pass
        {
            HLSLPROGRAM
            #pragma target 3.0
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_instancing
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            TEXTURE2D(_MainTex); SAMPLER(sampler_MainTex);
            TEXTURE2D(_Plate); SAMPLER(sampler_Plate);
            CBUFFER_START(UnityPerMaterial)
                float4 _Move;
                float4 _Hit;
            CBUFFER_END

            struct Attributes
            {
                float3 positionOS : POSITION;
                float2 uv : TEXCOORD0;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };
            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float4 uv : TEXCOORD0;
                UNITY_VERTEX_OUTPUT_STEREO
            };

            Varyings Vert(Attributes v)
            {
                Varyings o;
                UNITY_SETUP_INSTANCE_ID(v);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
                o.positionCS = TransformObjectToHClip(v.positionOS);
                // Inverse yaw and pitch in dome space. Ease out at the cropped
                // wingtips so no texels wrap around from the other side of VR180.
                float edge = smoothstep(0,.23,min(v.uv.x,1-v.uv.x));
                float3 ray = normalize(v.positionOS);
                float2 s,c;
                sincos(PI * _Move.xy * edge, s, c);
                ray.xz = float2(dot(ray.xz,float2(c.x,-s.x)), dot(ray.xz,float2(s.x,c.x)));
                ray.yz = float2(dot(ray.yz,float2(c.y,-s.y)), dot(ray.yz,float2(s.y,c.y)));
                float2 source = .5 + float2(atan2(ray.x,max(ray.z,.00001)), asin(clamp(ray.y,-1,1))) * INV_PI;
                o.uv = float4(v.uv,source);
                return o;
            }

            // The cavern fog is cyan, the scales absorb green and the membranes
            // transmit red. Use the local empty-plate exposure to key both the
            // backlit horns and the near-black outer wings in linear colour.
            half Matte(float2 uv, half3 take, half3 clean)
            {
                float x = abs(uv.x-.5);
                float y = 1-uv.y;
                half3 levels = sqrt(max(half3(take.rg,clean.g),0));
                half threshold = clamp(levels.b*.61h,.079h,.43h);
                threshold = min(threshold, levels.b*.86h+.006h);
                half scales = 1-smoothstep(threshold*.84h,threshold*1.12h,levels.g);
                half ember = smoothstep(.002h,.024h,levels.r-levels.g);
                half fire = smoothstep(.52h,.88h,take.r);

                // The wings sweep past the horizon at landing and again just
                // before the dragon rears. Constrain the key below that line to
                // the forefeet, leaving the floor and its hot fissures in place.
                float lowWing = max(1-smoothstep(2.55,3.2,_Move.w),
                    smoothstep(11.7,12.14,_Move.w)*(1-smoothstep(12.46,13.5,_Move.w)));
                float wing = 1-smoothstep(.46+.104*lowWing,.54+.066*lowWing,y);
                float torso = (1-smoothstep(.125,.185,x))*(1-smoothstep(.58,.625,y));
                float down = 1-smoothstep(11.97,12.83,_Move.w);
                float footAxis = lerp(.065,.111,down);
                float feet = (1-smoothstep(.048,.087,abs(x-footAxis))) *
                             (1-smoothstep(.623+.047*down,.65+.056*down,y));
                float landing = (1-smoothstep(.034,.064,x))*(1-smoothstep(.683,.709,y)) *
                                (1-smoothstep(2.68,3.26,_Move.w));
                half bounds = smoothstep(.025,.066,y)*max(max(wing,torso),max(feet,landing));
                return bounds * max(scales,max(ember,fire));
            }

            half4 Frag(Varyings i) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i);
                float2 uv = i.uv.xy;
                half3 film = SAMPLE_TEXTURE2D(_MainTex,sampler_MainTex,uv).rgb;
                half3 color = film;
                float motion = dot(_Move.xy,_Move.xy);
                UNITY_BRANCH if (motion > 0 && uv.y > .25 && uv.y < .998)
                {
                    float2 src = i.uv.zw;
                    half3 plate = SAMPLE_TEXTURE2D_LOD(_Plate,sampler_Plate,uv,0).rgb;
                    half3 moving = SAMPLE_TEXTURE2D_LOD(_MainTex,sampler_MainTex,src,0).rgb;
                    half3 reference = SAMPLE_TEXTURE2D_LOD(_Plate,sampler_Plate,src,0).rgb;
                    half oldBody = Matte(uv,film,plate);
                    half body = Matte(src,moving,reference);
                    // Reconstruct the hidden space at the original bearing first.
                    // Use a wider removal matte than the moving silhouette to
                    // catch the compressed fringe along the spine and horns.
                    half erase = smoothstep(.005,.41,oldBody);
                    erase = max(erase,smoothstep(.025,.106,plate.g-film.g));
                    float floorMask = 1-smoothstep(.33,.495,uv.y);
                    float heat = smoothstep(4.25,4.66,_Move.w)*(1-smoothstep(7.1,8.56,_Move.w));
                    half3 cave = plate * lerp(half3(1,1,1),half3(.9,.58,.57),floorMask);
                    cave += half3(.014,.003,.001)*heat*floorMask;
                    half3 base = lerp(film,cave,erase);
                    float2 d = (uv-float2(.5+_Move.x,.36+_Move.y))*float2(5.3,15);
                    half shadow = saturate(1-dot(d,d));
                    base *= 1-.51h*shadow*shadow;
                    float2 trail = (uv-_Hit.xy)*float2(4.5,11);
                    half glow = saturate(1-dot(trail,trail));
                    base += half3(.025,.008,.075)*glow*glow*_Hit.z;
                    // A sub-pixel blend removes a hard cut on entry and exit.
                    color = lerp(film,lerp(base,moving,body),smoothstep(0,.000001,motion));
                }
                UNITY_BRANCH if (_Move.z > 0 || _Hit.w > 0)
                {
                    float2 delta = uv-_Hit.xy;
                    delta.x *= max(.35,cos((_Hit.y-.5)*PI));
                    float dist = dot(delta,delta);
                    half3 impact = half3(.36,.23,.86)*exp2(-156*dist)
                                 + half3(.9,.82,.6)*exp2(-1380*dist);
                    half pulse = .82+.18*sin(_Move.w*11);
                    half3 fire = half3(.20,.044,.003)*pulse*exp2(-650*dist);
                    color += (1-saturate(color)) * (impact*_Move.z + fire*_Hit.w);
                }
                return half4(color,1);
            }
            ENDHLSL
        }
    }
}
