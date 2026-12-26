// =============================================================================
// FourLegGait.cs
// 역할: 네 발 몬스터(여우, 산양)의 다리. 빠르기에 따라 걷기 → 속보 → 질주로 발 순서가 바뀌고,
//       땅에 닿은 발은 그 자리를 지킨다 (미끄러지지 않는다). 걸음 계산은 대원과 같은 GaitMath를 쓴다.
// 붙이는 곳: 따로 붙이지 않는다. FoxPose, GoatPose가 자기 안에 하나씩 갖고 매 프레임 부른다.
//            ([Serializable]이라 Inspector에서 자세 스크립트 아래에 숫자가 보인다)
//
// 왜 바꿨나: 예전에는 이동 거리에 비례해 다리를 흔들기만 해서, 여우가 달아날 때(7.6m/s) 다리가 초당 약 10번,
//   산양이 돌진할 때(11m/s) 초당 약 9번 돌았다. 실제 동물은 빨라져도 초당 3~4번이고, 대신 보폭과 뜨는 시간이 길어진다.
// 성능: 다리 4개의 각도와 높이만 바꾼다. 메모리 할당 없음.
// =============================================================================
using System;
using UnityEngine;

[Serializable]
public class FourLegGait
{
    [SerializeField, Tooltip("엉덩이·어깨에서 발바닥까지 (미터)")]
    private float legLength;
    [SerializeField, Tooltip("다리를 앞뒤로 뻗는 최대 각도 (도)")]
    private float reachAngle = 36f;
    [SerializeField, Tooltip("걷다가 속보(대각선 두 발이 같이)로 바뀌는 빠르기 (m/s). 이 값의 절반부터 섞이기 시작한다")]
    private float trotSpeed;
    [SerializeField, Tooltip("완전히 질주하는 빠르기 (m/s)")]
    private float gallopSpeed;
    [SerializeField, Tooltip("아주 천천히 걸을 때 초당 걸음 (네 발이 한 번씩 = 1번)")]
    private float slowCadence = 1.2f;
    [SerializeField, Tooltip("속보에서 초당 걸음")]
    private float trotCadence = 2.4f;
    [SerializeField, Tooltip("질주에서 초당 걸음")]
    private float gallopCadence = 3.5f;
    [SerializeField, Tooltip("발을 드는 높이 (미터)")]
    private float footLift;

    // 천천히 걸을 때 한 발이 땅에 닿아 있는 비율. 네 발 걷기는 늘 두세 발이 땅에 있다.
    private const float MaxDuty = 0.65f;

    private Vector3[] legBase;
    private float cycle;

    // Unity가 저장된 값을 되살릴 때 쓰는 빈 생성자. 직접 부르지 않는다.
    public FourLegGait()
    {
    }

    /// <summary>종류별 기본값을 정한다. 다리 길이는 만들기 도구(MonsterShapeBuilder)의 다리 모양과 같아야 한다.</summary>
    public FourLegGait(float legLength, float trotSpeed, float gallopSpeed, float footLift)
    {
        this.legLength = legLength;
        this.trotSpeed = trotSpeed;
        this.gallopSpeed = gallopSpeed;
        this.footLift = footLift;
    }

    public float LegLength => legLength;

    /// <summary>한 번만 부른다. 다리의 처음 자리를 기억한다.</summary>
    public void Setup(Transform[] legs)
    {
        legBase = new Vector3[legs.Length];
        for (int i = 0; i < legs.Length; i++)
        {
            legBase[i] = legs[i] != null ? legs[i].localPosition : Vector3.zero;
        }
    }

    /// <summary>
    /// 걸음을 한 프레임 나아가게 하고, 몸을 얼마나 낮춰야 하는지(m) 돌려준다.
    /// 다리를 뻗으면 발이 올라가므로 몸도 조금 낮아져야 다리가 몸에서 빠져 보이지 않는다.
    /// </summary>
    public float Advance(float speed, float deltaTime, out float travel, out float duty)
    {
        float cadence = GaitMath.Cadence(speed, trotSpeed, gallopSpeed, slowCadence, trotCadence, gallopCadence);
        float maxTravel = 2f * legLength * Mathf.Sin(reachAngle * Mathf.Deg2Rad);
        travel = GaitMath.StanceTravel(speed, cadence, maxTravel, MaxDuty);
        duty = GaitMath.DutyFactor(speed, cadence, travel, MaxDuty);
        if (speed > 0.05f)
        {
            cycle = GaitMath.Repeat01(cycle + cadence * deltaTime);
        }
        return 0.5f * GaitMath.LegRise(GaitMath.LegAngleDegrees(travel * 0.5f, legLength), legLength);
    }

    /// <summary>
    /// 다리 하나를 놓는다. index: 0 앞왼, 1 앞오, 2 뒤왼, 3 뒤오.
    /// bodyHeight: 몸이 처음 자리보다 얼마나 올라갔는지 (낮추면 음수). 그만큼 반대로 옮겨 발을 땅에 남긴다.
    /// spreadAngle: 엎드릴 때 다리를 벌리는 각도 (도, +면 발이 뒤로).
    /// </summary>
    public void PlaceLeg(Transform leg, Quaternion rest, int index, float speed, float travel, float duty, float bodyHeight, float spreadAngle)
    {
        if (leg == null)
        {
            return;
        }
        float trot = Mathf.InverseLerp(trotSpeed * 0.5f, trotSpeed, speed);
        float gallop = Mathf.InverseLerp(trotSpeed, gallopSpeed, speed);
        // 늦게 닿는 발일수록 자기 걸음은 덜 나아가 있다 → 빼 준다
        GaitMath.FootPosition(cycle - GaitMath.FourLegOffset(index, trot, gallop), duty, out float along, out float lifted);
        // 벌린 자리를 각도가 아니라 거리로 더한다. 각도끼리 더하면 벌린 만큼 발이 조금씩 미끄러진다.
        float footAhead = along * travel - legLength * Mathf.Sin(spreadAngle * Mathf.Deg2Rad);
        // X축 +회전은 발을 뒤로 보낸다 → 앞으로 뻗으려면 음수
        float angle = -GaitMath.LegAngleDegrees(footAhead, legLength);
        leg.localRotation = rest * Quaternion.Euler(angle, 0f, 0f);
        float lift = lifted * footLift * Mathf.Clamp01(travel / 0.2f);
        leg.localPosition = legBase[index] + Vector3.up * (lift - GaitMath.LegRise(angle, legLength) - bodyHeight);
    }
}
