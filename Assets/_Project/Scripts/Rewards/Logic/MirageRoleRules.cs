// =============================================================================
// MirageRoleRules.cs
// 역할: 신기루 역할의 숫자 모음(나올 확률, 승리 목표, 이겼을 때 기여도)과 판정 계산.
//       누가 신기루가 될지 고르기, 승리 조건 고르기, 판 끝에 이겼는지 판정하기.
// 붙이는 곳: 직접 붙이지 않는다. MirageRoleAuthority의 Inspector 안에 묶음으로 보인다.
//
// 숨겨진 정보다 (CLAUDE.md 7번): 이 계산은 혼자 하기·방장 PC의 서버 역할만 한다.
// 자동 테스트: Tests/EditMode/MirageRoleRulesTests.cs
// 고를 때만 Random을 만든다 (판에 한 번). 판정은 새 메모리를 만들지 않는다.
// =============================================================================
using System;
using UnityEngine;

[Serializable]
public class MirageRoleRules
{
    public const int NoMirage = -1;

    [SerializeField, Range(0f, 1f), Tooltip("4명 이상 판에서 신기루가 나올 확률. 기획서 예: 60%. 없을 수도 있어야 '누가 신기루지?'만큼 '신기루가 있긴 해?'도 의심하게 된다")]
    private float appearChance = 0.6f;

    [SerializeField, Min(0), Tooltip("'팀 골드 부족' 조건: 신기루를 뺀 대원 한 명당 이만큼. 합이 (사람 수 x 이 값)보다 적으면 신기루 승리")]
    private int teamGoldPerPerson = 60;

    [SerializeField, Min(1), Tooltip("'유물 부족' 조건: 야영지까지 옮긴 유물이 이 개수보다 적으면 신기루 승리")]
    private int relicTarget = 2;

    [SerializeField, Min(0), Tooltip("신기루가 이기면 판 끝에 더하는 기여도 (비밀 의뢰 성공 40보다 크게: 숨어서 해낸 일의 보상)")]
    private int winContribution = 60;

    public float AppearChance => appearChance;
    public int TeamGoldPerPerson => teamGoldPerPerson;
    public int RelicTarget => relicTarget;
    public int WinContribution => winContribution;

    public MirageRoleRules()
    {
    }

    // 자동 테스트용
    public MirageRoleRules(float appearChance, int teamGoldPerPerson, int relicTarget, int winContribution)
    {
        this.appearChance = appearChance;
        this.teamGoldPerPerson = teamGoldPerPerson;
        this.relicTarget = relicTarget;
        this.winContribution = winContribution;
    }

    /// <summary>
    /// 신기루가 될 칸을 고른다. 확률에 떨어지면 NoMirage(-1). 방에 있는 칸 중에서 고르게 하나.
    /// condition: 고른 승리 조건 (신기루가 없으면 None).
    /// </summary>
    public int PickMirage(int seed, bool[] activeSlots, out MirageWinCondition condition)
    {
        condition = MirageWinCondition.None;
        int activeCount = 0;
        for (int i = 0; i < activeSlots.Length; i++)
        {
            if (activeSlots[i])
            {
                activeCount++;
            }
        }
        System.Random random = new System.Random(seed);
        // 확률을 먼저 굴리고, 그 다음 사람과 조건을 고른다 (순서를 바꾸면 같은 씨앗의 결과가 바뀐다)
        if (activeCount == 0 || random.NextDouble() >= appearChance)
        {
            return NoMirage;
        }
        int pick = random.Next(0, activeCount);
        condition = (MirageWinCondition)random.Next(1, 5); // 1~4
        for (int slot = 0; slot < activeSlots.Length; slot++)
        {
            if (!activeSlots[slot])
            {
                continue;
            }
            if (pick == 0)
            {
                return slot;
            }
            pick--;
        }
        return NoMirage; // 여기 올 일은 없다
    }

    /// <summary>
    /// 판 끝(탈출) 신기루 승리 판정.
    /// activeSlots: 방에 있는 칸. escaped: 칸마다 살아서 탈출했는지. pockets: 칸마다 골드. relicsDelivered: 야영지까지 옮긴 유물 수.
    /// </summary>
    public bool HasMirageWon(MirageWinCondition condition, int mirageSlot, bool[] activeSlots, bool[] escaped, int[] pockets, int relicsDelivered)
    {
        if (mirageSlot < 0 || mirageSlot >= activeSlots.Length || !activeSlots[mirageSlot])
        {
            return false;
        }
        int others = 0;
        int othersEscaped = 0;
        int othersGold = 0;
        int richestOther = int.MinValue;
        for (int slot = 0; slot < activeSlots.Length; slot++)
        {
            if (!activeSlots[slot] || slot == mirageSlot)
            {
                continue;
            }
            others++;
            if (escaped[slot])
            {
                othersEscaped++;
            }
            othersGold += pockets[slot];
            if (pockets[slot] > richestOther)
            {
                richestOther = pockets[slot];
            }
        }
        switch (condition)
        {
            case MirageWinCondition.FewEscape:
                return others > 0 && othersEscaped * 2 <= others;
            case MirageWinCondition.TeamGoldLow:
                return othersGold < teamGoldPerPerson * others;
            case MirageWinCondition.FewRelics:
                return relicsDelivered < relicTarget;
            case MirageWinCondition.MirageRichest:
                return others == 0 || pockets[mirageSlot] > richestOther; // 같으면 1등이 아니다
            default:
                return false;
        }
    }

    /// <summary>카드에 보여 줄 조건 숫자 (번역표 {0} 자리). 숫자가 필요 없는 조건은 0.</summary>
    public int TargetFor(MirageWinCondition condition)
    {
        switch (condition)
        {
            case MirageWinCondition.TeamGoldLow: return teamGoldPerPerson;
            case MirageWinCondition.FewRelics: return relicTarget;
            default: return 0;
        }
    }
}
