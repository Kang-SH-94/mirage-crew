// =============================================================================
// FakeDarknessRules.cs  (엔진 없는 계산)
// 역할: 맵의 물체 하나가 "어둠을 판·칠로 흉내 낸 것"으로 보이는지 가린다.
//       FakeDarknessCheck(에디터)가 맵을 만들 때 물체마다 부르고, EditMode 테스트(FakeDarknessRulesTests)가 기준을 지킨다.
// 붙이는 곳: 어디에도 붙이지 않는다 (static 함수).
//
// 왜 (2026-12-13 사용자 규칙: "어둡게 보이려고 판을 세우거나 하는건 하지 말아줘 빛으로 해"):
//   굴 안쪽 검은 판(Unlit), 갱도 뒤 검은 상자, 상자 속 검은 판처럼 어둠을 색으로 칠한 것이 여러 번 들어왔다.
//   어둠은 빛(그림자, 주변광 가림 AmbientShade, 안개)으로 만든다. 새로 들어오면 Console(콘솔)에 바로 보이게 한다.
// 기준:
//   - 빛을 받지 않는(Unlit) 재질인데 거의 검다 → 크기와 상관없이 가짜 어둠.
//   - 빛을 받는 재질이라도 거의 검은 색(밝기 0.06 미만)이 넓은 면(0.25㎡ = 50cm × 50cm 이상)이면 가짜 어둠.
//     눈·판자 틈·작은 구멍 같은 작은 무늬는 색 무늬라서 괜찮다.
// =============================================================================
public static class FakeDarknessRules
{
    public const float UnlitDarkLuminance = 0.12f;  // Unlit 재질이 이보다 어두우면 어둠 흉내
    public const float LitDarkLuminance = 0.06f;    // 빛 받는 재질이 이보다 어두우면 "검은 칠"
    public const float LargeFaceArea = 0.25f;       // 이 넓이(㎡) 이상인 면을 "판"으로 본다

    /// <summary>색 밝기 (사람 눈 기준 가중치, 0~1).</summary>
    public static float Luminance(float r, float g, float b)
    {
        return 0.2126f * r + 0.7152f * g + 0.0722f * b;
    }

    /// <summary>
    /// 가짜 어둠인지. luminance = 재질 기본색 밝기, unlit = 빛을 받지 않는 재질인지,
    /// sizeX/Y/Z = 물체 크기(미터). 가장 큰 두 변의 곱을 "가장 넓은 면"으로 본다.
    /// </summary>
    public static bool IsFakeDarkness(float luminance, bool unlit, float sizeX, float sizeY, float sizeZ)
    {
        if (unlit)
        {
            return luminance < UnlitDarkLuminance;
        }
        if (luminance >= LitDarkLuminance)
        {
            return false;
        }
        return LargestFaceArea(sizeX, sizeY, sizeZ) >= LargeFaceArea;
    }

    /// <summary>세 변 중 큰 두 변의 곱.</summary>
    public static float LargestFaceArea(float x, float y, float z)
    {
        float smallest = x < y ? (x < z ? x : z) : (y < z ? y : z);
        float product = x * y * z;
        if (smallest <= 0f)
        {
            // 두께 0인 판: 0이 아닌 두 변의 곱
            float a = x > 0f ? x : 1f, b = y > 0f ? y : 1f, c = z > 0f ? z : 1f;
            return a * b * c;
        }
        return product / smallest;
    }
}
