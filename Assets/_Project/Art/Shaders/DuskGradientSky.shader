// =============================================================================
// DuskGradientSky.shader
// 역할: "신기루 파스텔" 저녁 하늘. 위(보랏빛 남색) → 중간(분홍) → 지평선(살구색)으로 부드럽게 바뀌고,
//       해 쪽 지평선이 조금 더 밝게 빛난다. 텍스처를 쓰지 않아 용량이 0에 가깝고 아주 가볍다.
// 쓰는 곳: 머티리얼 M_DuskSky (Window(창) → Rendering(렌더링) → Lighting(조명) → Skybox Material)
//
// 눈 피로 방지(CLAUDE.md 11번): 색 대비를 낮게 두고, 해 빛 번짐도 작고 은은하게 했다.
// 색은 머티리얼 Inspector에서 바로 바꿀 수 있다.
// =============================================================================
Shader "Mirage Crew/Dusk Gradient Sky"
{
    Properties
    {
        _TopColor ("위쪽 하늘 색", Color) = (0.37, 0.35, 0.55, 1)
        _MiddleColor ("중간 하늘 색", Color) = (0.78, 0.60, 0.71, 1)
        _HorizonColor ("지평선 색", Color) = (0.95, 0.73, 0.63, 1)
        _GroundColor ("지평선 아래 색", Color) = (0.42, 0.38, 0.48, 1)
        _MiddleHeight ("중간 색 높이 (0~1)", Range(0.05, 0.9)) = 0.25
        _SunGlowColor ("해 주변 빛 색", Color) = (1.0, 0.85, 0.70, 1)
        _SunGlowStrength ("해 주변 빛 세기", Range(0, 1)) = 0.35
        _SunGlowSize ("해 주변 빛 크기 (클수록 좁다)", Range(1, 64)) = 8
    }

    SubShader
    {
        Tags { "Queue" = "Background" "RenderType" = "Background" "PreviewType" = "Skybox" "RenderPipeline" = "UniversalPipeline" }
        Cull Off
        ZWrite Off

        Pass
        {
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _TopColor;
                half4 _MiddleColor;
                half4 _HorizonColor;
                half4 _GroundColor;
                half _MiddleHeight;
                half4 _SunGlowColor;
                half _SunGlowStrength;
                half _SunGlowSize;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 viewDirection : TEXCOORD0;
            };

            Varyings Vert(Attributes input)
            {
                Varyings output;
                output.positionCS = TransformObjectToHClip(input.positionOS.xyz);
                // 하늘 상자의 점 위치 = 바라보는 방향
                output.viewDirection = input.positionOS.xyz;
                return output;
            }

            half4 Frag(Varyings input) : SV_Target
            {
                float3 direction = normalize(input.viewDirection);
                float height = direction.y; // -1(바로 아래) ~ 1(바로 위)

                // 지평선 → 중간 → 위쪽으로 부드럽게 섞는다
                half3 sky = lerp(_HorizonColor.rgb, _MiddleColor.rgb, smoothstep(0.0, _MiddleHeight, height));
                sky = lerp(sky, _TopColor.rgb, smoothstep(_MiddleHeight, 1.0, height));

                // 지평선 아래는 어두운 보랏빛 (안개가 대부분 가려 준다)
                sky = lerp(sky, _GroundColor.rgb, smoothstep(0.0, -0.15, height));

                // 해 쪽 빛 번짐. 해(주 조명)를 향한 방향일수록 밝다.
                Light sun = GetMainLight();
                float towardSun = saturate(dot(direction, sun.direction));
                float glow = pow(towardSun, _SunGlowSize) * _SunGlowStrength;
                // 해 빛은 지평선 근처에서만 보이게 해서 노을 느낌을 낸다
                glow *= 1.0 - saturate(abs(height) * 2.0);
                sky += _SunGlowColor.rgb * glow;

                return half4(sky, 1.0);
            }
            ENDHLSL
        }
    }
    Fallback Off
}
