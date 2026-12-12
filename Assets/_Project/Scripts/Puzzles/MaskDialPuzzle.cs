// =============================================================================
// MaskDialPuzzle.cs  (서버 역할)
// 역할: 유적 "가면 무늬 맞추기" 퍼즐의 판정. 정답을 정하고, 각 사람에게 보여 줄 석판 힌트를 보내고,
//       다이얼이 정답과 같아지면 사당 돌문을 연다.
//       환각에 걸린 사람에게는 무늬 2개가 다른 힌트를 보낸다 → 둘이 본 힌트가 다르면 말로 맞춰 봐야 한다.
// 붙이는 곳: 빈 오브젝트 "MaskDialPuzzle". 유적 빌더가 만들고, 지역 테스트 맵 도구가 환각 시스템을 연결한다.
//
// 숨겨진 정보 (CLAUDE.md 7번): 정답과 "누가 환각인지"는 이 스크립트만 안다. 석판(화면 쪽)은 받은 무늬만 보여 준다.
//   정답은 Inspector 칸이 아니라 실행 중에만 있는 private 값이라 씬 파일에도 남지 않는다.
// 멀티플레이: 지금은 이 PC 플레이어의 석판에만 보낸다. 참가자마다 따로 보내는 것은 LATER.md.
// =============================================================================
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

    [SerializeField, Tooltip("0이 아니면 이 번호로 정답을 정한다 (테스트용). 0이면 판마다 무작위")]
    private int fixedSeed;

    private int[] answer;
    private int[] dialValues;
    private System.Random random;
    private bool solved;

    public bool IsSolved => solved;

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

    // 각 사람에게 보여 줄 힌트를 정해서 보낸다. 지금은 이 PC 플레이어 한 사람.
    private void SendHints()
    {
        if (localTablet == null || answer == null)
        {
            return;
        }
        bool seesFalseHint = hallucination != null && hallucination.IsLocalPlayerHallucinating;
        localTablet.ShowSymbols(seesFalseHint ? MaskDialRules.MakeFalseHint(answer, random) : answer);
    }

    /// <summary>다이얼이 한 칸 다 돌아갔을 때 MaskDial이 부른다.</summary>
    public void OnDialTurned()
    {
        if (solved || dials == null)
        {
            return;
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
        if (door != null)
        {
            door.Open();
        }
    }
}
