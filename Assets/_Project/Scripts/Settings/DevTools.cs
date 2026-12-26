// =============================================================================
// DevTools.cs
// 역할: 개발용 기능(F1~F12 시험 키, "[개발용]" 화면 글자, 적은 인원 시험)을 켤지 정하는 단 하나의 스위치.
// 붙이는 곳: 붙이지 않는다. 다른 스크립트가 DevTools.Enabled를 읽는다.
//
// 왜 필요한가: F11(판 끝내기), F12(가방 채우기) 같은 키가 정식 빌드에 남으면 누구나 치트를 쓸 수 있다.
//   스크립트마다 따로 막으면 하나쯤 빠뜨리기 쉬워서 여기 한 곳에서 정한다.
//
// 언제 켜지나:
//   에디터, Development Build(개발용 빌드) = 켜짐 / 정식 빌드 = 항상 꺼짐
//   에디터에서 정식 빌드처럼 시험하려면 Project Settings(프로젝트 설정) → Player(플레이어) →
//   Scripting Define Symbols(스크립트 정의 기호)에 MIRAGE_RELEASE_TEST를 더한다.
//
// 새 개발용 키를 만들면 반드시 DevTools.Enabled를 먼저 확인한다. 자동 검사 Tools/check_dev_keys.py가 PR마다 본다.
// =============================================================================
public static class DevTools
{
    /// <summary>개발용 키와 글자를 써도 되면 true. 정식 빌드에서는 항상 false.</summary>
    public static bool Enabled
    {
        get
        {
            // #if: 조건에 맞는 줄만 게임에 넣는다. 정식 빌드에는 "return false"만 남는다.
#if (UNITY_EDITOR || DEVELOPMENT_BUILD) && !MIRAGE_RELEASE_TEST
            return true;
#else
            return false;
#endif
        }
    }
}
