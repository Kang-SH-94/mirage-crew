// =============================================================================
// Localization.cs
// 역할: 화면 글자를 번역표에서 꺼내 준다. (한국어, 영어, 일본어, 중국어)
// 붙이는 곳: 어디에도 붙이지 않는다. static 클래스라서 코드 어디서든 Localization.Get("키")로 부른다.
//
// 번역표 파일: Assets/_Project/Localization/Resources/Strings.csv
//   첫 줄: key,ko,en,ja,zh
//   글자에 쉼표(,)가 들어가면 큰따옴표("...")로 감싼다. 큰따옴표 자체는 ""로 두 번 쓴다.
//   {0}, {1} 자리에는 숫자 등이 들어간다. (string.Format 규칙)
//
// 왜 Unity의 Localization 패키지를 안 쓰나:
//   지금 필요한 글자가 몇 개뿐이라 패키지는 용량과 설정이 과하다.
//   글자가 수백 개로 늘거나 글꼴/이미지까지 번역해야 할 때 패키지로 옮기는 것을 검토한다.
// =============================================================================
using System;
using System.Collections.Generic;
using System.Text;
using Unity.Scripting.LifecycleManagement;
using UnityEngine;

public enum GameLanguage
{
    Korean = 0,
    English = 1,
    Japanese = 2,
    ChineseSimplified = 3,
}

// [AutoStaticsCleanup]: Play 버튼을 누를 때마다 이 클래스의 static 값(번역표, 언어, 이벤트 구독)을 처음 상태로 되돌린다.
//   Unity 6.7은 빠른 Play를 위해 Play 때 코드를 다시 불러오지 않을 수 있어서,
//   이게 없으면 지난 Play에서 남은 값(예: 꺼진 HUD의 이벤트 구독)이 다음 Play까지 남는다.
// partial: 위 기능이 유니티가 자동으로 만든 코드를 이 클래스에 덧붙이는 방식이라 꼭 필요하다.
[AutoStaticsCleanup]
public static partial class Localization
{
    // Resources 폴더 기준 경로 (확장자 .csv는 빼고 쓴다)
    private const string TablePath = "Strings";
    private const int LanguageCount = 4;

    // 언어가 바뀌면 화면 글자를 다시 그리라고 알려 준다.
    public static event Action LanguageChanged;

    // 현재 언어. 처음 읽을 때 컴퓨터 언어 설정을 보고 정한다.
    // (static 변수 초기값에서 바로 유니티 기능을 부르면 불리는 시점에 따라 오류가 날 수 있어서 처음 쓸 때 정한다)
    public static GameLanguage CurrentLanguage
    {
        get
        {
            if (!hasLanguage)
            {
                currentLanguage = DetectSystemLanguage();
                hasLanguage = true;
            }
            return currentLanguage;
        }
    }

    private static GameLanguage currentLanguage;
    private static bool hasLanguage;

    // 키 → [ko, en, ja, zh] 배열. 처음 Get을 부를 때 한 번만 읽는다(지연 로딩).
    private static Dictionary<string, string[]> table;

    /// <summary>
    /// 키에 해당하는 현재 언어의 글자를 돌려준다.
    /// 번역이 비어 있으면 영어, 영어도 없거나 키가 없으면 키 이름을 그대로 돌려준다(빠진 번역을 화면에서 바로 알아보게).
    /// </summary>
    public static string Get(string key)
    {
        if (table == null)
        {
            LoadTable();
        }

        if (!table.TryGetValue(key, out string[] texts))
        {
            Debug.LogWarning("[Localization] 번역표에 없는 키: " + key);
            return key;
        }

        string text = texts[(int)CurrentLanguage];
        if (string.IsNullOrEmpty(text))
        {
            text = texts[(int)GameLanguage.English];
        }
        return string.IsNullOrEmpty(text) ? key : text;
    }

    public static void SetLanguage(GameLanguage language)
    {
        if (language == CurrentLanguage)
        {
            return;
        }
        currentLanguage = language;
        LanguageChanged?.Invoke();
    }

    // 컴퓨터 언어 설정을 보고 처음 언어를 정한다. 지원하지 않는 언어면 영어.
    private static GameLanguage DetectSystemLanguage()
    {
        switch (Application.systemLanguage)
        {
            case SystemLanguage.Korean: return GameLanguage.Korean;
            case SystemLanguage.Japanese: return GameLanguage.Japanese;
            case SystemLanguage.Chinese:
            case SystemLanguage.ChineseSimplified: return GameLanguage.ChineseSimplified;
            default: return GameLanguage.English;
        }
    }

    private static void LoadTable()
    {
        table = new Dictionary<string, string[]>();

        TextAsset file = Resources.Load<TextAsset>(TablePath);
        if (file == null)
        {
            Debug.LogError("[Localization] 번역표를 찾지 못했습니다: Resources/" + TablePath + ".csv");
            return;
        }

        string[] lines = file.text.Split('\n');
        List<string> cells = new List<string>(LanguageCount + 1);

        // 0번 줄은 제목 줄(key,ko,en,ja,zh)이라 건너뛴다.
        for (int i = 1; i < lines.Length; i++)
        {
            string line = lines[i].TrimEnd('\r');
            if (line.Length == 0)
            {
                continue;
            }

            SplitCsvLine(line, cells);
            string key = cells[0];

            string[] texts = new string[LanguageCount];
            for (int language = 0; language < LanguageCount; language++)
            {
                int column = language + 1;
                // 칸 안의 \n(역슬래시 + n 두 글자)은 줄바꿈으로 바꾼다. CSV 한 줄 = 한 키라서 실제 줄바꿈은 못 넣기 때문이다.
                texts[language] = column < cells.Count ? cells[column].Replace("\\n", "\n") : string.Empty;
            }

            if (table.ContainsKey(key))
            {
                Debug.LogWarning("[Localization] 번역표에 같은 키가 두 번 있습니다: " + key);
            }
            table[key] = texts;
        }
    }

    // CSV 한 줄을 칸으로 나눈다. 큰따옴표로 감싼 칸 안의 쉼표는 칸 구분으로 보지 않는다.
    // 게임 시작 때 한 번만 실행되므로 속도보다 읽기 쉬움을 택했다.
    private static void SplitCsvLine(string line, List<string> cells)
    {
        cells.Clear();
        StringBuilder current = new StringBuilder();
        bool insideQuotes = false;

        for (int i = 0; i < line.Length; i++)
        {
            char c = line[i];

            if (insideQuotes)
            {
                if (c == '"')
                {
                    bool isEscapedQuote = i + 1 < line.Length && line[i + 1] == '"';
                    if (isEscapedQuote)
                    {
                        current.Append('"');
                        i++; // 두 번째 따옴표는 건너뛴다
                    }
                    else
                    {
                        insideQuotes = false;
                    }
                }
                else
                {
                    current.Append(c);
                }
            }
            else if (c == '"')
            {
                insideQuotes = true;
            }
            else if (c == ',')
            {
                cells.Add(current.ToString());
                current.Clear();
            }
            else
            {
                current.Append(c);
            }
        }
        cells.Add(current.ToString());
    }
}
