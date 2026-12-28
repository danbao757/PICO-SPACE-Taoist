Shader "Taoist/CloudPass"
{
    Properties
    {
        [MainTexture] _BaseMap ("Ring", 2D) = "black" {}
        _Sunset ("Dusk", 2D) = "gray" {}
        _Weather ("Weather", 2D) = "gray" {}
        _FlightPath ("Course", Vector) = (0,0,0,0)
        _Effect ("Flight", Vector) = (0,0,0,0)
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Opaque" "Queue"="Background" }
        Pass
        {
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_instancing
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            TEXTURE2D(_BaseMap); SAMPLER(sampler_BaseMap);
            TEXTURE2D(_Sunset); SAMPLER(sampler_Sunset);
            TEXTURE2D(_Weather); SAMPLER(sampler_Weather);
            CBUFFER_START(UnityPerMaterial)
                float4 _FlightPath;
                float4 _Effect;
            CBUFFER_END
            struct Input { float3 pos : POSITION; float2 uv : TEXCOORD0; UNITY_VERTEX_INPUT_INSTANCE_ID };
            struct Varyings { float4 pos : SV_POSITION; float2 uv : TEXCOORD0; float3 ray : TEXCOORD1; UNITY_VERTEX_OUTPUT_STEREO };
            Varyings Vert(Input v)
            {
                Varyings o;
                UNITY_SETUP_INSTANCE_ID(v);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
                o.pos = TransformObjectToHClip(v.pos);
                o.uv = v.uv;
                o.ray = TransformObjectToWorldDir(v.pos);
                return o;
            }
            half3 Weather(float2 p)
            {
                return SAMPLE_TEXTURE2D(_Weather,sampler_Weather,p).rgb;
            }
            // Different projection depths give the cloud banks parallax. Red carries
            // altitude, green/blue the slope facing the western light.
            half3 CloudField(float3 ray, half3 haze, half sun)
            {
                float2 ground = float2(_FlightPath.x,_FlightPath.z);
                float2 slope = ray.xz / max(.035,-ray.y);
                float h = 5.5+_FlightPath.y;
                float2 p = (ground+slope*h)*.009;
                half3 n = Weather(p);
                half3 detail = Weather(2.71*p+n.r*.12);
                half3 lower = Weather((ground+slope*(h+5))*.0063+float2(.6,.32));
                half3 wisps = Weather((ground+slope*(h-1.7))*.014+float2(.39,.83));
                half density = n.r*.64h+detail.r*.27h+wisps.r*.15h;
                half slopeLight = dot((n.gb + .61h*detail.gb)-.805h,half2(.56h,-.78h));
                half facing = saturate(.46h + slopeLight*.62h + (density-.47h)*1.4h);
                half3 dark = lerp(half3(.075,.069,.148),half3(.46,.236,.246),lower.r);
                half3 lit = lerp(half3(.54,.235,.259),half3(1.38,.854,.487),facing);
                half3 c = lerp(dark,lit,smoothstep(.26,.70,density));
                c += half3(.31,.15,.071)*smoothstep(.43,.79,wisps.r);
                c += sun*half3(.73,.37,.094);
                return lerp(haze,c,smoothstep(.024,.31,-ray.y));
            }
            half4 Frag(Varyings i) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i);
                float3 ray = normalize(i.ray);
                float3 light = normalize(float3(-.45,.15,1));
                float sunDist = max(0,1-dot(ray,light));
                half glow = exp2(-sunDist*10);
                half3 haze = lerp(half3(.69,.331,.31),half3(1.24,.68,.327),glow);
                float2 skyUV = float2(i.uv.x,.614+max(0,i.uv.y-.5)*.746);
                half3 high = SAMPLE_TEXTURE2D(_Sunset,sampler_Sunset,skyUV).rgb;
                half blue = smoothstep(.06,.77,ray.y);
                half3 clouds = high*lerp(half3(1.36,1.07,1.14),half3(1.15,1.20,1.49),blue);
                half3 sk = lerp(haze,clouds+half3(.042,.026,.046),smoothstep(-.015,.24,ray.y));
                sk += half3(.38,.20,.086)*glow + half3(1,.71,.29)*exp2(-sunDist*128);
                sk += half3(1,.91,.63)*(1-smoothstep(.00052,.00065,sunDist));
                UNITY_BRANCH if (ray.y < -.02) sk = CloudField(ray,haze,glow);
                sk += half3(.063,.045,.026)*(_Effect.y+_Effect.z);
                // The aperture opens through the filmed hoop and closes onto its
                // exact matching frame. Outside this transition no film tap is needed.
                UNITY_BRANCH if (_FlightPath.w < .9999)
                {
                    half3 film = SAMPLE_TEXTURE2D_LOD(_BaseMap,sampler_BaseMap,i.uv,0).rgb;
                    float2 center = lerp(float2(.50,.614),float2(.50,.50),_FlightPath.w);
                    float d = length((i.uv-center)*float2(.95,1));
                    float rim = d-lerp(-.05,.77,_FlightPath.w);
                    sk = lerp(sk,film,smoothstep(-.036,.036,rim));
                    sk += half3(1,.51,.115)*exp2(-abs(rim)*79)*1.55h;
                }
                return half4(sk,1);
            }
            ENDHLSL
        }
    }
}
