// =============================================================================
// EscapeKeyRouting.cs
// 역할: Esc 키를 누른 프레임에 "옵션 메뉴가 열고 닫혀도 되는지"를 정한다 (엔진 없는 규칙).
// 붙이는 곳: 어디에도 붙이지 않는다. OptionsMenu가 Esc를 받을 때 부른다.
//
// 왜 필요한가: 가방 창·보급 상자 창이 열려 있을 때 Esc를 누르면, 그 창만 닫혀야 한다.
// 예전에는 창이 닫히는 순간 옵션 메뉴가 같은 Esc로 열려 버렸다 (테스트 지적: "가방이 켜진 상태에서 Esc를 누르면 가방 닫기를 먼저").
// 스크립트의 Update 순서는 정해져 있지 않아서, 창이 먼저 닫히든 옵션 메뉴가 먼저 보든 같은 답이 나오게
// "다른 창이 열려 있음"과 "이번 프레임 Esc를 다른 창이 이미 썼음"을 둘 다 본다.
// =============================================================================
public static class EscapeKeyRouting
{
    /// <summary>
    /// Esc를 누른 프레임에 옵션 메뉴가 열기·닫기를 해도 되면 true.
    /// optionsOpen: 옵션 메뉴가 지금 열려 있나.
    /// otherWindowOpen: 옵션 메뉴가 아닌 다른 창(가방, 보급 상자, 지도)이 조작을 막고 열려 있나.
    /// escapeUsedThisFrame: 이번 프레임의 Esc를 다른 창이 닫는 데 이미 썼나.
    /// escapeBlocked: 키 바꾸기처럼 Esc를 잠시 다른 뜻으로 쓰는 중인가.
    /// </summary>
    public static bool OptionsMenuMayToggle(bool optionsOpen, bool otherWindowOpen, bool escapeUsedThisFrame, bool escapeBlocked)
    {
        if (escapeBlocked || escapeUsedThisFrame)
        {
            return false;
        }
        // 옵션 메뉴가 열려 있으면 닫기는 언제나 된다.
        if (optionsOpen)
        {
            return true;
        }
        // 다른 창이 열려 있으면 그 창이 Esc를 먼저 가져간다.
        return !otherWindowOpen;
    }
}
