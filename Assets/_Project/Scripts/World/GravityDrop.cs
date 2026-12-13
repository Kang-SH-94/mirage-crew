// =============================================================================
// GravityDrop.cs
// 역할: 줍는 물건(보물, 가짜 보물, 부서진 울타리 나무 조각, 여우가 떨어뜨린 돈주머니)에 중력을 준다.
//       공중에 생기거나 놓이면 땅에 닿을 때까지 떨어지고, 닿으면 땅 기울기에 맞춰 눕고 멈춘다.
// 붙이는 곳: 줍는 물건의 뿌리 오브젝트. 뿌리 위치 = 물건 밑바닥 가운데(땅에 닿는 점)라는 맵 빌더 약속을 따른다.
//   - 맵에 놓인 물건(보물): settleOnStart = 켬. 시작할 때 바로 아래 땅으로 내려앉는다 (자리를 잘못 잡아도 뜨지 않게).
//   - 생겨나는 물건(나무 조각, 돈주머니): 코드가 Launch(출발점, 속도)를 부르면 실제로 날아가 떨어진다.
//
// 왜 Rigidbody(물리 엔진)를 쓰지 않나:
//   - 물리 엔진은 굴러가거나 튕겨서 PC마다 놓인 자리가 달라질 수 있다. 여럿이 할 때 같은 물건이 사람마다 다른 곳에
//     보이면 안 된다 (CLAUDE.md 7번). 아래로 쏘는 광선 하나와 정해진 중력 계산(DropMath)은 모든 PC에서 같은 답이 나온다.
//   - 떨어지는 동안만 Update가 돌고, 땅에 닿으면 스스로 꺼진다. 쉬고 있는 물건은 비용이 0이다 (저사양 60fps).
//   - 작은 물건이 빠르게 떨어질 때 물리 엔진은 얇은 땅을 뚫고 빠질 수 있다. 광선은 매 프레임 움직인 거리 전체를 검사한다.
// 2026-12-13 테스트 지적: "나무 조각이 공중에 떠 있고 세로로 서 있다", "아이템이 공중에 떠 있다", "오브젝트에 중력을 넣으면 좋겠다".
// =============================================================================
using UnityEngine;

public class GravityDrop : MonoBehaviour
{
    [SerializeField, Tooltip("켜면 게임이 시작할 때(처음 켜질 때) 바로 아래 땅으로 내려앉는다. 맵에 놓인 보물용")]
    private bool settleOnStart = true;

    [SerializeField, Tooltip("중력 가속도 (초당 미터 제곱). 실제 9.8보다 조금 세게 해서 가볍게 둥실 뜨는 느낌이 없게")]
    private float gravity = 20f;

    [SerializeField, Tooltip("이보다 깊이 떨어질 땅이 없으면 (맵 밖 낭떠러지) 그 자리에 둔다 (미터)")]
    private float maxFallDistance = 80f;

    [SerializeField, Tooltip("땅에 누울 때 비탈을 따라 기울 수 있는 최대 각도 (도). 세로로 서지 않게")]
    private float maxRestTilt = DropMath.MaxRestTiltDegrees;

    [SerializeField, Tooltip("밑바닥을 땅 속으로 살짝 묻는 깊이 (미터). 0이면 비탈에서 한쪽이 들려 보일 수 있다")]
    private float groundSink = 0.01f;

    // 광선 시작점을 물건 밑바닥보다 이만큼 위로 둔다: 밑바닥이 땅 속에 살짝 묻혀 있어도 땅 윗면을 맞힌다
    private const float ProbeAbove = 0.5f;
    // 대원(Ignore Raycast = 2번 레이어)은 빼서 사람 머리 위에 물건이 얹히지 않게 한다
    private static readonly int GroundMask = ~(1 << 2);
    // 광선 결과를 담는 통을 하나만 만들어 같이 쓴다 (매 프레임 새 메모리를 만들지 않게. 한 번에 한 물건씩 쓰고 바로 비운다)
    private static readonly RaycastHit[] HitBuffer = new RaycastHit[16];

    private Collider[] ownColliders;
    private Vector3 velocity;
    private bool falling;
    private float restYaw;
    private Vector3 spinAxis;
    private float spinSpeed;
    private float fallTime;

    /// <summary>지금 떨어지는 중인지.</summary>
    public bool IsFalling => falling;

    /// <summary>게임이 시작할 때 바로 아래 땅으로 내려앉는 물건인지 (맵에 놓인 보물). 에디터의 떠 있는 물체 검사가 본다.</summary>
    public bool SettlesOnStart => settleOnStart;

    /// <summary>위의 중력 값 (나무 조각을 던질 속도를 정할 때 같은 값을 쓴다).</summary>
    public float Gravity => gravity;

    private void Start()
    {
        // 끄기는 Awake가 아니라 Start에서 한다 (CLAUDE.md 2번: Awake에서 끄면 Start가 밀린다)
        if (settleOnStart && !falling)
        {
            SettleNow();
        }
        if (!falling)
        {
            enabled = false;
        }
    }

    /// <summary>
    /// 지금 자리에서 바로 아래 땅으로 내려앉는다 (애니메이션 없이 한 번에). 땅이 조금 위에 있으면(묻힘) 땅 위로 올린다.
    /// 맵에 놓인 보물, 나타나는 가짜 보물이 쓴다. 땅을 찾았으면 true. 에디터의 떠 있는 물체 검사도 이 함수를 부른다.
    /// </summary>
    public bool SettleNow()
    {
        // enabled는 여기서 바꾸지 않는다: 에디터(맵 만들기)에서 불리면 꺼진 채 씬에 저장돼 게임에서 Start가 안 돈다.
        // 떨어지는 중이 아니면 Update가 스스로 꺼진다.
        falling = false;
        if (!FindGround(transform.position, out RaycastHit ground))
        {
            return false;
        }
        Land(ground.point, ground.normal, transform.eulerAngles.y);
        return true;
    }

