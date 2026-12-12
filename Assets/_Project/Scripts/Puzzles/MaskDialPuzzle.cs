// =============================================================================
// MaskDialPuzzle.cs  (서버 역할)
// 역할: 유적 "가면 무늬 맞추기" 퍼즐의 판정. 정답을 정하고, 각 사람에게 보여 줄 석판 힌트를 보내고,
//       다이얼이 정답과 같아지면 사당 돌문을 연다.
//       환각에 걸린 사람에게는 무늬 2개가 다른 힌트를 보낸다 → 둘이 본 힌트가 다르면 말로 맞춰 봐야 한다.
// 붙이는 곳: 빈 오브젝트 "MaskDialPuzzle". 유적 빌더가 만들고, 지역 테스트 맵 도구가 환각 시스템을 연결한다.
//
// 숨겨진 정보 (CLAUDE.md 7번): 정답과 "누가 환각인지"는 이 스크립트만 안다. 석판(화면 쪽)은 받은 무늬만 보여 준다.
//   정답은 Inspector 칸이 아니라 실행 중에만 있는 private 값이라 씬 파일에도 남지 않는다.
// 멀티플레이: 정답과 판정은 방장(혼자 하기 포함) PC의 이 스크립트만 한다. 참가자 PC는 판정하지 않고,
//   방장이 RuinsPuzzleSync를 통해 보내 주는 자기 힌트와 다이얼 무늬, 문 열림만 보여 준다.
// =============================================================================
using System.Collections.Generic;
using UnityEngine;

public class MaskDialPuzzle : MonoBehaviour
{
    [SerializeField, Tooltip("가면 다이얼들 (보는 사람 왼쪽부터 0, 1, 2)")]
    private MaskDial[] dials;

    [SerializeField, Tooltip("이 PC 플레이어 화면의 힌트 석판")]
    private PuzzleHintTablet localTablet;

    [SerializeField, Tooltip("다 맞추면 열릴 사당 돌문")]
    private SlidingStoneDoor door;

    [SerializeField, Tooltip("환각 서버 역할. 누가 환각에 걸렸는지 물어본다 (없으면 모두 진짜 힌트)")]
    private HallucinationAuthority hallucination;

    [SerializeField, Tooltip("여럿이 할 때 방장과 맞추는 동기화 (없으면 혼자 하기처럼 이 PC가 판정한다)")]
    private RuinsPuzzleSync sync;

    [SerializeField, Tooltip("0이 아니면 이 번호로 정답을 정한다 (테스트용). 0이면 판마다 무작위")]
    private int fixedSeed;

    private int[] answer;
    private int[] dialValues;
    private System.Random random;
    private bool solved;
    // 사람마다 이번 지역에 보여 준 틀린 힌트. 같은 사람에게 힌트를 여러 번 보내도(들어올 때, 상태 요청 때) 같은 무늬가 가게 한다.
    // 지역이 새로 시작되면(환각이 다시 정해지면) 비운다.
    private readonly Dictionary<ulong, int[]> falseHints = new Dictionary<ulong, int[]>(8);

    public bool IsSolved => solved;

    // 참가자 PC면 판정·힌트를 하지 않는다 (방장 결과를 받는다)
    private bool IsClientMode => sync != null && sync.IsClientMode;

    private void Awake()
    {
        int seed = fixedSeed != 0 ? fixedSeed : HallucinationAuthority.NewRandomSeed();
        random = new System.Random(seed);
        answer = MaskDialRules.PickAnswer(random);
        dialValues = new int[MaskDialRules.SlotCount];
    }

    private void OnEnable()
    {
        if (hallucination != null)
        {
            // 지역이 시작되면 환각이 새로 정해지므로 힌트도 다시 보낸다
            hallucination.RegionStarted += SendHints;
        }
    }

    private void OnDisable()
    {
        if (hallucination != null)
        {
            hallucination.RegionStarted -= SendHints;
        }
    }

    private void Start()
    {
        // 환각 서버 역할이 Start에서 지역을 시작하면 위의 알림으로 또 보낸다. 없을 때를 위해 한 번 보낸다.
        SendHints();
    }

    // 각 사람에게 보여 줄 힌트를 정해서 보낸다. 이 PC(방장·혼자) 석판은 직접, 참가자들은 동기화를 통해 각자에게.
    private void SendHints()
    {
        if (IsClientMode || answer == null)
        {
            return; // 참가자 PC는 방장이 보낸 힌트만 보여 준다 (이 PC가 뽑은 정답은 쓰지 않는다)
        }
        falseHints.Clear(); // 새 지역: 환각이 다시 정해졌으니 틀린 힌트도 새로 뽑는다
        if (localTablet != null)
        {
            localTablet.ShowSymbols(ServerHintFor(HallucinationAuthority.LocalPlayerKey));
        }
        if (sync != null)
        {
            sync.ServerSendHintsToAll();
        }
    }

    /// <summary>방장: 이 사람(playerKey)이 석판에서 볼 무늬. 환각에 걸렸으면 무늬 2개가 틀린 힌트.</summary>
    public int[] ServerHintFor(ulong playerKey)
    {
        bool seesFalseHint = hallucination != null && hallucination.ServerIsHallucinating(playerKey);
        if (!seesFalseHint)
        {
            return answer;
        }
        if (!falseHints.TryGetValue(playerKey, out int[] hint))
        {
            hint = MaskDialRules.MakeFalseHint(answer, random);
            falseHints[playerKey] = hint;
        }
        return hint;
    }

    /// <summary>참가자 PC: 방장이 보낸 내 힌트를 석판에 보여 준다.</summary>
    public void ShowReceivedHint(int[] symbols)
    {
        if (localTablet != null)
        {
            localTablet.ShowSymbols(symbols);
        }
    }

    /// <summary>슬롯 번호로 다이얼을 찾는다 (없으면 null).</summary>
    public MaskDial GetDial(int slot)
    {
        if (dials == null || slot < 0 || slot >= dials.Length)
        {
            return null;
        }
        return dials[slot];
    }

    /// <summary>지금 다이얼 무늬들 (새로 들어온 사람에게 보낼 상태). 일이 생길 때만 불리므로 새 배열을 만들어도 된다.</summary>
    public int[] GetDialSymbols()
    {
        int count = dials != null ? dials.Length : 0;
        int[] symbols = new int[count];
        for (int i = 0; i < count; i++)
        {
            symbols[i] = dials[i] != null ? dials[i].Symbol : 0;
        }
        return symbols;
    }

    /// <summary>사당 문이 열렸다 (참가자 PC는 방장 알림으로). 다이얼을 더 못 돌리게 한다.</summary>
    public void MarkSolved()
    {
        solved = true;
    }

    /// <summary>다이얼이 한 칸 다 돌아갔을 때 MaskDial이 부른다.</summary>
    public void OnDialTurned()
    {
        if (solved || dials == null || IsClientMode)
        {
            return; // 참가자 PC는 판정하지 않는다
        }
        for (int i = 0; i < dials.Length && i < dialValues.Length; i++)
        {
            dialValues[i] = dials[i] != null ? dials[i].Symbol : -1;
        }
        if (!MaskDialRules.IsSolved(dialValues, answer))
        {
            return;
        }
        solved = true;
        AudioDirector.PlaySfx(SfxNames.PuzzleSolved, transform.position, 0.8f);
        if (sync != null)
        {
            sync.ServerOpenDoor(RuinsPuzzleSync.ShrineDoorId); // 모두의 화면에서 열린다
        }
        else if (door != null)
        {
            door.Open();
        }
    }
}
