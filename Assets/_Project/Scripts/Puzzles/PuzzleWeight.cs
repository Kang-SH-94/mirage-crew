// =============================================================================
// PuzzleWeight.cs
// 역할: 발판(PressurePlate)을 누를 수 있는 무거운 돌이라는 표시. 혼자 할 때 발판 하나를 이 돌로 눌러 둔다.
//       - 돌이 맵 밖·구덩이로 굴러가 잃어버리면 처음 자리로 돌아온다 (퍼즐이 막히지 않게).
//       - 여럿이 할 때: 이 PC 사람이 민 돌이 멈추면 그 자리를 다른 PC들에 알린다 (RuinsPuzzleSync).
// 붙이는 곳: 밀 수 있는 돌 (Rigidbody + Collider가 같이 붙어 있다). 유적 빌더가 만든다.
//            사람이 미는 힘은 플레이어 쪽 PlayerWeightPusher가 준다.
// 비용: 0.25초마다 위치만 확인한다.
// =============================================================================
using UnityEngine;

[RequireComponent(typeof(Rigidbody))]
public class PuzzleWeight : MonoBehaviour
{
    [SerializeField, Tooltip("사람이 밀 때 돌이 움직이는 속도 (미터/초). 사람 걷는 속도보다 느리게 해서 무거워 보이게")]
    private float pushSpeed = 1.3f;

    [SerializeField, Tooltip("처음 자리에서 이만큼(미터) 넘게 멀어지면 잃어버린 것으로 보고 처음 자리로 되돌린다")]
    private float lostDistance = 25f;

    [SerializeField, Tooltip("처음 높이보다 이만큼(미터) 넘게 떨어지면 잃어버린 것으로 본다 (구덩이·맵 밖)")]
    private float lostDrop = 4f;

    [SerializeField, Tooltip("이 속도(미터/초)보다 느려지면 멈춘 것으로 본다")]
    private float restSpeed = 0.05f;

    [SerializeField, Tooltip("무게중심을 가운데보다 이만큼(미터) 낮춘다. 밀 때 넘어지지 않게 (돌 밑이 무거운 느낌)")]
    private float centerOfMassDrop = 0.2f;

    [SerializeField, Tooltip("위치를 확인하는 간격 (초)")]
    private float checkInterval = 0.25f;

    private Rigidbody body;
    private Vector3 homePosition;
    private Quaternion homeRotation;
    private RuinsPuzzleSync sync;
    private int syncIndex = -1;
    private bool pushedLocally;  // 이 PC 사람이 밀었다 → 멈추면 자리를 알린다
    private float nextCheckTime;

    public float PushSpeed => pushSpeed;
    public Rigidbody Body => body;

    private void Awake()
    {
        body = GetComponent<Rigidbody>();
        // 무게중심을 낮춘다: 비탈에 맞춰 눕도록 회전을 풀어 두었기 때문에, 밀 때 앞으로 고꾸라지지 않게 한다
        body.centerOfMass = Vector3.down * centerOfMassDrop;
        homePosition = transform.position;
        homeRotation = transform.rotation;
    }

    /// <summary>RuinsPuzzleSync가 처음에 부른다. index는 네트워크로 보낼 돌 번호.</summary>
    public void Setup(RuinsPuzzleSync owner, int index)
    {
        sync = owner;
        syncIndex = index;
    }

    /// <summary>이 PC 사람이 밀었다 (PlayerWeightPusher가 부른다).</summary>
    public void MarkPushedLocally()
    {
        pushedLocally = true;
    }

    /// <summary>다른 PC에서 멈춘 자리로 옮긴다 (여럿이 할 때).</summary>
    public void MoveTo(Vector3 position, float yaw)
    {
        // 순간이동은 물리 속도를 지우고 Rigidbody 위치로 옮긴다 (transform만 바꾸면 물리와 어긋난다)
        body.linearVelocity = Vector3.zero;
        body.angularVelocity = Vector3.zero;
        body.position = position;
        body.rotation = Quaternion.Euler(0f, yaw, 0f);
        pushedLocally = false;
    }

    private void Update()
    {
        if (Time.time < nextCheckTime)
        {
            return;
        }
        nextCheckTime = Time.time + checkInterval;

        Vector3 position = body.position;
        Vector3 flatOffset = position - homePosition;
        flatOffset.y = 0f;
        bool lost = position.y < homePosition.y - lostDrop || flatOffset.sqrMagnitude > lostDistance * lostDistance;
        if (lost)
        {
            // 잃어버린 돌은 처음 자리로 (여럿이면 모두에게 같은 자리로 알린다)
            MoveTo(homePosition, homeRotation.eulerAngles.y);
            ReportRest();
            return;
        }

        if (pushedLocally && body.linearVelocity.sqrMagnitude < restSpeed * restSpeed)
        {
            pushedLocally = false;
            ReportRest();
        }
    }

    private void ReportRest()
    {
        if (sync != null && syncIndex >= 0)
        {
            sync.ReportWeightRested(syncIndex, body.position, body.rotation.eulerAngles.y);
        }
    }
}
