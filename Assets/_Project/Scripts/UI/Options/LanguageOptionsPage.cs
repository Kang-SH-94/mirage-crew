// =============================================================================
// LanguageOptionsPage.cs
// 역할: 옵션 메뉴 "언어" 탭. 한국어 / English / 日本語 / 简体中文.
// 붙이는 곳: 옵션 메뉴의 Language 탭 오브젝트. OptionsMenuBuilder가 만들고 연결한다.
//
// 언어 이름은 늘 그 언어 자신의 글자로 보여 준다 (일본어 화면에서도 "한국어"는 "한국어").
// 그래야 읽을 수 없는 언어로 잘못 바꿨을 때도 돌아올 수 있다.
// =============================================================================
using System.Collections.Generic;
using UnityEngine;

public class LanguageOptionsPage : OptionsPage
{
    [SerializeField] private OptionSelector languageRow;

    // GameLanguage 번호 순서와 같다 (0 한국어, 1 영어, 2 일본어, 3 중국어 간체)
    private static readonly string[] LanguageNameKeys = { "language.ko", "language.en", "language.ja", "language.zh" };

    private readonly List<string> labels = new List<string>();

    private void Awake()
    {
        languageRow.IndexChanged += index => Draft.language = index;
    }

    public override void Refresh()
    {
        labels.Clear();
        for (int i = 0; i < LanguageNameKeys.Length; i++)
        {
            labels.Add(Localization.Get(LanguageNameKeys[i]));
        }
        // 아직 한 번도 고르지 않았으면(-1, 컴퓨터 언어 따라감) 지금 화면에 쓰이는 언어를 보여 준다.
        int index = Draft.language >= 0 ? Draft.language : (int)Localization.CurrentLanguage;
        languageRow.SetChoices(labels, index);
    }

    public override void ResetSection(GameSettingsData draft, GameSettingsData defaults)
    {
        draft.language = defaults.language;
    }
}
