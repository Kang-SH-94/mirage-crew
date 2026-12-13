// =============================================================================
// KnotFence.cs
// 역할: 밧줄 매듭으로 묶인 나무 울타리 문. E를 길게 눌러(약 2.5초) 매듭을 풀면 문이 젖혀 열린다.
//       캠프 출구 문으로 쓸 때는 "모두 모닥불에 모여 출발 초 세기가 끝나야" 풀 수 있다 (lockedByWaypoint).
//       잠겨 있으면 다가갔을 때 어떻게 여는지 안내가 뜬다 (CLAUDE.md 11번: 막는 물체는 여는 법이 보여야 한다).
//       여럿이 할 때는 모두 캠프 깃발에서 출발 준비를 마치면 출발과 함께 매듭이 저절로 풀린다
//       (2026-12-13 사용자: 10초 기다리기 대신 상호작용. 모두 준비했는데 또 2.5초를 누르게 하지 않는다).
//       혼자 하기는 예전처럼 직접 매듭을 푼다 (도착하면 바로 출발해서 풀 수 있게 된다).
// 붙이는 곳: 울타리 문 가운데의 매듭 오브젝트 (맵 빌더가 만든다).
//
// 푸는 동안 다른 사람이 지켜 주는 장면은 몬스터가 들어오면 생긴다. 지금은 푸는 동작만 있다.
// =============================================================================
using UnityEngine;

public class KnotFence : FenceGimmick
{
    [SerializeField, Tooltip("매듭을 푸는 데 걸리는 초 (E를 누르고 있는 시간)")]
    private float untieSeconds = 2.5f;

    [SerializeField, Tooltip("캠프 출구 문이면 그 캠프(모이는 곳). 거기서 출발해야 풀 수 있다. 보통 울타리는 비워 둔다")]
    private RunWaypoint lockedByWaypoint;

    [SerializeField, Tooltip("매듭 묶음 (감김·매듭·늘어진 끈). 푸는 동안 점점 느슨하게 벌어지고 비틀린다")]
    private Transform knotVisual;

    [SerializeField, Tooltip("다 풀 때쯤 매듭이 얼마나 벌어지는지 (1 = 그대로, 1.3 = 30% 커짐)")]
    private float loosenScale = 1.3f;

    [SerializeField, Tooltip("푸는 동안 매듭이 좌우로 비틀리는 각도 (도). 두 손으로 번갈아 당기는 느낌")]
    private float twistDegrees = 10f;

    // 테스트 지적 (2026-12-13): "매듭 풀기 동작은 괜찮은데 시점에 따라서 팔 위치가 이상해지니까 강제 시선 고정도 괜찮은 거 같아"
    [SerializeField, Tooltip("푸는 동안 1인칭 시선을 매듭 쪽으로 모은다 (마우스로 딴 곳을 보면 손이 허공을 비틀어 보였다)")]
    private bool focusViewWhileUntying = true;

    [SerializeField, Tooltip("여럿이 할 때 모두 출발 준비를 마쳐 출발하면 매듭이 저절로 풀린다 (기능 스위치). 끄면 출발 뒤 누군가 직접 푼다")]
    private bool autoOpenOnCrewDepart = true;

    private Vector3 knotBaseScale;
    private Quaternion knotBaseRotation;
    private Vector3 knotBasePosition;
    private bool knotBaseSaved;

    private bool IsLocked => lockedByWaypoint != null && !lockedByWaypoint.HasDeparted;

    public override bool ServerAllowsOpen => !IsOpen && !IsLocked;

    // 누르는 동안: 두 손으로 매듭을 잡고 번갈아 비틀며 당긴다
    protected override ActionPoseKind HoldPose => ActionPoseKind.UntieKnot;

    protected override bool FocusViewWhileHolding => focusViewWhileUntying;

