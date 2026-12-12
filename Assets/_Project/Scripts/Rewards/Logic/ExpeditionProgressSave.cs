// =============================================================================
// ExpeditionProgressSave.cs
// 역할: 판이 끝나도 남는 진행(판 사이에 남는 재화 "기억 조각", 탈출 횟수, 혼자 하기 최고 기록)을 저장 파일에 담는 모양과 규칙.
// 붙이는 곳: 붙이지 않는다. ExpeditionProgressStore가 이 모양을 JSON 파일로 읽고 쓴다. 자동 테스트가 확인한다.
//
// 기획서 "판 사이에 남는 재화": 번 돈의 일부가 남아 해금에 쓰인다. 캐릭터를 강하게 만드는 데는 쓰지 않는다.
//   남는 비율과 해금 가격은 아직 정하지 않았다 (기획서 "정할 것"). 비율은 Inspector 값이고, 해금 상점은 다음 단계.
//
// 저장 데이터 규칙 (CLAUDE.md 10번): 파일에 버전 번호를 넣고, 업데이트로 모양이 바뀌면 버전을 보고 옛 파일을 옮긴다.
//   - 지금 버전은 1. 버전이 없거나 0인 파일은 1로 올린다 (값은 그대로, 음수는 0으로).
//   - 내가 아는 것보다 새로운 버전의 파일은 읽지도 덮어쓰지도 않는다. 옛 게임이 새 저장을 깨지 않게.
// =============================================================================
using System;

[Serializable]
public class ExpeditionProgressSave
{
    public const int CurrentVersion = 1;

    // JsonUtility가 읽고 쓰려면 공개 필드여야 한다.
    public int version = CurrentVersion;
    public int memoryShards;              // 판 사이에 남는 재화 (해금에 쓴다)
    public int escapeCount;               // 탈출에 성공한 판 수
    public int lifetimeGold;              // 지금까지 탈출하며 챙긴 골드 합
    public float bestSoloEscapeSeconds;   // 혼자 하기 최고 탈출 시간 (초). 0 = 아직 없음

    /// <summary>탈출한 판의 내 골드에서 남는 기억 조각 수. 내림 (골드 99 × 0.1 = 9).</summary>
    public static int CarryOver(int pocketGold, float ratio)
    {
        if (pocketGold <= 0 || ratio <= 0f)
        {
            return 0;
        }
        // 작은 오차로 10 × 0.1 = 0.9999...가 되어 0이 되지 않게 아주 조금 더한다
        return (int)Math.Floor(pocketGold * (double)ratio + 0.0001);
    }

    /// <summary>
    /// 탈출한 판을 기록한다. 남은 기억 조각 수를 돌려준다.
    /// isSolo: 혼자 하기였는지 (최고 기록은 혼자 하기만 센다: 인원마다 걸리는 시간이 달라서)
    /// </summary>
    public int RecordEscape(int pocketGold, float carryRatio, bool isSolo, float escapeSeconds)
    {
        int carried = CarryOver(pocketGold, carryRatio);
        memoryShards = SafeAdd(memoryShards, carried);
        lifetimeGold = SafeAdd(lifetimeGold, Math.Max(0, pocketGold));
        escapeCount = SafeAdd(escapeCount, 1);
        if (isSolo && escapeSeconds > 0f && (bestSoloEscapeSeconds <= 0f || escapeSeconds < bestSoloEscapeSeconds))
        {
            bestSoloEscapeSeconds = escapeSeconds;
        }
        return carried;
    }

    /// <summary>
    /// 읽어 온 파일을 지금 버전 모양으로 맞춘다. loaded가 null이면 빈 저장.
    /// isFromNewerVersion: 더 새 버전 파일이면 true. 이때는 빈 저장을 돌려주고, 부른 쪽이 파일을 덮어쓰지 않아야 한다.
    /// </summary>
    public static ExpeditionProgressSave Upgrade(ExpeditionProgressSave loaded, out bool isFromNewerVersion)
    {
        isFromNewerVersion = false;
        if (loaded == null)
        {
            return new ExpeditionProgressSave();
        }
        if (loaded.version > CurrentVersion)
        {
            isFromNewerVersion = true;
            return new ExpeditionProgressSave();
        }
        // 버전 0 이하(버전 칸이 없던 파일): 같은 모양이라 번호만 올리고, 손으로 고친 음수 값은 0으로.
        loaded.version = CurrentVersion;
        loaded.memoryShards = Math.Max(0, loaded.memoryShards);
        loaded.escapeCount = Math.Max(0, loaded.escapeCount);
        loaded.lifetimeGold = Math.Max(0, loaded.lifetimeGold);
        if (loaded.bestSoloEscapeSeconds < 0f || float.IsNaN(loaded.bestSoloEscapeSeconds))
        {
            loaded.bestSoloEscapeSeconds = 0f;
        }
        return loaded;
    }

    // int 최댓값을 넘으면 음수가 되는 것을 막는다 (아주 오래 하거나 파일을 손으로 고친 경우)
    private static int SafeAdd(int a, int b)
    {
        long sum = (long)a + b;
        return sum > int.MaxValue ? int.MaxValue : (int)sum;
    }
}
