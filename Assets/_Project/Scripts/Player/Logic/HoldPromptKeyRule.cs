// =============================================================================
// HoldPromptKeyRule.cs  (엔진 없는 계산, 자동 테스트가 지킨다)
// 역할: 길게 누르는 행동 중에 진행 고리 칸이 어떤 안내 키로 보일지 고른다.
// 붙이는 곳: 어디에도 붙이지 않는다. InteractionPromptView가 부르고, EditMode 테스트가 검사한다.
//
// 왜 필요한가 (2026-12-13 테스트 지적: "빠르게 달리다가 매듭풀기를 하면 동작만 되고 원 모양 로딩창은 안 보여"):
//   예전에는 누르기 직전에 보이던 칸(shownKey)을 그대로 이어 썼다. 달리는 중에는 조준 대상이 흔들려
//   누르는 순간 보이던 칸이 없거나 다른 칸(돌 던지기 등)이라 고리가 사라졌다.
//   행동 중인 물체 자신이 "내 안내 키"를 알고 있으니 그것을 먼저 쓰고, 없을 때만 보이던 칸을 쓴다.
// =============================================================================
public static class HoldPromptKeyRule
{
    public static string Choose(string activeKey, string shownKey)
    {
        return !string.IsNullOrEmpty(activeKey) ? activeKey : shownKey;
    }
}
