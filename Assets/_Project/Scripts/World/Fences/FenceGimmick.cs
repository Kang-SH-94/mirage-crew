// =============================================================================
// FenceGimmick.cs
// 역할: "길을 막는 울타리 기믹"의 공통 틀. 매듭 울타리, 무거운 울타리, 썩은 울타리가 이걸 물려받는다.
//       닫힌 모양(막는 충돌체 포함)과 열린 모양을 바꿔 끼우고, E를 길게 누르는 공통 동작을 맡는다.
// 붙이는 곳: 직접 붙이지 않는다. KnotFence / HeavyFence / BreakableFence를 울타리의 "손잡는 곳" 오브젝트에 붙인다.
//            (PlayerInteractor는 이 오브젝트 위치와의 거리로 고르므로, 울타리 가운데 손잡이 자리에 둔다)
//
// 열리는 것은 이 PC가 정하지 않는다. 동작을 다 하면 FenceDirector에 "열어 주세요"를 부탁하고,
// 혼자 하기·방장 PC의 FenceDirector가 판정해서 모두에게 "열렸다"를 알린다 (CLAUDE.md 7번).
// =============================================================================
using UnityEngine;

public abstract class FenceGimmick : Interactable
{
    [Header("모양 (맵 빌더가 채운다)")]
    [SerializeField, Tooltip("닫혀 있을 때 보이는 울타리 + 길을 막는 충돌체. 열리면 꺼진다")]
    private GameObject closedParts;

    [SerializeField, Tooltip("열린 뒤 보이는 모양 (젖혀진 문, 들어 올려 세운 판, 부서진 나무 조각). 없으면 비워 둔다")]
    private GameObject openParts;

    [SerializeField, Tooltip("두 손이 잡는 곳 (매듭, 손잡이 막대)")]
    private Transform grip;

    protected FenceDirector Director { get; private set; }
    public int FenceId { get; private set; } = -1;
    public bool IsOpen { get; private set; }

    // 길게 누르기 공통 값
    protected PlayerInteractor Actor { get; private set; }
    protected float HoldTime { get; private set; }

    /// <summary>FenceDirector가 시작할 때 번호를 매겨 준다.</summary>
    public void Setup(FenceDirector director, int fenceId)
    {
        Director = director;
        FenceId = fenceId;
        enabled = false; // 누르는 동안에만 Update를 돌린다
    }

    /// <summary>서버 판정: 지금 열어도 되는지. 기본은 "아직 닫혀 있으면". 캠프 문처럼 조건이 있으면 바꾼다.</summary>
    public virtual bool ServerAllowsOpen => !IsOpen;

    /// <summary>부수면 나무 조각을 주는 울타리인지 (BreakableFence만 true).</summary>
    public virtual bool GivesWood => false;

    /// <summary>
    /// 누르는 동안 몸이 하는 동작 (CLAUDE.md 11번: 상호작용마다 맞는 손·몸 동작).
    /// 매듭은 비틀어 풀기, 무거운 판은 밀어 올리기, 썩은 판은 발로 차기. 각 울타리가 바꾼다.
    /// </summary>
    protected virtual ActionPoseKind HoldPose => ActionPoseKind.TwoHandGrip;

    // 누르는 동안 1인칭 시선을 손잡이(grip) 쪽으로 모을지. 손 자세가 "그곳을 보고 있다"고 가정하는 행동만 켠다 (매듭 풀기).
    protected virtual bool FocusViewWhileHolding => false;

    // 시선을 모아 준 카메라 (내 화면 카메라). 처음 쓸 때 한 번 찾는다.
    private PlayerCameraController focusedView;

    /// <summary>방 인원이 바뀔 때 FenceDirector가 부른다. 협동 울타리는 혼자일 때 생기지 않는다.</summary>
    public virtual void RefreshCoopAvailability(bool coopActive)
    {
    }

    /// <summary>모든 PC: FenceDirector가 "열렸다"고 알릴 때. 모양을 바꾼다.</summary>
    public void ApplyOpened()
    {
        if (IsOpen)
        {
            return;
        }
        IsOpen = true;
        AudioDirector.PlaySfx(SfxNames.FenceBreak, transform.position);
        EndHold();
        if (closedParts != null)
        {
            closedParts.SetActive(false);
        }
        if (openParts != null)
        {
            openParts.SetActive(true);
        }
        OnOpened();
    }

    /// <summary>판을 처음부터 다시 할 때 (남의 방에 들어갈 때 등): 다시 닫는다.</summary>
    public void ApplyReset()
    {
        IsOpen = false;
        EndHold();
        if (closedParts != null)
        {
            closedParts.SetActive(true);
        }
        if (openParts != null)
        {
            openParts.SetActive(false);
        }
        OnReset();
    }

    protected virtual void OnOpened()
    {
    }

    protected virtual void OnReset()
    {
    }

    protected void SetClosedPartsVisible(bool visible)
    {
        if (closedParts != null && closedParts.activeSelf != visible)
        {
            closedParts.SetActive(visible);
        }
    }

    // ---------------------------------------------------------------- 길게 누르기 공통

    /// <summary>누르기 시작: 제자리에 서서 손잡이를 두 손으로 잡는다.</summary>
    protected void BeginHold(PlayerInteractor who)
    {
        Actor = who;
        HoldTime = 0f;
        enabled = true;
        Vector3 target = grip != null ? grip.position : transform.position;
        who.BeginAction(false, Vector3.zero, target);
        if (who.Pose != null && grip != null)
        {
            who.Pose.SetPose(HoldPose, grip, 0.25f);
        }
        // PlayerInteractor는 내 대원에만 있으므로 화면 카메라 = 이 사람의 눈이다
        if (FocusViewWhileHolding && Camera.main != null && Camera.main.TryGetComponent(out focusedView))
        {
            focusedView.BeginActionFocus(target);
        }
    }

    /// <summary>
    /// 매 프레임 부른다. E를 계속 누르고 있으면 시간을 쌓고 true, 손을 떼면 false (그때는 EndHold를 부른다).
    /// </summary>
    protected bool TickHold(float deltaTime)
    {
        if (Actor == null || !Actor.IsInteractHeld)
        {
            return false;
        }
        HoldTime += deltaTime;
        return true;
    }

    /// <summary>누르기를 끝낸다: 손을 놓고 다시 걸을 수 있게.</summary>
    protected void EndHold()
    {
        enabled = false;
        if (focusedView != null)
        {
            focusedView.EndActionFocus(); // 끝·손 뗌·맞음(Interrupt) 모두 여기를 지나므로 시선이 묶인 채 남지 않는다
            focusedView = null;
        }
        if (Actor == null)
        {
            return;
        }
        if (Actor.Pose != null)
        {
            Actor.Pose.ClearPose();
        }
        PlayerInteractor who = Actor;
        Actor = null;
        HoldTime = 0f;
        who.FinishInteraction(this);
    }

    // 누르는 도중 울타리가 사라지면(지역 언로드 등) 시선이 묶인 채 남지 않게 풀어 준다.
    // protected virtual: 물려받은 울타리(KnotFence)가 자기 정리를 더할 수 있게 (base.OnDestroy()를 꼭 부른다).
    protected virtual void OnDestroy()
    {
        if (focusedView != null)
        {
            focusedView.EndActionFocus();
        }
    }

    /// <summary>맞거나 쓰러지면 하던 일을 멈춘다.</summary>
    public override void Interrupt(PlayerInteractor who)
    {
        OnHoldCancelled();
        EndHold();
    }

    protected virtual void OnHoldCancelled()
    {
    }
}
