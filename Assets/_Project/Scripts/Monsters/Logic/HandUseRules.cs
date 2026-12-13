// =============================================================================
// HandUseRules.cs
// 역할: "한 손 동작"과 "두 손 동작"을 가르는 규칙. 두 손 동작 중에는 랜턴(왼손)과 돌(오른손)을 들 수 없다.
//       자동 테스트(HandUseRulesTests)가 붙어 있다.
// 붙이는 곳: 어디에도 붙이지 않는다. TwoHandState가 부른다.
//
// 왜 (2026-12-13 테스트 지적): 랜턴과 돌을 동시에 들 수 있는데 어느 손인지 구분이 안 됐다. 규칙: 랜턴은 왼손, 돌은 오른손.
//   양손을 쓰는 동작(상자 열기, 유물 안기, 매듭 풀기, 무거운 울타리, 발차기, 사다리)에서는 랜턴이 허리띠로, 돌이 가방으로 들어가고
//   동작이 끝나면 돌아온다. 동작 번호(ActionPoseKind)는 Player 쪽 enum이라 이 엔진 없는 코드에서는 숫자로 받는다.
// =============================================================================
public static class HandUseRules
{
    // ActionPoseKind 번호 (바꾸면 안 된다: 4번 enum은 끝에만 추가한다는 12번 규칙)
    private const int TwoHandGrip = 2;
    private const int TwoHandCarry = 3;
    private const int UntieKnot = 4;
    private const int LiftHeavy = 5;
    private const int KickBreak = 6;

    /// <summary>이 동작 자세가 두 손(또는 두 팔)을 다 쓰는 동작인가. 줍기(1), 원판 돌리기(7), 돌 던지기(8)는 한 손 동작이다.</summary>
    public static bool IsTwoHandPose(int poseKind)
    {
        return poseKind == TwoHandGrip || poseKind == TwoHandCarry || poseKind == UntieKnot
               || poseKind == LiftHeavy || poseKind == KickBreak;
    }

    /// <summary>
    /// 지금 두 손이 다 묶였나: 두 손 동작 자세(poseActive 일 때만 번호를 본다), 사다리를 타는 중, 유물을 안고 있는 중.
    /// </summary>
    public static bool AreBothHandsBusy(bool poseActive, int poseKind, bool climbing, bool carryingRelic)
    {
        return (poseActive && IsTwoHandPose(poseKind)) || climbing || carryingRelic;
    }
}
