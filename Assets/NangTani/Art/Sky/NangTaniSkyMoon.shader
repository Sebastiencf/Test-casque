// Couche "lune" de la sphere de ciel (Nang Tani) : la lune et son halo, peints sur un morceau de sphere.
// Comme les nuages, la sphere reste centree sur les yeux du joueur (lune a l'infini) et passe derriere tout le decor.
// On deplace la lune en tournant l'objet Ciel_1_Lune. Le halo grandit quand la brume monte.
Shader "NangTani/SkyMoon"
{
    Properties
    {
        _MainTex ("Lune et halo", 2D) = "white" {}
        _Color ("Teinte", Color) = (1, 1, 1, 1)
    }

    SubShader
    {
        // Dessinee avant les deux couches de nuages : les nuages passent devant la lune.
        Tags { "RenderType" = "Transparent" "Queue" = "Transparent-300" "RenderPipeline" = "UniversalPipeline" "IgnoreProjector" = "True" "PreviewType" = "Plane" }

        Pass
        {
            Name "SkyMoon"
            Tags { "LightMode" = "UniversalForward" }
            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite Off
            ZTest LEqual
            Cull Off

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_instancing
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            TEXTURE2D(_MainTex);
            SAMPLER(sampler_MainTex);

            CBUFFER_START(UnityPerMaterial)
                float4 _MainTex_ST;
                float4 _Color;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
                float2 uv : TEXCOORD0;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float2 uv : TEXCOORD0;
                float veil : TEXCOORD1;
                UNITY_VERTEX_OUTPUT_STEREO
            };

            Varyings Vert(Attributes input)
            {
                Varyings output = (Varyings)0;
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(output);

                float3 dir = normalize(mul((float3x3)GetObjectToWorldMatrix(), input.positionOS.xyz));
                output.positionCS = TransformWorldToHClip(GetCameraPositionWS() + dir * 100.0);
                #if UNITY_REVERSED_Z
                    output.positionCS.z = output.positionCS.w * 0.000001;
                #else
                    output.positionCS.z = output.positionCS.w * 0.999999;
                #endif

                output.uv = input.uv;
                output.veil = saturate((unity_FogParams.x * 0.8326 - 0.030) / 0.045);
                return output;
            }

            half4 Frag(Varyings input) : SV_Target
            {
                half4 c = SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, input.uv) * _Color;
                c.rgb *= 1.0 - 0.25 * input.veil;
                if (c.a < 0.95) c.a = saturate(c.a * (1.0 + 0.5 * input.veil));
                return c;
            }
            ENDHLSL
        }
    }
}