    public override string GetPromptKey(PlayerInteractor who)
    {
        if (!IsLocked)
        {
            return "interact.untie";
        }
        // 사람마다 따로 넘나드는 원정: 느린 대원이 따라오면 풀린다 (깃발 준비는 없다)
        if (lockedByWaypoint.UsesIndividualGate)
        {
            return "interact.fenceLockedGate";
        }
        // 여럿이면 "모두 깃발에서 출발 준비하면 풀려요", 혼자면 예전 안내
        return Director != null && Director.IsCrewPlay ? "interact.fenceLockedCrew" : "interact.fenceLocked";
    }

    // Start가 아니라 Awake: FenceDirector가 시작할 때 울타리를 꺼 두므로(enabled = false) Start는 불리지 않을 수 있다.
    // Awake는 스크립트가 꺼져 있어도 오브젝트가 켜질 때 한 번 불린다.
    private void Awake()
    {
        if (lockedByWaypoint != null)
        {
            lockedByWaypoint.Departed += HandleWaypointDeparted;
        }
    }

    protected override void OnDestroy()
    {
        base.OnDestroy();
        if (lockedByWaypoint != null)
        {
            lockedByWaypoint.Departed -= HandleWaypointDeparted;
        }
    }

    // 이 캠프에서 출발했다 (모든 PC에서 불린다). 여럿이면 방장 PC가 매듭을 열고 모두에게 알린다.
    // 참가자 PC에서는 ServerOpenByRun이 아무 일도 안 하고, 방장의 "열렸다" 알림으로 열린다.
    private void HandleWaypointDeparted()
    {
        if (autoOpenOnCrewDepart && Director != null && Director.IsCrewPlay && !IsOpen)
        {
            Director.ServerOpenByRun(FenceId);
        }
    }

    public override bool CanInteract(PlayerInteractor who)
    {
        // 잠겨 있어도 true: 안내 글자("모두 모이면 풀 수 있어요")를 보여 주려고. 눌러도 아무 일이 없다.
        return !IsOpen && who.CarriedRelic == null;
    }

    public override float Progress01 => Actor != null ? Mathf.Clamp01(HoldTime / untieSeconds) : -1f;

    public override void BeginInteraction(PlayerInteractor who)
    {
        if (IsLocked)
        {
            who.FinishInteraction(this);
            return;
        }
        BeginHold(who);
    }

    private void Update()
    {
        if (!TickHold(Time.deltaTime))
        {
            ResetKnotVisual(); // 손을 뗐다: 매듭이 다시 조여지고, 처음부터 다시 풀어야 한다
            EndHold();
            return;
        }
        ShowLoosening(Mathf.Clamp01(HoldTime / untieSeconds));
        if (HoldTime >= untieSeconds)
        {
            ResetKnotVisual();
            EndHold();
            Director.RequestOpen(FenceId);
        }
    }

    protected override void OnHoldCancelled()
    {
        ResetKnotVisual();
    }

    // 푸는 정도(0~1)에 따라 매듭을 벌리고, 번갈아 당기듯 좌우로 비튼다. 누르는 동안에만 불린다.
    private void ShowLoosening(float progress)
    {
        if (knotVisual == null)
        {
            return;
        }
        if (!knotBaseSaved)
        {
            knotBaseScale = knotVisual.localScale;
            knotBaseRotation = knotVisual.localRotation;
            knotBasePosition = knotVisual.localPosition;
            knotBaseSaved = true;
        }
        float widen = Mathf.Lerp(1f, loosenScale, progress);
        knotVisual.localScale = new Vector3(knotBaseScale.x * widen, knotBaseScale.y, knotBaseScale.z * widen);
        float twist = Mathf.Sin(HoldTime * 9f) * twistDegrees * (0.3f + 0.7f * progress);
        knotVisual.localRotation = knotBaseRotation * Quaternion.Euler(0f, twist, 0f);
        knotVisual.localPosition = knotBasePosition + Vector3.down * (0.04f * progress); // 느슨해지며 살짝 처진다
    }

    private void ResetKnotVisual()
    {
        if (knotVisual == null || !knotBaseSaved)
        {
            return;
        }
        knotVisual.localScale = knotBaseScale;
        knotVisual.localRotation = knotBaseRotation;
        knotVisual.localPosition = knotBasePosition;
    }
}
