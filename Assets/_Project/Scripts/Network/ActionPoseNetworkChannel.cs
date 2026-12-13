// =============================================================================
// ActionPoseNetworkChannel.cs
// 역할: 내 행동 자세(상자 열기, 줍기, 매듭 풀기, 무거운 판 들기, 발차기, 원판 돌리기, 유물 안기)를
//       다른 사람 화면의 내 대원도 똑같이 하게 전한다.
//       예전에는 남의 대원이 상자 앞에 서서 꼿꼿이 서 있기만 해서, 누가 무엇을 하는지 뒤에서 알 수 없었다.
//       (CLAUDE.md 11번: "동작은 뒤에서 봐도 무엇을 하는지 대략 알 수 있어야 한다")
//       사다리에 있는지도 따로 보낸다 (팔다리를 번갈아 뻗는 사다리 자세).
// 붙이는 곳: 네트워크 대원 프리팹 NetworkCrewAvatar (NetworkSetupBuilder가 붙인다).
//   - 내 대원(주인): 내 플레이어의 CharacterActionPose를 읽어서, 바뀔 때만 변수(NetworkVariable)에 쓴다.
//   - 남의 대원: 그 변수를 받아 Visual의 CharacterActionPose에 같은 자세를 건다. 손이 닿을 곳은 보이지 않는 점(PoseTarget)으로 옮긴다.
//
// 심리전: 행동 "종류"와 손이 닿는 자리만 보낸다. 상자 안 내용물·금액 같은 숨은 정보는 보내지 않는다.
//         남이 상자를 여는 모습은 보이지만, 무엇을 얻었는지는 그 사람만 안다 (의심하고 물어볼 거리).
// 통신량: 행동이 바뀔 때 한 번, 손 닿을 곳이 5cm 넘게 움직였을 때만 1초에 최대 10번. 가만히 있으면 0.
// 성능: 매 프레임 숫자 몇 개 비교. 새 메모리 할당 없음 (PoseTarget은 시작할 때 한 번만 만든다).
// =============================================================================
using System;
using Unity.Netcode;
using UnityEngine;

public class ActionPoseNetworkChannel : NetworkBehaviour
{
    // 네트워크로 보내는 행동 자세 한 묶음. 바이트 수를 줄이려고 종류·표시는 byte, 옆 방향은 각도 하나로 보낸다.
    public struct PoseState : INetworkSerializable, IEquatable<PoseState>
    {
        public byte kind;          // ActionPoseKind 번호 (0 = 행동 없음)
        public byte flags;         // 1 = 물건 양옆 잡기(sideGrip), 2 = 주운 것을 배낭에 넣는 중(stowing)
        public Vector3 target;     // 손이 닿을 곳 (월드 좌표)
        public float sideYaw;      // 목표의 옆 방향을 수평 각도(도)로. 두 손을 이 방향으로 벌린다
        public float gripHalfWidth;

        public void NetworkSerialize<T>(BufferSerializer<T> serializer) where T : IReaderWriter
        {
            serializer.SerializeValue(ref kind);
            serializer.SerializeValue(ref flags);
            serializer.SerializeValue(ref target);
            serializer.SerializeValue(ref sideYaw);
            serializer.SerializeValue(ref gripHalfWidth);
        }

        public bool Equals(PoseState other)
        {
            return kind == other.kind && flags == other.flags && target == other.target
                   && sideYaw == other.sideYaw && gripHalfWidth == other.gripHalfWidth;
        }
    }

    private const byte FlagSideGrip = 1;
    private const byte FlagStowing = 2;

    [SerializeField, Tooltip("손 닿을 곳이 이만큼(미터) 넘게 움직이면 다시 보낸다. 작을수록 정확하지만 통신이 늘어난다")]
    private float resendDistance = 0.05f;

    [SerializeField, Tooltip("손 닿을 곳을 다시 보내는 최소 간격 (초). 0.1이면 1초에 최대 10번")]
    private float resendInterval = 0.1f;

    [SerializeField, Tooltip("남의 대원에서 받은 손 닿을 곳을 따라가는 빠르기. 클수록 빨리 붙는다 (받은 값 사이를 부드럽게)")]
    private float remoteFollowSpeed = 14f;

    // 주인만 쓰고 모두 읽는다
    private readonly NetworkVariable<PoseState> pose = new NetworkVariable<PoseState>(
        default, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Owner);

    // 사다리에 있는지. 사다리 자세(팔다리 번갈아 뻗기)는 행동 자세와 따로 돌아서 따로 보낸다.
    private readonly NetworkVariable<bool> climbing = new NetworkVariable<bool>(
        false, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Owner);

    private PlayerMovement localMovement;     // 주인: 사다리에 있는지 읽는다
    private CharacterActionPose localPose;   // 주인: 내 플레이어 몸의 행동 자세
    private CharacterActionPose remotePose;  // 남: 이 네트워크 대원 Visual의 행동 자세
    private Transform remoteTarget;          // 남: 손이 닿을 곳을 나타내는 보이지 않는 점
    private Vector3 remoteTargetGoal;

