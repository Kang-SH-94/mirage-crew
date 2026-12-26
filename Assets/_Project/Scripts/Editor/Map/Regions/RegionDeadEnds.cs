// =============================================================================
// RegionDeadEnds.cs  (에디터 전용)
// 역할: 지역 빌더가 막다른 길을 만들 때 "왜 막다른 길인지"를 적어 두는 표. RegionSanityCheck가 이유 없는 곳을 센다.
// 붙이는 곳: 어디에도 붙이지 않는다. 던전·동굴 빌더가 Add를 부르고, 지역을 만들기 전에 Clear를 부른다.
// 규칙은 DeadEndPolicy(엔진 없는 계산, 테스트 있음) 머리말 참고. 새 막다른 길을 만들면 여기에 이유를 적는다.
// =============================================================================
using System.Collections.Generic;

public static class RegionDeadEnds
{
    public static readonly List<string> Names = new List<string>();
    public static readonly List<DeadEndReason> Reasons = new List<DeadEndReason>();

    public static void Clear()
    {
        Names.Clear();
        Reasons.Clear();
    }

    public static void Add(string name, DeadEndReason reason)
    {
        Names.Add(name);
        Reasons.Add(reason);
    }
}
