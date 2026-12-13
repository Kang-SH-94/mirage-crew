// =============================================================================
// PromptTextParts.cs  (엔진 없는 계산, 자동 테스트가 지킨다)
// 역할: 번역표의 상호작용 안내 글("[{0}] 줍기", "[Hold {0}] Open chest", "[{0}長押し] 箱を開ける")을
//       "키 칸"과 "동작 글"로 나누고, 길게 누르는 행동인지 알아낸다.
// 붙이는 곳: 어디에도 붙이지 않는다. InteractionPromptView가 부르고, EditMode 테스트가 검사한다.
//
// 왜 필요한가 (2026-12-13 테스트 지적: "조작에 대해서도 너무 텍스트 기반이야"):
//   안내를 글 한 줄 대신 "키 모양 그림 + 짧은 동작 글"로 보여 준다. 번역표는 그대로 두고(네 언어 모두)
//   대괄호 부분을 키 그림으로 바꾼다. 대괄호 안에 키 말고 다른 말(Hold, 길게, 長押し, 长按)이 있으면 길게 누르는 행동이다.
// (이 파일은 플레이어 조작 화면용 계산이라 PlayerLogic 어셈블리에 둔다: 새 어셈블리를 늘리지 않으려고)
// =============================================================================
public static class PromptTextParts
{
    /// <summary>
    /// text를 나눈다. 맨 앞이 "[...]"이면 hasKey = true, verb = 대괄호 뒤 글(앞뒤 공백 제거).
    /// isHold = 대괄호 안에서 "{0}"을 빼고 글자가 남으면 true. 대괄호가 없으면 verb = text 전체.
    /// </summary>
    public static void Split(string text, out bool hasKey, out bool isHold, out string verb)
    {
        hasKey = false;
        isHold = false;
        verb = text ?? string.Empty;
        if (string.IsNullOrEmpty(text) || text[0] != '[')
        {
            return;
        }
        int close = text.IndexOf(']');
        if (close < 0)
        {
            return;
        }
        string inside = text.Substring(1, close - 1);
        hasKey = true;
        isHold = inside.Replace("{0}", string.Empty).Trim().Length > 0;
        verb = text.Substring(close + 1).Trim();
    }
}