    private PoseState lastSent;
    private float lastSendTime;

    public override void OnNetworkSpawn()
    {
        if (IsOwner)
        {
            // 내 플레이어는 씬에 하나. 시작할 때 한 번만 찾는다.
            PlayerInteractor interactor = FindAnyObjectByType<PlayerInteractor>();
            localPose = interactor != null ? interactor.Pose : null;
            localMovement = interactor != null ? interactor.Movement : null;
            return;
        }
        remotePose = GetComponentInChildren<CharacterActionPose>(true);
        if (remotePose == null)
        {
            return;
        }
        remoteTarget = new GameObject("PoseTarget_" + OwnerClientId).transform;
        pose.OnValueChanged += OnPoseChanged;
        OnPoseChanged(default, pose.Value); // 늦게 들어온 사람도 지금 자세를 바로 본다
        climbing.OnValueChanged += OnClimbingChanged;
        remotePose.SetRemoteClimbing(climbing.Value);
    }

    public override void OnNetworkDespawn()
    {
        pose.OnValueChanged -= OnPoseChanged;
        climbing.OnValueChanged -= OnClimbingChanged;
        if (remoteTarget != null)
        {
            Destroy(remoteTarget.gameObject);
            remoteTarget = null;
        }
    }

    private void Update()
    {
        if (!IsSpawned)
        {
            return;
        }
        if (IsOwner)
        {
            SendIfChanged();
            bool nowClimbing = localMovement != null && localMovement.IsClimbing;
            if (nowClimbing != climbing.Value)
            {
                climbing.Value = nowClimbing; // 바뀔 때만 쓴다 (같은 값을 쓰면 보내지 않지만 비교로 아예 건너뛴다)
            }
        }
        else if (remoteTarget != null && pose.Value.kind != 0)
        {
            // 받은 자리 사이를 부드럽게 따라간다 (1초에 10번만 오므로 그대로 옮기면 손이 뚝뚝 끊긴다)
            float follow = 1f - Mathf.Exp(-remoteFollowSpeed * Time.deltaTime);
            remoteTarget.position = Vector3.Lerp(remoteTarget.position, remoteTargetGoal, follow);
        }
    }

    // 주인: 지금 행동 자세를 읽어서 바뀌었을 때만 보낸다.
    private void SendIfChanged()
    {
        if (localPose == null)
        {
            return;
        }
        PoseState now = new PoseState(); // struct라 가비지가 생기지 않는다
        if (localPose.IsActive)
        {
            now.kind = (byte)localPose.CurrentKind;
            now.target = localPose.TargetPoint;
            Vector3 side = localPose.TargetSide;
            now.sideYaw = Mathf.Atan2(side.z, side.x) * Mathf.Rad2Deg;
            now.gripHalfWidth = localPose.GripHalfWidth;
            now.flags = localPose.IsSideGrip ? FlagSideGrip : (byte)0;
        }
        else if (localPose.IsStowing)
        {
            now.flags = FlagStowing;
        }

        bool sameAction = now.kind == lastSent.kind && now.flags == lastSent.flags;
        if (sameAction)
        {
            // 같은 행동이면 손 닿을 곳이 충분히 움직였을 때만, 간격을 두고 보낸다 (유물을 안고 걸을 때 등)
            bool moved = (now.target - lastSent.target).sqrMagnitude > resendDistance * resendDistance;
            if (!moved || Time.time - lastSendTime < resendInterval)
            {
                return;
            }
        }
        lastSent = now;
        lastSendTime = Time.time;
        pose.Value = now;
    }

    private void OnClimbingChanged(bool previous, bool next)
    {
        if (remotePose != null)
        {
            remotePose.SetRemoteClimbing(next);
        }
    }

    // 남: 새 자세를 받으면 몸에 건다.
    private void OnPoseChanged(PoseState previous, PoseState next)
    {
        if (remotePose == null)
        {
            return;
        }
        if (next.kind == 0)
        {
            // 주운 뒤면 손을 배낭 쪽으로 가져가며 끝낸다
            remotePose.ClearPose((next.flags & FlagStowing) != 0);
            return;
        }
        // 옆 방향(sideYaw)이 점의 오른쪽(right)이 되게 돌린다: right = (cos, 0, sin)이면 forward = (-sin, 0, cos)
        float radians = next.sideYaw * Mathf.Deg2Rad;
        Vector3 forward = new Vector3(-Mathf.Sin(radians), 0f, Mathf.Cos(radians));
        remoteTarget.rotation = Quaternion.LookRotation(forward, Vector3.up);
        remoteTargetGoal = next.target;
        bool newAction = previous.kind != next.kind;
        if (newAction)
        {
            remoteTarget.position = next.target; // 새 행동은 바로 그 자리에서 시작
        }
        remotePose.SetPose((ActionPoseKind)next.kind, remoteTarget, next.gripHalfWidth, (next.flags & FlagSideGrip) != 0);
    }
}
