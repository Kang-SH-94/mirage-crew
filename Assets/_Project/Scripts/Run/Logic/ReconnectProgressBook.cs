// =============================================================================
// ReconnectProgressBook.cs
// 역할: 사람마다 따로 지역을 넘나드는 원정에서, 중간에 연결이 끊긴 대원이 다시 들어왔을 때
//       마지막으로 들어간 지역을 되찾아 주는 "기억표". 사람은 접속할 때 보내는 고유 열쇠(글자)로 알아본다.
// 붙이는 곳: 붙이지 않는다. 방장(혼자 하기 포함) PC의 RunDirector가 하나 들고 있다.
// 왜 엔진 없는 클래스인가: "기억하고, 불러오고, 새 판이면 지운다"를 자동 테스트로 지키려고 (CLAUDE.md 12번).
// 숨은 정보: 이 표는 방장 PC 안에만 있다. 열쇠는 참가자 PC가 만든 임의의 글자라 이름이나 계정과 무관하다.
// =============================================================================
using System.Collections.Generic;

public class ReconnectProgressBook
{
    private readonly Dictionary<string, int> progressByKey = new Dictionary<string, int>(8);

    /// <summary>이 사람이 들어간 가장 큰 지역을 적는다. 이미 적힌 값보다 작으면 무시한다 (진행은 내려가지 않는다).</summary>
    public void Remember(string playerKey, int progress)
    {
        if (string.IsNullOrEmpty(playerKey) || progress < 0)
        {
            return;
        }
        if (!progressByKey.TryGetValue(playerKey, out int existing) || progress > existing)
        {
            progressByKey[playerKey] = progress;
        }
    }

    /// <summary>이 사람이 마지막으로 들어간 지역. 기록이 없으면 false.</summary>
    public bool TryRecall(string playerKey, out int progress)
    {
        progress = 0;
        return !string.IsNullOrEmpty(playerKey) && progressByKey.TryGetValue(playerKey, out progress);
    }

    /// <summary>새 판을 시작할 때 모두 지운다 (지난 판의 진행으로 새 판 지역에 서면 안 된다).</summary>
    public void Clear()
    {
        progressByKey.Clear();
    }
}
