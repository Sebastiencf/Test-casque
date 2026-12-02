// Couche de nuages d'une sphere de ciel (Nang Tani).
// La sphere reste toujours centree sur les yeux du joueur (calcule ici, dans le shader) : elle parait infiniment
// loin, ne se rapproche jamais et passe derriere tout le decor. Les nuages sont un PNG qui se repete et qui glisse
// avec le temps. Ils s'effacent vers l'horizon (dans la couleur du brouillard) et sont eclaires du cote de la lune.
Shader "NangTani/SkyClouds"
{
    Properties
    {
        _MainTex ("Nuages (R = eclairage, A = densite)", 2D) = "white" {}
        _Color ("Couleur des nuages", Color) = (0.13, 0.17, 0.21, 1)
        _Opacity ("Opacite", Range(0, 1)) = 0.85
        _Tiling ("Taille (petit = gros nuages)", Float) = 0.35
        _Speed ("Vitesse du vent (X, Z)", Vector) = (0.006, 0.0015, 0, 0)
        _Curve ("Courbure vers l'horizon", Range(0.05, 1)) = 0.18
        _HorizonFade ("Effacement horizon (debut, fin)", Vector) = (0.03, 0.30, 0, 0)
        _GlowColor ("Lumiere de lune sur les nuages", Color) = (0.62, 0.72, 0.86, 1)
        _Glow ("Force de la lumiere de lune", Range(0, 2)) = 0.6
        _GlowPower ("Taille du halo autour de la lune", Range(1, 64)) = 10
    }

    SubShader
    {
        // Apres le decor opaque (seuls les pixels de ciel visibles sont calcules), avant la brume.
        Tags { "RenderType" = "Transparent" "Queue" = "Transparent-290" "RenderPipeline" = "UniversalPipeline" "IgnoreProjector" = "True" "PreviewType" = "Skybox" }

        Pass
        {
            Name "SkyClouds"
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
                float _Opacity;
                float _Tiling;
                float4 _Speed;
                float _Curve;
                float4 _HorizonFade;
                float4 _GlowColor;
                float _Glow;
                float _GlowPower;
            CBUFFER_END

            float4 _NT_MoonDir;   // direction de la lune (globale, envoyee par le composant SkySpheres)

            struct Attributes
            {
                float4 positionOS : POSITION;   // point de la sphere unite
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 dir : TEXCOORD0;
                float veil : TEXCOORD1;
                UNITY_VERTEX_OUTPUT_STEREO
            };

            Varyings Vert(Attributes input)
            {
                Varyings output = (Varyings)0;
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(output);

                // Seule la rotation de l'objet compte : la sphere suit la position des yeux.
                float3 dir = normalize(mul((float3x3)GetObjectToWorldMatrix(), input.positionOS.xyz));
                output.positionCS = TransformWorldToHClip(GetCameraPositionWS() + dir * 100.0);
                #if UNITY_REVERSED_Z
                    output.positionCS.z = output.positionCS.w * 0.000001;
                #else
                    output.positionCS.z = output.positionCS.w * 0.999999;
                #endif

                output.dir = dir;
                output.veil = saturate((unity_FogParams.x * 0.8326 - 0.030) / 0.045);
                return output;
            }

            half4 Frag(Varyings input) : SV_Target
            {
                float3 dir = normalize(input.dir);
                float h = dir.y;

                // Les nuages sont "peints" sur un plafond plat : ils rapetissent et se serrent vers l'horizon.
                float2 plane = dir.xz / max(h + _Curve, 0.05);
                float2 uv = plane * _Tiling + frac(_Time.y * _Speed.xy);
                half4 t = SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, uv);

                float horizon = smoothstep(_HorizonFade.x, _HorizonFade.y, h);
                float alpha = t.a * _Opacity * horizon * (1.0 - 0.55 * input.veil);

                float moon = saturate(dot(dir, _NT_MoonDir.xyz));
                float glow = pow(moon, _GlowPower) * _Glow;
                half3 col = _Color.rgb * (0.6 + 0.9 * t.r) + _GlowColor.rgb * glow * t.r;

                // Pres de l'horizon et quand la brume monte, les nuages se fondent dans la couleur du brouillard.
                col = lerp(col, unity_FogColor.rgb, saturate((1.0 - smoothstep(0.0, 0.45, h)) * 0.6 + input.veil * 0.5));
                return half4(col, alpha);
            }
            ENDHLSL
        }
    }
}
