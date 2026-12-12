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
        _CloudAmount ("구름 양 (0 = 구름 없음)", Range(0, 1)) = 0.45
        _CloudSoftness ("구름 가장자리 부드러움", Range(0.05, 0.6)) = 0.3
        _MountainHeight ("먼 산 높이 (지평선 위, 0 = 산 없음)", Range(0, 0.2)) = 0.07
        _MountainHaze ("먼 산이 하늘에 묻히는 정도 (클수록 흐리다)", Range(0, 1)) = 0.55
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
                half _CloudAmount;
                half _CloudSoftness;
                half _MountainHeight;
                half _MountainHaze;
            CBUFFER_END

            // ---- 구름·먼 산에 쓰는 작은 "값 잡음(value noise)" ----
            // 텍스처를 쓰지 않고 수식으로 만든다 (빌드 용량 0, 하늘은 화면에서 덮이지 않은 곳만 그려서 가볍다).
            float Hash21(float2 p)
            {
                p = frac(p * float2(123.34, 456.21));
                p += dot(p, p + 45.32);
                return frac(p.x * p.y);
            }

            float ValueNoise(float2 p)
            {
                float2 i = floor(p);
                float2 f = frac(p);
                float2 u = f * f * (3.0 - 2.0 * f); // 칸 사이를 부드럽게 잇는다
                float a = Hash21(i);
                float b = Hash21(i + float2(1, 0));
                float c = Hash21(i + float2(0, 1));
                float d = Hash21(i + float2(1, 1));
                return lerp(lerp(a, b, u.x), lerp(c, d, u.x), u.y);
            }

            // 여러 크기의 잡음을 겹친다 (큰 덩어리 + 작은 결). 4번이면 충분히 구름처럼 보인다.
            float Fbm(float2 p)
            {
                float sum = 0.0;
                float amplitude = 0.5;
                for (int i = 0; i < 4; i++)
                {
                    sum += ValueNoise(p) * amplitude;
                    p = p * 2.03 + 17.1;
                    amplitude *= 0.5;
                }
                return sum;
            }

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

                // 해 원반과 둘레 빛: 그림자를 만드는 해가 하늘 어디에 있는지 보이게 한다 (높이와 상관없이).
                // 원반은 너무 밝지 않게 (눈 피로 X, 블룸이 크게 번지지 않을 정도).
                float disc = smoothstep(0.9990, 0.9996, towardSun);
                float halo = pow(towardSun, 48.0) * 0.35;
                sky = lerp(sky, _SunGlowColor.rgb * 1.15, saturate(disc * 0.85 + halo));

                // ---- 구름: 하늘을 머리 위 평면에 비춘 좌표로 잡음을 그린다 ----
                // 지평선 쪽은 평면이 멀어져 구름이 납작하고 촘촘해진다 (실제 하늘처럼).
                if (_CloudAmount > 0.001 && height > 0.0)
                {
                    float2 cloudUv = direction.xz / (height + 0.12) * 1.6;
                    float cloudNoise = Fbm(cloudUv + float2(3.7, 1.3));
                    float coverage = 1.0 - _CloudAmount;
                    float cloud = smoothstep(coverage, coverage + _CloudSoftness, cloudNoise);
                    // 머리 위와 지평선 바로 위는 옅게 (지평선은 먼 산·안개가 맡는다)
                    cloud *= smoothstep(0.02, 0.12, height) * (1.0 - smoothstep(0.55, 0.95, height) * 0.6);
                    // 구름 색: 해 쪽은 노을빛으로 밝고, 반대쪽은 하늘보다 조금 어두운 보랏빛 (대비를 낮게, 눈 피로 X)
                    half3 cloudShade = lerp(_MiddleColor.rgb, _TopColor.rgb, 0.35);
                    half3 cloudLit = lerp(_HorizonColor.rgb, _SunGlowColor.rgb, 0.4);
                    half3 cloudColor = lerp(cloudShade, cloudLit, saturate(towardSun * 0.8 + 0.2));
                    sky = lerp(sky, cloudColor, cloud * 0.75);
                }

                // ---- 먼 산 실루엣: 방위각마다 다른 높이의 능선. 두 겹(가까운 겹이 더 진하다) ----
                if (_MountainHeight > 0.001)
                {
                    float azimuth = atan2(direction.z, direction.x); // -PI ~ PI
                    // 방위각을 원 위의 점으로 바꿔 잡음을 읽는다 (한 바퀴 돌아도 이음매가 없다)
                    float2 ring = float2(cos(azimuth), sin(azimuth));
                    float farRidge = (0.35 + 0.65 * Fbm(ring * 2.2 + 11.0)) * _MountainHeight;
                    float nearRidge = (0.2 + 0.8 * Fbm(ring * 3.4 + 41.0)) * _MountainHeight * 0.7;
                    half3 hazeColor = lerp(_HorizonColor.rgb, _GroundColor.rgb, 0.35);
                    half3 farColor = lerp(lerp(_GroundColor.rgb, _MiddleColor.rgb, 0.5), hazeColor, _MountainHaze);
                    half3 nearColor = lerp(_GroundColor.rgb, hazeColor, _MountainHaze * 0.6);
                    // 가장자리를 픽셀 한두 개만큼 부드럽게 (계단 현상 방지)
                    float farMask = 1.0 - smoothstep(farRidge - 0.002, farRidge + 0.002, height);
                    float nearMask = 1.0 - smoothstep(nearRidge - 0.002, nearRidge + 0.002, height);
                    farMask *= step(-0.2, height);
                    sky = lerp(sky, farColor, farMask);
                    sky = lerp(sky, nearColor, nearMask * step(-0.2, height));
                }

                return half4(sky, 1.0);
            }
            ENDHLSL
        }
    }
    Fallback Off
}
