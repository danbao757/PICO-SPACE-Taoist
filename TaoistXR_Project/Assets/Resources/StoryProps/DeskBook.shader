Shader "Taoist/DeskBook"
{
    Properties
    {
        [MainTexture] _BaseMap ("Book atlas", 2D) = "white" {}
        _Brass ("Metal trim", Float) = 0
        [Enum(Atlas,0,Leather,1,Felt,2,Brim,3)] _FilmSurface ("Filmed material", Float) = 0
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Opaque" }
        Pass
        {
            Blend SrcAlpha OneMinusSrcAlpha
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_instancing
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            TEXTURE2D(_BaseMap); SAMPLER(sampler_BaseMap);
            CBUFFER_START(UnityPerMaterial)
                half _Brass;
                half _FilmSurface;
            CBUFFER_END
            struct Attributes
            {
                float3 positionOS : POSITION;
                float3 normalOS : NORMAL;
                float2 uv : TEXCOORD0;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };
            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float2 uv : TEXCOORD0;
                float3 normalWS : TEXCOORD1;
                float3 positionWS : TEXCOORD2;
                float2 brim : TEXCOORD3;
                UNITY_VERTEX_OUTPUT_STEREO
            };
            Varyings Vert(Attributes v)
            {
                Varyings o;
                UNITY_SETUP_INSTANCE_ID(v);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
                o.positionWS = TransformObjectToWorld(v.positionOS);
                o.positionCS = TransformWorldToHClip(o.positionWS);
                o.normalWS = TransformObjectToWorldNormal(v.normalOS);
                o.brim = v.positionOS.xz * float2(1, 1.0 / .92);
                o.uv = v.uv;
                return o;
            }
            half4 Frag(Varyings i) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i);
                float3 n = normalize(i.normalWS);
                float3 eye = GetWorldSpaceNormalizeViewDir(i.positionWS);
                float3 window = normalize(float3(-.88,.53,-.20));
                // The C04 atlas already contains the window light and occlusion.
                // Match the softness of the filmed desk. Add only the subtle
                // change in sheen as the player tilts the book towards the light.
                half3 filmed = SAMPLE_TEXTURE2D_BIAS(_BaseMap, sampler_BaseMap, i.uv, .12).rgb;
                half diff = saturate(dot(n,window));
                if (_FilmSurface > 1.5)
                {
                    // The hat faces the left window as it turns. Keep a
                    // diffuse nap along folds instead of a plastic highlight.
                    half edge = 1 - saturate(abs(dot(eye,n)));
                    half fibre = edge * edge * (.16 + .84 * diff);
                    half3 felt = min(filmed, half3(.065,.061,.064));
                    // Feather the turned brim over the actor after the dome
                    // has rendered. Width tracks the projected pixel size.
                    float r = length(i.brim);
                    float width = clamp(fwidth(r) * 1.65, .004, .033);
                    half coverage = _FilmSurface > 2.5 ?
                        1 - smoothstep(.2448 - width, .2448, r) : 1;
                    return half4(felt * (.84 + diff * .18) +
                        half3(.010,.008,.007) * fibre, coverage);
                }
                if (_FilmSurface > .5)
                {
                    // C04 already contains the cover illumination, brass
                    // medallion and page occlusion, in the correct colour space.
                    half leather = pow(saturate(dot(n,SafeNormalize(eye+window))),14);
                    return half4(filmed * (.97h + .065h * diff)
                        + half3(.029,.016,.007) * leather, 1);
                }
                half sheen = pow(saturate(dot(n,SafeNormalize(eye+window))),lerp(12,28,_Brass));
                half wrap = .89 + .18*diff + .045*saturate(n.y);
                return half4(filmed * wrap + half3(1,.78,.61)*sheen*lerp(.012,.052,_Brass),1);
            }
            ENDHLSL
        }
    }
}
