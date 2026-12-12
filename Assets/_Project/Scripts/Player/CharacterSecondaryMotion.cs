// =============================================================================
// CharacterSecondaryMotion.cs
// 역할: 몸을 "따라서" 흔들리는 부품을 움직인다. 배낭 출렁임, 배낭에 매단 랜턴 흔들림, 목도리 꼬리 펄럭임.
// 붙이는 곳: 플레이어(또는 네트워크 대원) 아래의 "Visual" 오브젝트. MaskCrewCharacterBuilder가 붙이고 칸을 채운다.
//
// 왜 필요한가:
//   팔다리만 움직이면 몸에 붙은 짐이 딱딱하게 고정되어 장난감처럼 보인다.
//   짐이 몸보다 "조금 늦게" 따라오면 무게가 느껴진다: 착지하면 배낭이 한 번 더 내려갔다 올라오고,
//   멈추면 랜턴이 앞으로 흔들리고, 달리면 목도리 꼬리가 뒤로 밀린다.
//
// 어떻게 계산하나 (물리 엔진 없이 가볍게):
//   1) 매 프레임 부품이 붙은 곳의 위치를 기억해 속도와 가속도(속도가 바뀌는 빠르기)를 구한다.
//   2) 배낭: 용수철처럼 "가속도의 반대쪽"으로 조금 밀렸다가 돌아온다.
//   3) 랜턴·목도리 꼬리: 진자(추)처럼 "느껴지는 중력" 쪽으로 매달린다.
//      느껴지는 중력 = 진짜 중력 - 몸의 가속도. 그래서 몸이 앞으로 기울어도 랜턴은 땅 쪽을 보고,
//      점프로 떨어지는 동안에는 잠깐 붕 뜬다.
//   계산은 프레임마다 벡터 몇 개뿐이라 대원 8명이 있어도 부담이 없다. 매 프레임 새 메모리를 만들지 않는다.
//
// 실행 순서: 팔다리·피격·쓰러짐 동작(100~110)이 자세를 정한 뒤에 계산해야 그 자세를 따라간다 → 120.
// =============================================================================
using UnityEngine;

[DefaultExecutionOrder(120)]
public class CharacterSecondaryMotion : MonoBehaviour
{
    [Header("연결 (만들기 도구가 자동으로 채움)")]
    [SerializeField, Tooltip("배낭 묶음 (UpperBody/Backpack). 비어 있으면 배낭은 흔들지 않는다")]
    private Transform backpack;
    [SerializeField, Tooltip("랜턴 고리 (Backpack/LanternHook). 이 점을 중심으로 랜턴이 흔들린다")]
    private Transform lanternHook;
    [SerializeField, Tooltip("목도리 꼬리 매듭 (Scarf/ScarfTail). 이 점을 중심으로 꼬리가 흔들린다")]
    private Transform scarfTail;

    [Header("배낭 출렁임")]
    [SerializeField, Tooltip("배낭이 원래 자리로 돌아오는 힘. 클수록 짧고 단단하게 흔들린다")]
    private float packStiffness = 70f;
    [SerializeField, Tooltip("흔들림이 잦아드는 빠르기. 작으면 여러 번 출렁인다")]
    private float packDamping = 9f;
    [SerializeField, Tooltip("가속도 1(m/s²)마다 배낭이 밀리는 거리 (미터). 클수록 무거워 보인다")]
    private float packInertia = 0.0025f;
    [SerializeField, Tooltip("배낭이 밀릴 수 있는 최대 거리 (미터). 몸을 뚫지 않게 작게 둔다")]
    private float packMaxOffset = 0.03f;
    [SerializeField, Tooltip("배낭이 1m 밀릴 때 기울어지는 각도 (도). 3cm면 약 5도")]
    private float packTiltPerMeter = 160f;
    [SerializeField, Tooltip("배낭 흔들림을 재는 점 (배낭 묶음 기준). 배낭 가운데쯤")]
    private Vector3 packProbeOffset = new Vector3(0f, 0.25f, -0.25f);

    [Header("랜턴 흔들림")]
    [SerializeField, Tooltip("랜턴이 아래로 돌아오는 힘. 작을수록 느리고 크게 흔들린다")]
    private float lanternStiffness = 30f;
    [SerializeField, Tooltip("흔들림이 잦아드는 빠르기")]
    private float lanternDamping = 3.5f;
    [SerializeField, Tooltip("랜턴이 기울 수 있는 최대 각도 (도). 다리나 배낭을 뚫지 않게")]
    private float lanternMaxAngle = 35f;
    [SerializeField, Tooltip("몸의 가속도를 얼마나 크게 느낄지. 1이 물리적으로 맞는 값, 크면 과장된다")]
    private float lanternAccelerationGain = 1.3f;

    [Header("목도리 꼬리")]
    [SerializeField, Tooltip("꼬리가 아래로 돌아오는 힘")]
    private float tailStiffness = 40f;
    [SerializeField, Tooltip("흔들림이 잦아드는 빠르기 (천이라 랜턴보다 빨리 멈춘다)")]
    private float tailDamping = 6f;
    [SerializeField, Tooltip("꼬리가 기울 수 있는 최대 각도 (도)")]
    private float tailMaxAngle = 50f;
    [SerializeField, Tooltip("달리는 속도 1(m/s)마다 바람에 밀리는 정도. 달리면 꼬리가 뒤로 날린다")]
    private float tailWindDrag = 0.9f;

