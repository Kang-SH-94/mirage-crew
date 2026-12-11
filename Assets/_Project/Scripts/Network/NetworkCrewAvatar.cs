// =============================================================================
// NetworkCrewAvatar.cs
// 역할: 네트워크 위의 "대원 한 명". 내 것이면 내 캐릭터의 위치·속도를 다른 사람에게 보내고,
//       남의 것이면 받은 값으로 그 사람 캐릭터를 보여 준다 (팔다리는 CharacterLimbAnimator가 흔든다).
// 붙이는 곳: 네트워크 플레이어 프리팹 NetworkCrewAvatar (맵 빌더가 만든다).
//            같은 오브젝트에 NetworkObject, NetworkTransform, CapsuleCollider가 있고, 자식으로 "Visual"이 있다.
//
// 구조 (왜 이렇게 나눴나):
//   씬에는 원래 "Player"(내가 조종하는 캐릭터: 이동, 카메라, 체력, HUD, 상호작용)가 있다.
//   그건 그대로 두고, 네트워크에는 가벼운 대리인(이 프리팹)만 사람 수만큼 만든다.
//     - 내 대리인: 보이지 않는다. 매 프레임 내 Player 위치를 따라가고, 그 위치가 남들에게 전해진다.
//     - 남의 대리인: 보인다. 받은 위치로 움직이고, 몸통 충돌체가 있어서 서로 겹치지 않고 길을 막는다.
//   이렇게 하면 혼자 하기 코드(카메라, HUD 등)를 하나도 바꾸지 않고 멀티를 붙일 수 있다.
//
// 보내는 것 (작을수록 좋다):
//   - 위치 x,y,z와 좌우 방향(y 회전)만: NetworkTransform이 보낸다. 반정밀도(half float)로 줄여서 보낸다.
//   - 속도와 땅에 있는지: 아래 NetworkVariable 두 개. 값이 "충분히 바뀔 때만" 보낸다.
//   숨겨진 정보(환각, 잔액 등)는 여기에 절대 넣지 않는다. 이 값들은 방 안 모두가 받는다.
//
// 이동 권한: 각자 자기 위치를 정한다 (NetworkTransform Authority Mode = Owner).
//   친구끼리 하는 협동 게임이라 이동은 반응이 빠른 쪽을 택했다. 정답·보상·잔액은 나중 단계에서 방장 PC의
//   게임 코드가 자동으로 정하고, 위치 정보로는 숨겨진 정보를 알 수 없다.
// =============================================================================
using Unity.Netcode;
using UnityEngine;

public class NetworkCrewAvatar : NetworkBehaviour, ICrewMotionSource
{
    [Header("연결 (맵 빌더가 자동으로 채움)")]
    [SerializeField, Tooltip("캐릭터 겉모습 묶음. 내 대리인에서는 꺼 둔다 (내 진짜 캐릭터와 겹쳐 보이지 않게)")]
    private GameObject visualRoot;

    [SerializeField, Tooltip("몸통 충돌체. 남의 대리인에서만 켜서, 내 캐릭터가 다른 사람을 뚫고 지나가지 못하게 한다")]
    private Collider bodyCollider;

    [Header("보내기")]
    [SerializeField, Tooltip("속도가 이만큼(초당 미터) 바뀌어야 다시 보낸다. 작으면 정확하지만 통신량이 늘어난다")]
    private float speedSendStep = 0.25f;

    [Header("처음 위치")]
    [SerializeField, Tooltip("여러 명이 같은 자리에 겹쳐 나오지 않게, 시작 지점 둘레에 이 반지름(미터)으로 둥글게 세운다")]
    private float spawnRingRadius = 2.2f;

    // NetworkVariable: 값을 바꾸면 방 안 모두에게 자동으로 전해지는 변수.
    // WritePermission.Owner = 이 대원의 주인(그 사람 PC)만 값을 바꿀 수 있다.
    private readonly NetworkVariable<float> syncedSpeed = new NetworkVariable<float>(
        0f, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Owner);

    private readonly NetworkVariable<bool> syncedGrounded = new NetworkVariable<bool>(
        true, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Owner);

