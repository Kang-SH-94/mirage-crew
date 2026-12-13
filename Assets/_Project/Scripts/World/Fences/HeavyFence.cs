// =============================================================================
// HeavyFence.cs
// 역할: 통나무를 엮은 무거운 울타리 판. 혼자서는 못 들고, 두 사람이 동시에 E를 누르고 있어야 들어 올려 연다 (협동).
//       혼자 하기(방 인원 1명)에서는 처음부터 생기지 않는다: 쓰러진 판만 땅에 놓여 있고 길은 열려 있다.
// 붙이는 곳: 울타리 가운데 손잡이 오브젝트 (맵 빌더가 만든다).
//
// 누가 들고 있는지는 FenceDirector(방장 PC)가 센다. 이 PC는 "나 들고 있어요 / 놓았어요"만 알린다.
// =============================================================================
using UnityEngine;

public class HeavyFence : FenceGimmick
{
    [SerializeField, Tooltip("혼자일 때 대신 보이는 모양 (땅에 쓰러진 판). 길은 막지 않는다")]
    private GameObject soloParts;

    private bool coopActive;

    // 누르는 동안: 두 손으로 받쳐 힘주어 밀어 올린다
    protected override ActionPoseKind HoldPose => ActionPoseKind.LiftHeavy;

    public override string GetPromptKey(PlayerInteractor who)
    {
        return "interact.liftTogether";
    }

    public override bool CanInteract(PlayerInteractor who)
    {
        return coopActive && !IsOpen && who.CarriedRelic == null;
    }

    // 진행 막대 대신 "버티는 중" 표시: 막대를 반쯤 채워 둔다 (다른 사람이 같이 들면 열린다)
    public override float Progress01 => Actor != null ? 0.5f : -1f;

    public override void RefreshCoopAvailability(bool active)
    {
        coopActive = active;
        if (IsOpen)
        {
            return;
        }
        // 협동 울타리는 혼자일 때 생기지 않는다 (CLAUDE.md 11번). 그 자리엔 쓰러진 판만.
        SetClosedPartsVisible(active);
        if (soloParts != null && soloParts.activeSelf == active)
        {
            soloParts.SetActive(!active);
        }
        if (!active && Actor != null)
        {
            Interrupt(Actor);
        }
    }

    public override void BeginInteraction(PlayerInteractor who)
    {
        BeginHold(who);
        Director.RequestHeavyHold(FenceId, true);
    }

    private void Update()
    {
        if (!TickHold(Time.deltaTime))
        {
            Director.RequestHeavyHold(FenceId, false);
            EndHold();
        }
    }

    protected override void OnHoldCancelled()
    {
        if (Actor != null)
        {
            Director.RequestHeavyHold(FenceId, false);
        }
    }

    protected override void OnOpened()
    {
        if (soloParts != null)
        {
            soloParts.SetActive(false);
        }
    }
}
