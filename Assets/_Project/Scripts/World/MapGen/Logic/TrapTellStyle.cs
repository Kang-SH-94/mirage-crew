// =============================================================================
// TrapTellStyle.cs
// 역할: 함정의 "랜턴 단서"를 어떤 모양으로 만들지 정한다. 맵 테마마다 단서가 달라야 한다
//       (사용자 2026-12-13: 동굴에 자갈·풀은 이상하다 → 테마에 맞는 것). 지역 오브젝트 이름("Region_Cave" 등)에서 고른다.
// 붙이는 곳: 어디에도 붙이지 않는다. TrapShapeBuilder(에디터)가 함정을 만들 때 부른다. 자동 테스트(TrapTellStyleTests)가 있다.
//
// 왜 이름으로 고르나: 함정을 놓는 빌더가 열 개가 넘는다. 빌더마다 인자를 더하는 대신, 함정이 속한 지역의 이름만 보면 된다.
// 단서는 낮의 단서보다 더 잘 보이면 안 된다 (밤이 낮보다 쉬워지지 않게). 점·짧은 자국 몇 개, 한쪽 호에만, 선·윤곽은 쓰지 않는다.
// =============================================================================
public enum TrapTellStyle
{
    Grass = 0,   // 야외 (협곡, 고원): 풀 결이 눌린 짧은 자국
    Cave = 1,    // 동굴: 작은 물방울 몇 개
    Stone = 2,   // 던전·유적: 줄눈이 한 곳만 살짝 어긋남
    Salt = 3,    // 소금 평원: 결정 몇 알
    Bog = 4,     // 포자 늪: 작은 거품 몇 개
    Mine = 5,    // 폐광: 못 머리 두 개
}

public static class TrapTellStyleRules
{
    /// <summary>
    /// 지역 오브젝트 이름(예: "Region_WideCave")에서 단서 모양을 고른다. 모르는 이름은 야외로 보고,
    /// 실내(indoor)인데 모르면 돌바닥(Stone)으로 둔다 (실내에 풀 단서를 쓰지 않는다).
    /// </summary>
    public static TrapTellStyle FromRegionName(string regionName, bool indoor)
    {
        if (!string.IsNullOrEmpty(regionName))
        {
            if (regionName.Contains("SaltFlats")) return TrapTellStyle.Salt;
            if (regionName.Contains("SporeBog")) return TrapTellStyle.Bog;
            if (regionName.Contains("Mine")) return TrapTellStyle.Mine;
            if (regionName.Contains("Cave")) return TrapTellStyle.Cave;
            if (regionName.Contains("Dungeon") || regionName.Contains("Ruins")) return TrapTellStyle.Stone;
        }
        return indoor ? TrapTellStyle.Stone : TrapTellStyle.Grass;
    }
}
