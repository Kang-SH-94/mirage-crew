// =============================================================================
// TwoHandState.cs
// 역할: 내 대원이 지금 "두 손 동작" 중인지 알려 준다 (상자 열기, 유물 안기, 매듭, 무거운 울타리, 발차기, 사다리).
//       랜턴(왼손)과 돌(오른손)은 이 동안 허리띠·가방에 들어가고, 단축키 칸은 어두워지며 "두 손 사용 중"이 뜬다.
// 붙이는 곳: 플레이어 오브젝트 (MonsterSystemBuilder가 붙인다). LanternRaise, StoneThrower, HotbarView가 읽는다.
//
// 판단은 엔진 없는 HandUseRules가 한다. 여기서는 값을 모아 전달만 한다.
// 성능: Update에서 이미 찾아 둔 참조의 값만 읽는다. 할당 없음. 바뀔 때만 알림을 보낸다.
// =============================================================================
using System;
using UnityEngine;

public class TwoHandState : MonoBehaviour
{
    [SerializeField, Tooltip("몸 동작 자세 (Visual의 CharacterActionPose). 비워 두면 시작할 때 자식에서 찾는다")]
    private CharacterActionPose actionPose;

    [SerializeField, Tooltip("사다리 타는 중인지 읽는 이동 스크립트. 비워 두면 같은 오브젝트에서 찾는다")]
    private PlayerMovement movement;

    [SerializeField, Tooltip("유물을 안고 있는지 읽는 상호작용 스크립트. 비워 두면 같은 오브젝트에서 찾는다")]
    private PlayerInteractor interactor;

    /// <summary>지금 두 손이 다 묶였나.</summary>
    public bool IsTwoHanded { get; private set; }

    /// <summary>두 손 동작이 시작되거나 끝났을 때 (true = 시작).</summary>
    public event Action<bool> Changed;

    private void Start()
    {
        if (actionPose == null) actionPose = GetComponentInChildren<CharacterActionPose>();
        if (movement == null) movement = GetComponent<PlayerMovement>();
        if (interactor == null) interactor = GetComponent<PlayerInteractor>();
    }

    private void Update()
    {
        bool poseActive = actionPose != null && actionPose.IsActive;
        int poseKind = poseActive ? (int)actionPose.CurrentKind : 0;
        bool busy = HandUseRules.AreBothHandsBusy(poseActive, poseKind,
            movement != null && movement.IsClimbing,
            interactor != null && interactor.CarriedRelic != null);
        if (busy != IsTwoHanded)
        {
            IsTwoHanded = busy;
            Changed?.Invoke(busy);
        }
    }
}
