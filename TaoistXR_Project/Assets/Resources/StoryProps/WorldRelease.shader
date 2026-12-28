Shader "Taoist/WorldRelease"
{
    Properties
    {
        [MainTexture] _BaseMap ("Final frame", 2D) = "white" {}
        [MainColor] _BaseColor ("Tint", Color) = (1,1,1,1)
        _Release ("Return to reality", Range(0,1)) = 0
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "Queue"="Transparent-100" "RenderType"="Transparent" }
        Pass
        {
            ZWrite Off
            // Preserve projection-layer coverage for the headset compositor.
            Blend SrcAlpha OneMinusSrcAlpha, One OneMinusSrcAlpha
            HLSLPROGRAM
            #pragma target 3.0
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_instancing
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            TEXTURE2D(_BaseMap); SAMPLER(sampler_BaseMap);
            CBUFFER_START(UnityPerMaterial)
                half4 _BaseColor;
                float _Release;
            CBUFFER_END
            struct Attributes
            {
                float3 vertex : POSITION;
                float2 uv : TEXCOORD0;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };
            struct Varyings
            {
                float4 clip : SV_POSITION;
                float2 uv : TEXCOORD0;
                float3 ray : TEXCOORD1;
                UNITY_VERTEX_OUTPUT_STEREO
            };
            Varyings Vert(Attributes i)
            {
                Varyings o;
                UNITY_SETUP_INSTANCE_ID(i);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
                o.clip = TransformObjectToHClip(i.vertex);
                o.uv = i.uv;
                o.ray = i.vertex;
                return o;
            }
            float Hash(float2 p)
            {
                float3 q = frac(p.xyx * float3(.1031, .1030, .0973));
                q += dot(q, q.yzx + 33.33);
                return frac((q.x + q.y) * q.z);
            }
            float Noise(float2 p)
            {
                float2 a = floor(p), b = frac(p);
                b = b*b*(3.0-2.0*b);
                return lerp(lerp(Hash(a), Hash(a+float2(1,0)), b.x),
                            lerp(Hash(a+float2(0,1)), Hash(a+1), b.x), b.y);
            }
            half4 Frag(Varyings i) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i);
                half3 scene = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, i.uv).rgb * _BaseColor.rgb;
                // One continuous field across both hemispheres and both eyes.
                // The edges and sky clear first, leaving the class in view longest.
                float3 d = normalize(i.ray);
                // Stereographic coordinates avoid streaks at the edges of the view.
                float2 p = 1.55 * d.xy / (1.0 + abs(d.z));
                float waves = .56*Noise(p*4.7) + .29*Noise(p.yx*13.1+17) + .15*Noise(p*39.0);
                float field = saturate(.08 + .68*d.z - .18*d.y + .42*(waves-.5));
                float edge = field - lerp(-.24,1.26,_Release);
                float alpha = smoothstep(-.25,.23,edge);
                float glow = 1.0-smoothstep(.0,.05,abs(edge));
                float2 drift = p*57.0 - float2(1.1,5.2)*_Release;
                float2 delta = frac(drift)-.5;
                float fleck = (1.0-smoothstep(.0,.014,dot(delta,delta))) * step(.70, Hash(floor(drift)));
                fleck *= (1.0-smoothstep(.02,.20,abs(edge+.04)));
                scene += half3(1,.50,.11) * (.16*glow + 1.1*fleck);
                return half4(scene, max(alpha, fleck*.84));
            }
            ENDHLSL
        }
    }
}