    [Header("공통")]
    [SerializeField, Tooltip("가속도를 부드럽게 만드는 빠르기. 작으면 덜 떨리지만 반응이 늦다")]
    private float accelerationSmoothing = 15f;
    [SerializeField, Tooltip("가속도 상한 (m/s²). 네트워크 끊김 같은 튀는 값으로 짐이 크게 튀지 않게")]
    private float maxAcceleration = 40f;
    [SerializeField, Tooltip("한 프레임에 이보다 멀리 움직이면 순간이동(부활 등)으로 보고 흔들림을 초기화한다 (미터)")]
    private float teleportDistance = 2f;

    // 처음 자세 (매 프레임 "처음 자세 + 흔들림"으로 덮어쓴다)
    private Vector3 packBasePosition;
    private Quaternion packBaseRotation;
    private Quaternion lanternBaseRotation;
    private Quaternion tailBaseRotation;

    // 부품이 붙은 점의 움직임 기록
    private MotionProbe packProbe;
    private MotionProbe lanternProbe;
    private MotionProbe tailProbe;

    // 배낭 용수철 상태 (배낭 부모 기준 방향의 밀림 거리와 그 속도)
    private Vector3 packLag;
    private Vector3 packLagVelocity;

    // 진자 상태 (부모 기준으로 "매달린 방향"과 그 방향이 바뀌는 속도)
    private Pendulum lantern;
    private Pendulum tail;

    private void Awake()
    {
        if (backpack != null)
        {
            packBasePosition = backpack.localPosition;
            packBaseRotation = backpack.localRotation;
        }
        if (lanternHook != null)
        {
            lanternBaseRotation = lanternHook.localRotation;
        }
        if (scarfTail != null)
        {
            tailBaseRotation = scarfTail.localRotation;
        }
        lantern.Reset();
        tail.Reset();
    }

    private void OnEnable()
    {
        // 다시 켜질 때(부활 등) 예전 기록으로 크게 튀지 않게 처음부터 잰다
        packProbe.hasData = false;
        lanternProbe.hasData = false;
        tailProbe.hasData = false;
    }

    private void LateUpdate()
    {
        float deltaTime = Time.deltaTime;
        if (deltaTime <= 0f)
        {
            return; // 일시정지 중
        }
        // 프레임이 크게 끊기면(로딩 등) 한 번에 계산하는 시간을 줄여 용수철이 튀지 않게 한다
        deltaTime = Mathf.Min(deltaTime, 1f / 30f);

        if (backpack != null)
        {
            UpdateBackpack(deltaTime);
        }
        if (lanternHook != null)
        {
            Vector3 hookWorld = lanternHook.parent.TransformPoint(lanternHook.localPosition);
            if (lanternProbe.Track(hookWorld, deltaTime, accelerationSmoothing, maxAcceleration, teleportDistance))
            {
                lantern.Reset();
            }
            Vector3 felt = Physics.gravity - lanternProbe.acceleration * lanternAccelerationGain;
            lantern.Step(lanternHook.parent.InverseTransformDirection(felt), lanternStiffness, lanternDamping, lanternMaxAngle, false, deltaTime);
            lanternHook.localRotation = Quaternion.FromToRotation(Vector3.down, lantern.direction) * lanternBaseRotation;
        }
        if (scarfTail != null)
        {
            Vector3 knotWorld = scarfTail.parent.TransformPoint(scarfTail.localPosition);
            if (tailProbe.Track(knotWorld, deltaTime, accelerationSmoothing, maxAcceleration, teleportDistance))
            {
                tail.Reset();
            }
            // 천은 가볍다: 몸의 가속도 + 달릴 때 맞바람(속도 반대쪽)에 밀린다
            Vector3 felt = Physics.gravity - tailProbe.acceleration - tailProbe.velocity * tailWindDrag;
            // 꼬리는 가슴 앞에 매달려 있으므로 가슴 쪽(뒤, -Z)으로는 넘어가지 않게 막는다
            tail.Step(scarfTail.parent.InverseTransformDirection(felt), tailStiffness, tailDamping, tailMaxAngle, true, deltaTime);
            scarfTail.localRotation = Quaternion.FromToRotation(Vector3.down, tail.direction) * tailBaseRotation;
        }
    }

