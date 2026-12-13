// =============================================================================
// MaskDial.cs
// 역할: 사당 앞 돌 가면 다이얼 하나. E를 누르면 한 칸(90도) 돌아가고, 맨 위(홈 표시 아래)에 온 무늬가 "고른 무늬"다.
// 붙이는 곳: 다이얼 원판 오브젝트. 무늬 4개는 원판의 자식으로 위·오른쪽·아래·왼쪽에 붙어 있어 같이 돈다.
//            유적 빌더가 만들고, MaskDialPuzzle(서버 역할)이 다이얼 값을 받아 정답인지 본다.
//
// 다이얼 값은 모두에게 똑같이 보이는 공개 정보다 (숨길 것은 석판 힌트 쪽). 그래서 화면 쪽이 직접 들고 있어도 된다.
// =============================================================================
using UnityEngine;

public class MaskDial : Interactable
{
    [SerializeField, Tooltip("이 다이얼이 몇 번째 칸인지 (0부터, 보는 사람 왼쪽부터)")]
    private int slotIndex;

    [SerializeField, Tooltip("값을 알려 줄 퍼즐 (서버 역할)")]
    private MaskDialPuzzle puzzle;

    [SerializeField, Tooltip("한 칸 돌아가는 데 걸리는 시간 (초)")]
    private float turnSeconds = 0.35f;

    [SerializeField, Tooltip("돌리는 사람이 서는 곳 (다이얼 앞)")]
    private Transform standPoint;

    [SerializeField, Tooltip("여럿이 할 때 다이얼 값을 방장과 맞추는 동기화 (없으면 이 PC만 돈다)")]
    private RuinsPuzzleSync sync;

    private int symbol;          // 지금 맨 위에 있는 무늬 번호 (0~3)
    private float turnProgress;  // 0~1, 돌아가는 중
    private Quaternion fromRotation;
    private Quaternion toRotation;
    private PlayerInteractor turner;

    public int Symbol => symbol;
    public int SlotIndex => slotIndex;

    private void Awake()
    {
        enabled = false; // 돌아가는 동안만 Update
    }

    public override string GetPromptKey(PlayerInteractor who)
    {
        return "interact.turnDial";
    }

    public override bool CanInteract(PlayerInteractor who)
    {
        // 돌아가는 중이거나, 짐을 안고 있거나(두 손이 바쁘다), 이미 풀린 퍼즐이면 못 돌린다
        return turner == null && who.CarriedRelic == null && (puzzle == null || !puzzle.IsSolved);
    }

    public override void BeginInteraction(PlayerInteractor who)
    {
        turner = who;
        Vector3 stand = standPoint != null ? standPoint.position : who.transform.position;
        who.BeginAction(standPoint != null, stand, transform.position);
        if (who.Pose != null)
        {
            who.Pose.SetPose(ActionPoseKind.TurnDial, transform); // 한 손으로 잡고 손목을 비틀어 돌린다
        }

        // 원판을 자기 앞쪽 축(z) 기준으로 90도 돌린다.
        // 무늬 i는 원판 위에서 "위에서 시계 방향 i*90도" 자리에 붙어 있어서, 90도씩 돌리면 0→1→2→3 순서로 맨 위에 온다.
        StartTurnTo(MaskDialRules.NextSymbol(symbol));
        if (sync != null)
        {
            // 여럿이 할 때: 방장에게 알린다. 참가자 PC는 내 화면을 먼저 돌리고(기다리지 않게) 방장 결과로 맞춘다.
            sync.ReportDialTurned(slotIndex, symbol);
        }
    }

    /// <summary>
    /// 방장이 정한 무늬로 맞춘다 (사람 손 없이 원판만 돈다). 이미 그 무늬면 아무 일도 없다.
    /// 참가자 PC가 남이 돌린 다이얼을 보거나, 방장 PC가 참가자의 부탁으로 돌릴 때 쓴다.
    /// </summary>
    public void ApplySymbol(int newSymbol)
    {
        if (newSymbol == symbol || newSymbol < 0 || newSymbol >= MaskDialRules.SymbolCount)
        {
            return;
        }
        StartTurnTo(newSymbol);
    }

    // 원판을 newSymbol 자리까지 돌리기 시작한다. 돌아가는 중에 또 불려도 지금 각도에서 이어서 돈다.
    private void StartTurnTo(int newSymbol)
    {
        symbol = newSymbol;
        AudioDirector.PlaySfx(SfxNames.DialTurn, transform.position);
        fromRotation = transform.localRotation;
        toRotation = Quaternion.Euler(0f, 0f, symbol * 90f);
        turnProgress = 0f;
        enabled = true;
    }

    public override void Interrupt(PlayerInteractor who)
    {
        // 맞아도 다이얼은 끝까지 돈다 (돌은 이미 손을 떠났다). 사람만 풀어 준다.
        ReleaseTurner();
    }

    private void Update()
    {
        turnProgress = Mathf.MoveTowards(turnProgress, 1f, Time.deltaTime / turnSeconds);
        transform.localRotation = Quaternion.Slerp(fromRotation, toRotation, Mathf.SmoothStep(0f, 1f, turnProgress));
        if (turnProgress < 1f)
        {
            return;
        }
        enabled = false;
        ReleaseTurner();
        if (puzzle != null)
        {
            puzzle.OnDialTurned();
        }
    }

    private void ReleaseTurner()
    {
        if (turner == null)
        {
            return;
        }
        if (turner.Pose != null)
        {
            turner.Pose.ClearPose();
        }
        turner.FinishInteraction(this);
        turner = null;
    }
}
