// =============================================================================
// MonsterView.cs
// 역할: 몬스터 한 마리의 "보이는 몸". 서버 역할이 정한 위치·방향·상태를 받아 부드럽게 따라가고,
//       상태에 맞는 자세(MonsterPose)를 그린다. 판단은 하지 않는다 (CLAUDE.md 7번).
// 붙이는 곳: 몬스터 오브젝트의 루트 (몬스터 만들기 도구 MonsterShapeBuilder가 붙인다).
//            자식 "Visual" 아래에 몸 조각이 있고, 같은 오브젝트에 종류별 자세 스크립트(MonsterPose)가 있다.
//
// 진짜 몬스터: 씬에 미리 놓여 있다. 번호(id) = MonsterDirector 목록의 순서.
// 가짜 몬스터(환각): 꺼진 채 대기하는 "풀"의 몸이다. 서버가 그 사람에게만 "몇 번 몬스터가 여기 있다"를 보내면
//                    MonsterDirector가 같은 종류의 빈 몸을 골라 켠다. 몸 자체에는 진짜·가짜 표시가 없다.
//
// 부드럽게 따라가기: 네트워크로는 1초에 10번 정도만 위치가 온다. 그 사이를 매 프레임 조금씩 따라가서
//                    뚝뚝 끊기지 않게 한다. 서버 PC에서는 매 프레임 정확한 값이 바로 들어온다.
// 성능: 카메라에서 멀면(기본 60m) 자세 계산을 건너뛴다. 안개 너머라 어차피 안 보인다.
// =============================================================================
using UnityEngine;

public class MonsterView : MonoBehaviour
{
    [SerializeField, Tooltip("몬스터 종류. 만들기 도구가 정한다")]
    private MonsterKind kind;

    [SerializeField, Tooltip("몸 조각들의 부모. 사라질 때 이것만 줄이고 끈다")]
    private Transform visual;

    [SerializeField, Tooltip("종류별 자세 스크립트 (같은 오브젝트에 붙어 있다)")]
    private MonsterPose pose;

    [SerializeField, Tooltip("받은 위치를 따라가는 빠르기. 클수록 바로 붙지만 끊겨 보일 수 있다")]
    private float followSharpness = 12f;

    [SerializeField, Tooltip("카메라에서 이보다 멀면 자세 계산을 쉰다 (미터)")]
    private float animateDistance = 60f;

    [SerializeField, Tooltip("사라질 때(굴로 숨기, 신기루 흩어짐) 걸리는 시간 (초). 번쩍이지 않고 천천히 줄어든다")]
    private float vanishSeconds = 0.6f;

    private Vector3 targetPosition;
    private float targetYaw;
    private MonsterState state = MonsterState.Idle;
    private float stateStartTime;
    private float vanishTimer;     // 0보다 크면 사라지는 중
    private bool hidden;
    private Vector3 visualScale = Vector3.one;
    private Vector3 lastPosition;
    private Transform cameraTransform;

    public MonsterKind Kind => kind;
    public MonsterState State => state;

    /// <summary>가짜 풀에서 빌려 쓰는 중이면 그 번호. 진짜 몬스터나 빈 몸이면 -1.</summary>
    public int FakeId { get; set; } = -1;

    private void Awake()
    {
        if (visual != null)
        {
            visualScale = visual.localScale;
        }
        targetPosition = transform.position;
        targetYaw = transform.eulerAngles.y;
        lastPosition = targetPosition;
    }

    private void Start()
    {
        cameraTransform = Camera.main != null ? Camera.main.transform : null; // 한 번만 찾는다
    }

    /// <summary>
    /// 서버가 정한 값을 받는다. snap = true면 따라가지 않고 바로 그 자리로 (처음 나타날 때, 서버 PC 자신).
    /// </summary>
    public void ApplyState(Vector3 position, float yaw, MonsterState newState, bool snap)
    {
        targetPosition = position;
        targetYaw = yaw;
        if (snap || hidden)
        {
            transform.SetPositionAndRotation(position, Quaternion.Euler(0f, yaw, 0f));
            lastPosition = position;
        }
        if (newState == state)
        {
            return;
        }
        state = newState;
        stateStartTime = Time.time;

        if (newState == MonsterState.Gone)
        {
            vanishTimer = vanishSeconds; // 천천히 줄어들며 사라진다
        }
        else if (hidden || vanishTimer > 0f)
        {
            Show(position, yaw); // 다시 나타났다 (여우가 굴에서 나옴)
        }
    }

    private void Show(Vector3 position, float yaw)
    {
        hidden = false;
        vanishTimer = 0f;
        if (visual != null)
        {
            visual.localScale = visualScale;
            visual.gameObject.SetActive(true);
        }
        transform.SetPositionAndRotation(position, Quaternion.Euler(0f, yaw, 0f));
        lastPosition = position;
    }

    /// <summary>가짜 풀: 빈 몸으로 되돌린다 (꺼 둔다).</summary>
    public void ReturnToPool()
    {
        FakeId = -1;
        state = MonsterState.Idle;
        hidden = false;
        vanishTimer = 0f;
        if (visual != null)
        {
            visual.localScale = visualScale;
            visual.gameObject.SetActive(true);
        }
        gameObject.SetActive(false);
    }

    private void Update()
    {
        float deltaTime = Time.deltaTime;
        if (hidden)
        {
            return;
        }

        if (vanishTimer > 0f)
        {
            vanishTimer -= deltaTime;
            if (visual != null)
            {
                visual.localScale = visualScale * Mathf.Clamp01(vanishTimer / Mathf.Max(0.01f, vanishSeconds));
            }
            if (vanishTimer <= 0f)
            {
                hidden = true;
                if (visual != null)
                {
                    visual.gameObject.SetActive(false);
                }
                if (FakeId >= 0)
                {
                    ReturnToPool(); // 신기루가 사라졌다: 다음 가짜를 위해 풀로 돌아간다
                }
                return;
            }
        }

        // 받은 자리로 부드럽게. 1 - Exp(-k·dt)는 프레임 수가 달라도 같은 빠르기로 따라가게 하는 공식이다.
        float blend = 1f - Mathf.Exp(-followSharpness * deltaTime);
        Vector3 position = Vector3.Lerp(transform.position, targetPosition, blend);
        float yaw = Mathf.LerpAngle(transform.eulerAngles.y, targetYaw, blend);
        transform.SetPositionAndRotation(position, Quaternion.Euler(0f, yaw, 0f));

        float speed = deltaTime > 0f ? (position - lastPosition).magnitude / deltaTime : 0f;
        lastPosition = position;

        if (pose == null)
        {
            return;
        }
        if (cameraTransform != null
            && (cameraTransform.position - position).sqrMagnitude > animateDistance * animateDistance)
        {
            return;
        }
        pose.Animate(state, Time.time - stateStartTime, speed, Time.time);
    }
}