    /// <summary>
    /// start에서 velocity 속도로 내보낸다. 중력으로 떨어져 땅에 닿으면 yawDegrees 방향으로 눕는다.
    /// spinPerSecond만큼 날아가는 동안 돈다 (땅에 닿으면 도는 것은 멈추고 바로 눕는다).
    /// </summary>
    public void Launch(Vector3 start, Vector3 launchVelocity, float yawDegrees, float spinPerSecond)
    {
        transform.position = start;
        velocity = launchVelocity;
        restYaw = yawDegrees;
        spinSpeed = spinPerSecond;
        Vector3 side = Vector3.Cross(Vector3.up, new Vector3(launchVelocity.x, 0f, launchVelocity.z));
        spinAxis = side.sqrMagnitude > 0.0001f ? side.normalized : Vector3.right;
        fallTime = 0f;
        falling = true;
        enabled = true;
    }

    /// <summary>떨어지던 것을 멈춘다 (판을 다시 시작할 때 제자리로 되돌리기 전에).</summary>
    public void Stop()
    {
        falling = false;
        enabled = false;
    }

    private void Update()
    {
        if (!falling)
        {
            enabled = false;
            return;
        }
        float deltaTime = Time.deltaTime;
        fallTime += deltaTime;

        // 옆으로 움직이다 벽·바위에 막히면 옆 속도를 버리고 그 자리에서 아래로 떨어진다
        Vector3 sideStep = new Vector3(velocity.x, 0f, velocity.z) * deltaTime;
        float sideLength = sideStep.magnitude;
        if (sideLength > 0.0001f)
        {
            Vector3 from = transform.position + Vector3.up * 0.1f;
            if (FindNearest(from, sideStep / sideLength, sideLength + 0.05f, out RaycastHit _))
            {
                velocity.x = 0f;
                velocity.z = 0f;
            }
            else
            {
                transform.position += sideStep;
            }
        }

        // 아래로: 이번 프레임에 내려갈 곳 아래의 땅을 찾고, 그 땅을 지나면 땅에서 멈춘다 (DropMath.StepFall)
        Vector3 position = transform.position;
        bool hasGround = FindGround(position, out RaycastHit ground);
        float groundHeight = hasGround ? ground.point.y : position.y - maxFallDistance;
        float height = position.y;
        float verticalSpeed = velocity.y;
        bool landed = DropMath.StepFall(ref height, ref verticalSpeed, groundHeight, gravity, deltaTime);
        velocity.y = verticalSpeed;
        transform.position = new Vector3(position.x, height, position.z);
        transform.Rotate(spinAxis, spinSpeed * deltaTime, Space.World);

        if (landed && hasGround)
        {
            Land(ground.point, ground.normal, restYaw);
            AudioDirector.PlaySfx(SfxNames.LandDirt, ground.point, 0.4f);
        }
        else if (landed || fallTime > 8f)
        {
            // 아래에 땅이 없다 (맵 밖). 끝없이 떨어지지 않게 멈춘다
            Stop();
        }
    }

    // 땅에 눕기: 방향(yaw)은 유지하고, 위쪽을 땅 면 방향으로 기울이되 최대 각도까지만 (세로로 서지 않게)
    private void Land(Vector3 point, Vector3 normal, float yawDegrees)
    {
        falling = false; // 다음 Update가 스스로 꺼진다 (에디터에서 불려도 enabled를 건드리지 않게)
        Vector3 up = Vector3.Slerp(Vector3.up, normal, DropMath.RestTiltFraction(normal.y, maxRestTilt));
        transform.rotation = Quaternion.FromToRotation(Vector3.up, up) * Quaternion.Euler(0f, yawDegrees, 0f);
        transform.position = point - up * groundSink;
    }

    // 물건 밑바닥(뿌리) 바로 아래의 땅을 찾는다. 위 ProbeAbove에서 쏴서 살짝 묻힌 경우도 맞힌다.
    private bool FindGround(Vector3 basePoint, out RaycastHit ground)
    {
        return FindNearest(basePoint + Vector3.up * ProbeAbove, Vector3.down, ProbeAbove + maxFallDistance, out ground);
    }

    // 광선에 맞은 것 중 가장 가까운 "남의" 단단한 물체 (내 충돌체, 트리거, 대원은 뺀다)
    private bool FindNearest(Vector3 origin, Vector3 direction, float distance, out RaycastHit nearest)
    {
        if (ownColliders == null)
        {
            // 처음 쓸 때 한 번만 모은다. 꺼진 채로 불릴 수 있어(풀의 가짜 보물) Awake 대신 여기서 모은다.
            ownColliders = GetComponentsInChildren<Collider>(true);
        }
        int count = Physics.RaycastNonAlloc(origin, direction, HitBuffer, distance, GroundMask, QueryTriggerInteraction.Ignore);
        nearest = default;
        float best = float.MaxValue;
        for (int i = 0; i < count; i++)
        {
            if (IsOwn(HitBuffer[i].collider) || HitBuffer[i].distance >= best)
            {
                continue;
            }
            best = HitBuffer[i].distance;
            nearest = HitBuffer[i];
        }
        return best < float.MaxValue;
    }

    private bool IsOwn(Collider collider)
    {
        for (int i = 0; i < ownColliders.Length; i++)
        {
            if (ownColliders[i] == collider)
            {
                return true;
            }
        }
        return false;
    }
}
