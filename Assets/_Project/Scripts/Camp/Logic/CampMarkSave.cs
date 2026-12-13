// =============================================================================
// CampMarkSave.cs
// 역할: 야영지 "기록 돌"에 새긴 표시를 저장 파일에 담는 모양과 규칙. 판이 끝나도 남아서 다음 판에 같은 돌에 보인다.
// 붙이는 곳: 붙이지 않는다. CampMarkStore가 이 모양을 JSON 파일로 읽고 쓴다. 자동 테스트가 확인한다.
//
// 저장 데이터 규칙 (CLAUDE.md 10번): 파일에 버전 번호를 넣고, 업데이트로 모양이 바뀌면 버전을 보고 옛 파일을 옮긴다.
//   - 지금 버전은 1. 버전이 없거나 0인 파일(아주 옛 것)은 1로 올린다.
//   - 내가 아는 것보다 새로운 버전의 파일(나중 버전 게임에서 만든 것)은 읽지도 덮어쓰지도 않는다. 옛 게임이 새 저장을 깨지 않게.
//
// 표시 종류: 0 = 없음, 1..4 = 동그라미, 세모, 가위표, 마름모. 돌마다 표시 하나.
// =============================================================================
using System;

[Serializable]
public class CampMarkSave
{
    public const int CurrentVersion = 1;

    // JsonUtility가 읽고 쓰려면 공개 필드여야 한다 (프로퍼티는 안 된다).
    public int version = CurrentVersion;
    public int[] stoneIds = new int[0];
    public int[] marks = new int[0];

    /// <summary>이 돌의 표시 (0 = 없음).</summary>
    public int GetMark(int stoneId)
    {
        int index = IndexOf(stoneId);
        return index >= 0 ? marks[index] : 0;
    }

    /// <summary>이 돌에 표시를 새긴다. 0이면 지운다. 범위 밖 값은 0으로 본다.</summary>
    public void SetMark(int stoneId, int mark)
    {
        if (mark < 0 || mark > CampMarkRules.MarkTypeCount)
        {
            mark = 0;
        }
        int index = IndexOf(stoneId);
        if (index >= 0)
        {
            marks[index] = mark;
            return;
        }
        if (mark == 0)
        {
            return; // 없던 돌에 "없음"을 적을 필요는 없다
        }
        // 돌은 많아야 몇 개라서 배열을 한 칸 늘려 다시 복사해도 괜찮다 (새기는 순간 한 번)
        Array.Resize(ref stoneIds, stoneIds.Length + 1);
        Array.Resize(ref marks, marks.Length + 1);
        stoneIds[stoneIds.Length - 1] = stoneId;
        marks[marks.Length - 1] = mark;
    }

    /// <summary>
    /// 읽어 온 파일을 지금 버전 모양으로 맞춘다. loaded가 null이거나 깨졌으면 빈 저장을 돌려준다.
    /// isFromNewerVersion: 더 새 버전 파일이면 true. 이때는 빈 저장을 돌려주고, 부른 쪽이 파일을 덮어쓰지 않아야 한다.
    /// </summary>
    public static CampMarkSave Upgrade(CampMarkSave loaded, out bool isFromNewerVersion)
    {
        isFromNewerVersion = false;
        if (loaded == null)
        {
            return new CampMarkSave();
        }
        if (loaded.version > CurrentVersion)
        {
            isFromNewerVersion = true;
            return new CampMarkSave();
        }
        // 버전 0 이하(버전 칸이 없던 옛 파일): 내용은 같은 모양이라 번호만 올린다.
        loaded.version = CurrentVersion;

        // 배열이 비었거나 길이가 안 맞으면 짝이 맞는 앞부분만 쓴다 (손으로 고친 파일 대비)
        if (loaded.stoneIds == null || loaded.marks == null)
        {
            return new CampMarkSave();
        }
        int count = Math.Min(loaded.stoneIds.Length, loaded.marks.Length);
        if (loaded.stoneIds.Length != count || loaded.marks.Length != count)
        {
            Array.Resize(ref loaded.stoneIds, count);
            Array.Resize(ref loaded.marks, count);
        }
        return loaded;
    }

    private int IndexOf(int stoneId)
    {
        for (int i = 0; i < stoneIds.Length; i++)
        {
            if (stoneIds[i] == stoneId)
            {
                return i;
            }
        }
        return -1;
    }
}

public static class CampMarkRules
{
    /// <summary>표시 종류 수 (동그라미, 세모, 가위표, 마름모).</summary>
    public const int MarkTypeCount = 4;

    /// <summary>
    /// 돌을 한 번 더 누를 때 다음 표시. 없음 → 1 → 2 → 3 → 4 → 없음 → … 으로 돌아서,
    /// 지우는 것도 같은 키로 된다 (조작을 늘리지 않으려고).
    /// </summary>
    public static int NextMark(int current)
    {
        if (current < 0 || current >= MarkTypeCount)
        {
            return 0;
        }
        return current + 1;
    }
}
