// =============================================================================
// GraphicsPresets.cs
// 역할: 그래픽 프리셋(낮음/중간/높음)이 세부 항목을 각각 어떤 값으로 정하는지 적어 둔 표.
//       세부 항목을 보고 "지금 어느 프리셋과 같은지(아니면 사용자 지정인지)" 알아내는 일도 한다.
// 붙이는 곳: 어디에도 붙이지 않는다. 옵션 메뉴와 SettingsRules가 부른다.
//
// 프리셋 원칙 (사용자와 정한 것, 2026-12-11 최소 사양을 GTX 1660 Super / RTX 2060급으로 올림):
//   - 낮음: 최소 사양(GTX 1660 Super급)에서 1080p 60fps. 부드러운 그림자 50m, AO 켬, FXAA.
//           예전 "중간"과 같은 모습이다. 최소 사양이 올라서 그림자·AO를 끄지 않아도 된다.
//   - 중간: 기본값. 그림자를 80m·4096·4단계로 더 멀리·선명하게, AA를 SMAA로.
//   - 높음: "품질만" 올린다. 중간 + 안개·그리는 거리를 1.5배로.
//           풀·소품 개수는 절대 늘리지 않는다 (화면이 복잡해지면 함정을 찾는 재미가 줄어서).
//           볼류메트릭 안개, GI(간접광) 같은 새 그래픽 기능이 생기면 여기 "높음"에 먼저 붙인다.
//   - 렌더 배율은 프리셋과 따로 움직인다. 느린 PC에서 다른 품질은 그대로 두고 배율만 낮추고 싶을 수 있어서.
//   - 그림자 끄기·단단한 그림자는 프리셋에는 없지만 세부 항목에서 고를 수 있다 (더 낮은 PC를 위한 비상구).
// =============================================================================

public static class GraphicsPresets
{
    /// <summary>프리셋에 맞춰 세부 항목을 바꾼다. Custom을 넘기면 아무것도 바꾸지 않는다.</summary>
    public static void Apply(GameSettingsData data, GraphicsPreset preset)
    {
        switch (preset)
        {
            case GraphicsPreset.Low:
                data.shadowQuality = ShadowQualityOption.Medium;
                data.fog = true; // 안개는 거의 공짜이고, 먼 곳이 덜 그려지는 것을 가려 준다
                data.viewDistance = ViewDistanceOption.Normal;
                data.ambientOcclusion = true;
                data.antiAliasing = AntiAliasingOption.Fxaa;
                break;

            case GraphicsPreset.Medium:
                data.shadowQuality = ShadowQualityOption.High;
                data.fog = true;
                data.viewDistance = ViewDistanceOption.Normal;
                data.ambientOcclusion = true;
                data.antiAliasing = AntiAliasingOption.Smaa;
                break;

            case GraphicsPreset.High:
                data.shadowQuality = ShadowQualityOption.High;
                data.fog = true;
                data.viewDistance = ViewDistanceOption.Far;
                data.ambientOcclusion = true;
                data.antiAliasing = AntiAliasingOption.Smaa;
                break;

            default:
                return; // Custom: 손으로 정한 값을 그대로 둔다
        }
        data.graphicsPreset = preset;
    }

    /// <summary>세부 항목이 낮음/중간/높음 중 하나와 똑같으면 그 프리셋, 아니면 Custom.</summary>
    public static GraphicsPreset Detect(GameSettingsData data)
    {
        if (Matches(data, GraphicsPreset.Low)) return GraphicsPreset.Low;
        if (Matches(data, GraphicsPreset.Medium)) return GraphicsPreset.Medium;
        if (Matches(data, GraphicsPreset.High)) return GraphicsPreset.High;
        return GraphicsPreset.Custom;
    }

    private static bool Matches(GameSettingsData data, GraphicsPreset preset)
    {
        // 비교용 상자에 프리셋을 입혀 보고 세부 항목이 모두 같은지 본다.
        // 메뉴에서 값을 바꿀 때만 불리므로(매 프레임 아님) 작은 상자 하나를 만들어도 괜찮다.
        GameSettingsData reference = new GameSettingsData();
        Apply(reference, preset);
        return data.shadowQuality == reference.shadowQuality
            && data.fog == reference.fog
            && data.viewDistance == reference.viewDistance
            && data.ambientOcclusion == reference.ambientOcclusion
            && data.antiAliasing == reference.antiAliasing;
    }
}