    // 내 PC 씬에 있는 진짜 캐릭터. 내 대리인은 이걸 따라가고, 남의 대리인은 걷기·달리기 기준 속도만 빌려 쓴다.
    // (모든 PC의 씬에 Player가 하나씩 있으므로 어디서든 찾을 수 있다)
    private PlayerMovement localMovement;
    private Transform localBody;
    private NetworkSessionLauncher launcher;

    // ---------------------------------------------------------------- ICrewMotionSource (팔다리 코드가 읽는 값)

    public float HorizontalSpeed => syncedSpeed.Value;
    public bool IsGrounded => syncedGrounded.Value;
    // 기준 속도는 모두 같은 게임이라 내 캐릭터 값과 같다. 못 찾았을 때를 대비해 기본값을 둔다.
    public float WalkSpeed => localMovement != null ? localMovement.WalkSpeed : 4f;
    public float SprintSpeed => localMovement != null ? localMovement.SprintSpeed : 7f;

    // ---------------------------------------------------------------- 생기고 사라질 때

    // 네트워크에 이 대원이 생겼을 때 (방장·참가자 모든 PC에서 한 번씩 불린다)
    public override void OnNetworkSpawn()
    {
        // 씬에서 한 번만 찾는다 (매 프레임 찾으면 느리다).
        localMovement = FindAnyObjectByType<PlayerMovement>();
        localBody = localMovement != null ? localMovement.transform : null;

        launcher = NetworkManager.GetComponent<NetworkSessionLauncher>();
        if (launcher != null)
        {
            launcher.RegisterAvatar();
        }

        // 내 것이면 숨기고(진짜 캐릭터가 이미 보이므로) 충돌도 끈다. 남의 것이면 보이고 부딪힌다.
        bool isMine = IsOwner;
        if (visualRoot != null)
        {
            visualRoot.SetActive(!isMine);
        }
        if (bodyCollider != null)
        {
            bodyCollider.enabled = !isMine;
        }

        if (isMine && localMovement != null)
        {
            MoveLocalPlayerToSpawnSlot();
            CopyFromLocalPlayer(true);
        }
    }

    public override void OnNetworkDespawn()
    {
        if (launcher != null)
        {
            launcher.UnregisterAvatar();
        }
    }

    // ---------------------------------------------------------------- 매 프레임 (내 대리인만)

    // LateUpdate: 내 캐릭터의 이동(Update)이 끝난 뒤에 따라가야 한 프레임 늦지 않는다.
    private void LateUpdate()
    {
        if (!IsSpawned || !IsOwner || localBody == null)
        {
            return;
        }
        CopyFromLocalPlayer(false);
    }

    // 내 캐릭터의 위치·방향·속도를 대리인에 옮겨 적는다. 새 메모리를 만들지 않는다.
    private void CopyFromLocalPlayer(bool force)
    {
        // 좌우 방향(y 회전)만 쓴다. 올가미에 매달려 몸이 뒤집히는 것 같은 특수 자세는 나중 단계에서 따로 보낸다.
        transform.SetPositionAndRotation(localBody.position, Quaternion.Euler(0f, localBody.eulerAngles.y, 0f));

        float speed = localMovement.HorizontalSpeed;
        float sentSpeed = syncedSpeed.Value;
        // 멈췄을 때는 작은 차이라도 바로 0을 보낸다. 안 그러면 멈춘 사람이 제자리걸음을 한다.
        bool stopped = speed < 0.05f && sentSpeed != 0f;
        if (force || stopped || Mathf.Abs(speed - sentSpeed) >= speedSendStep)
        {
            syncedSpeed.Value = stopped ? 0f : speed;
        }

        bool grounded = localMovement.IsGrounded;
        if (force || grounded != syncedGrounded.Value)
        {
            syncedGrounded.Value = grounded;
        }
    }

    // 모두 캠프의 같은 시작 지점에서 시작하므로, 들어온 순서(번호)대로 둥글게 자리를 나눈다.
    private void MoveLocalPlayerToSpawnSlot()
    {
        // 방장은 0번, 참가자는 1번부터. 8명이면 45도씩 떨어진 자리에 선다.
        const int SlotCount = 8;
        int slot = (int)(OwnerClientId % SlotCount);
        float angle = slot * (360f / SlotCount) * Mathf.Deg2Rad;
        Vector3 offset = new Vector3(Mathf.Sin(angle), 0f, Mathf.Cos(angle)) * spawnRingRadius;
        localMovement.TeleportTo(localBody.position + offset);
    }
}
