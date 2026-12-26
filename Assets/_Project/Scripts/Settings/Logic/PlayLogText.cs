// =============================================================================
// PlayLogText.cs
// 역할: 플레이 기록 한 줄의 모양을 만들고, 같은 오류가 수백 번 쌓이지 않게 걸러 낸다. 엔진 없는 계산이라 자동 테스트가 확인한다.
// 붙이는 곳: 붙이지 않는다. PlayLogRecorder가 하나 만들어 쓴다. 테스트: Tests/EditMode/PlayLogTextTests.cs
//
// 한 줄 모양:  [03:27] 맞음 | 20 (남은 체력 60) | 자리 12.3, 1.0, -40.2 | 방향 95
//   자리와 방향이 있으면 Unity에서 그 자리로 바로 가 볼 수 있다 ("아까 이상했어"를 찾는 데 가장 필요한 것).
// =============================================================================
using System;
using System.Collections.Generic;
using System.Globalization;

public class PlayLogText
{
    // 같은 오류는 처음 한 번과 10번째, 100번째…만 적는다. 매 프레임 나는 오류가 파일을 채우지 않게.
    private readonly Dictionary<string, int> errorCounts = new Dictionary<string, int>();

    // 서로 다른 오류를 기억하는 최대 개수. 글자가 매번 조금씩 다른 오류가 메모리를 계속 쓰지 않게.
    private const int MaxDistinctErrors = 200;

    /// <summary>기록 한 줄. 숫자 점은 PC 언어와 상관없이 늘 "."으로 적는다 (InvariantCulture = 나라별 표기를 쓰지 않음).</summary>
    public static string Line(float seconds, string kind, string detail, float x, float y, float z, float yaw)
    {
        int whole = Math.Max(0, (int)seconds);
        return string.Format(CultureInfo.InvariantCulture, "[{0:00}:{1:00}] {2} | {3} | 자리 {4:F1}, {5:F1}, {6:F1} | 방향 {7:F0}",
            whole / 60, whole % 60, kind, OneLine(detail), x, y, z, yaw);
    }

    /// <summary>이 오류를 적을 차례인지. count에는 지금까지 난 횟수를 돌려준다.</summary>
    public bool ShouldWriteError(string message, out int count)
    {
        string key = message ?? string.Empty;
        bool known = errorCounts.TryGetValue(key, out count);
        if (!known && errorCounts.Count >= MaxDistinctErrors)
        {
            count = 1;
            return false;
        }
        count++;
        errorCounts[key] = count;
        return IsPowerOfTen(count);
    }

    /// <summary>오류 위치 글에서 우리 코드가 처음 나오는 줄만 뽑는다. 없으면 첫 줄.</summary>
    public static string FirstUsefulFrame(string stackTrace)
    {
        if (string.IsNullOrEmpty(stackTrace))
        {
            return string.Empty;
        }
        string[] lines = stackTrace.Split('\n');
        foreach (string line in lines)
        {
            if (line.Contains("Assets/_Project"))
            {
                return line.Trim();
            }
        }
        return lines[0].Trim();
    }

    /// <summary>오래된 기록 파일 중 지울 것. 이름이 날짜라서 이름 순서가 곧 시간 순서다. keep개만 남긴다.</summary>
    public static string[] FilesToDelete(string[] files, int keep)
    {
        if (files.Length <= keep)
        {
            return new string[0];
        }
        string[] sorted = (string[])files.Clone();
        Array.Sort(sorted, StringComparer.Ordinal);
        string[] old = new string[sorted.Length - keep];
        Array.Copy(sorted, old, old.Length);
        return old;
    }

    private static bool IsPowerOfTen(int value)
    {
        while (value >= 10 && value % 10 == 0)
        {
            value /= 10;
        }
        return value == 1;
    }

    // 여러 줄짜리 글은 한 줄로 (한 줄에 한 가지 일이어야 찾기 쉽다)
    private static string OneLine(string text)
    {
        return string.IsNullOrEmpty(text) ? "-" : text.Replace("\r", string.Empty).Replace('\n', ' ');
    }
}