    // 배낭: 가속도 반대쪽으로 밀렸다가 용수철처럼 돌아온다.
    // 예) 착지 = 몸이 위로 급히 멈춤(위쪽 가속도) → 배낭이 아래로 한 번 더 내려갔다가 출렁 올라온다.
    private void UpdateBackpack(float deltaTime)
    {
        Transform body = backpack.parent;
        Vector3 probeWorld = body.TransformPoint(packBasePosition + packProbeOffset);
        if (packProbe.Track(probeWorld, deltaTime, accelerationSmoothing, maxAcceleration, teleportDistance))
        {
            packLag = Vector3.zero;
            packLagVelocity = Vector3.zero;
        }
        // 중력은 빼고 "몸이 흔들린 만큼"만 쓴다 (서 있을 때 배낭이 늘 아래로 처져 있지 않게)
        Vector3 localAcceleration = body.InverseTransformDirection(packProbe.acceleration);
        Vector3 target = -localAcceleration * packInertia;

        // 용수철: 목표 쪽으로 당기는 힘 - 흔들림을 줄이는 힘. 속도를 먼저 바꾸고 위치를 옮긴다 (이 순서가 더 안정적이다)
        packLagVelocity += ((target - packLag) * packStiffness - packLagVelocity * packDamping) * deltaTime;
        packLag += packLagVelocity * deltaTime;
        packLag = Vector3.ClampMagnitude(packLag, packMaxOffset);

        // 위아래는 그대로 옮기고, 앞뒤는 반만 옮긴다 (몸에 묶여 있어 앞뒤로는 덜 움직인다)
        backpack.localPosition = packBasePosition + new Vector3(0f, packLag.y, packLag.z * 0.5f);
        // 허리 기준점에서 살짝 기울인다: 뒤로 밀리면 윗부분이 뒤로(X -), 오른쪽으로 밀리면 윗부분이 오른쪽으로(Z -)
        backpack.localRotation = packBaseRotation * Quaternion.Euler(packLag.z * packTiltPerMeter, 0f, -packLag.x * packTiltPerMeter);
    }

    // ------------------------------------------------------------------ 작은 도우미 묶음
    // struct(구조체): 값 몇 개를 묶은 작은 상자. class와 달리 새 메모리를 만들지 않아 매 프레임 써도 가볍다.

    /// <summary>한 점의 위치를 프레임마다 받아 속도와 가속도를 구한다.</summary>
    private struct MotionProbe
    {
        public bool hasData;
        public Vector3 lastPosition;
        public Vector3 velocity;
        public Vector3 acceleration;

        /// <summary>새 위치를 넣는다. 처음이거나 순간이동이면 기록을 지우고 true를 돌려준다.</summary>
        public bool Track(Vector3 position, float deltaTime, float smoothing, float maxAcceleration, float teleportDistance)
        {
            if (!hasData || (position - lastPosition).sqrMagnitude > teleportDistance * teleportDistance)
            {
                hasData = true;
                lastPosition = position;
                velocity = Vector3.zero;
                acceleration = Vector3.zero;
                return true;
            }
            Vector3 newVelocity = (position - lastPosition) / deltaTime;
            Vector3 rawAcceleration = Vector3.ClampMagnitude((newVelocity - velocity) / deltaTime, maxAcceleration);
            // 1 - e^(-빠르기×시간): 프레임 수가 달라도 같은 정도로 부드러워지는 비율
            float blend = 1f - Mathf.Exp(-smoothing * deltaTime);
            acceleration = Vector3.Lerp(acceleration, rawAcceleration, blend);
            velocity = Vector3.Lerp(velocity, newVelocity, Mathf.Min(1f, blend * 2f));
            lastPosition = position;
            return false;
        }
    }

    /// <summary>매달린 물건의 방향을 "느껴지는 중력" 쪽으로 끌어당기는 진자.</summary>
    private struct Pendulum
    {
        public Vector3 direction;          // 매달린 방향 (부모 기준, 길이 1)
        private Vector3 directionVelocity; // 방향이 바뀌는 속도

        public void Reset()
        {
            direction = Vector3.down;
            directionVelocity = Vector3.zero;
        }

        public void Step(Vector3 feltGravityLocal, float stiffness, float damping, float maxAngle, bool blockBackward, float deltaTime)
        {
            // 느껴지는 중력이 약하면(공중에서 떨어지는 중) 당기는 힘도 약해진다 → 랜턴이 붕 뜬다
            float strength = Mathf.Clamp01(feltGravityLocal.magnitude / 9.81f);
            Vector3 target = feltGravityLocal.sqrMagnitude > 0.0001f ? feltGravityLocal.normalized : direction;

            directionVelocity += ((target - direction) * (stiffness * strength) - directionVelocity * damping) * deltaTime;
            direction = (direction + directionVelocity * deltaTime).normalized;

            if (blockBackward && direction.z < -0.05f)
            {
                // 몸 쪽으로 파고들지 않게 막고, 그쪽으로 가던 속도도 없앤다
                direction.z = -0.05f;
                direction.Normalize();
                directionVelocity.z = Mathf.Max(0f, directionVelocity.z);
            }
            // 너무 많이 기울면 최대 각도에서 멈춘다 (아래 방향에서 maxAngle까지만 돌릴 수 있다)
            float maxRadians = maxAngle * Mathf.Deg2Rad;
            if (Vector3.Angle(Vector3.down, direction) > maxAngle)
            {
                direction = Vector3.RotateTowards(Vector3.down, direction, maxRadians, 0f);
                directionVelocity *= 0.5f;
            }
            if (direction.sqrMagnitude < 0.5f)
            {
                Reset(); // 계산이 무너지면(아주 드묾) 처음으로
            }
        }
    }
}
