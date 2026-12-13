// =============================================================================
// HallucinationPlan.cs
// 역할: 한 지역에서 한 플레이어의 환각 "정답표".
//       환각에 걸렸는지, 어떤 진짜 함정이 안 보이는지, 가짜를 어느 후보 자리에 띄우는지.
// 붙이는 곳: 어디에도 붙이지 않는다. HallucinationPlanner가 만들고 HallucinationAuthority(서버 역할)만 들고 있다.
//
// 이 정답표는 화면 쪽(HallucinationView)으로 절대 그대로 넘기지 않는다. (CLAUDE.md 7번: 서버만 아는 값)
// 화면 쪽은 "무엇을 숨기고 어디에 무엇을 그릴지"만 받는다.
//
// 번호(index)의 뜻:
//   HiddenRealTrapIndices   = 진짜 함정 목록에서 몇 번째인지
//   FakeTrapSpotIndices     = 가짜 함정 후보 자리 목록에서 몇 번째인지
//   FakeTreasureSpotIndices = 가짜 보물 후보 자리 목록에서 몇 번째인지
// =============================================================================
using System.Collections.Generic;
using Unity.Scripting.LifecycleManagement;

// [NoAutoStaticsCleanup]: 아래 static 값(None)은 한 번 만들고 바뀌지 않는 빈 정답표라서,
// Play를 누를 때마다 되돌릴 필요가 없다고 Unity에 알려 준다 (경고 UAL0013 정리).
[NoAutoStaticsCleanup]
public class HallucinationPlan
{
    // 환각에 안 걸린 플레이어가 쓰는 빈 정답표. 매번 새로 만들지 않고 하나를 같이 쓴다.
    public static readonly HallucinationPlan None = new HallucinationPlan(false, new int[0], new int[0], new int[0]);

    public bool IsHallucinating { get; }

    // IReadOnlyList: 읽기만 가능한 목록. 받은 쪽이 실수로 정답표를 고치지 못하게 한다.
    public IReadOnlyList<int> HiddenRealTrapIndices { get; }
    public IReadOnlyList<int> FakeTrapSpotIndices { get; }
    public IReadOnlyList<int> FakeTreasureSpotIndices { get; }

    public HallucinationPlan(bool isHallucinating, int[] hiddenRealTrapIndices,
        int[] fakeTrapSpotIndices, int[] fakeTreasureSpotIndices)
    {
        IsHallucinating = isHallucinating;
        HiddenRealTrapIndices = hiddenRealTrapIndices;
        FakeTrapSpotIndices = fakeTrapSpotIndices;
        FakeTreasureSpotIndices = fakeTreasureSpotIndices;
    }
}
