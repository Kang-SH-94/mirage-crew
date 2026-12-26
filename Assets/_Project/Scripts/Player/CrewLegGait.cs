// =============================================================================
// CrewLegGait.cs
// 역할: 대원의 두 다리 자세. 땅에 닿은 발은 그 자리를 지키고(미끄러지지 않음), 비탈·계단에서는
//       발마다 땅 높이를 재서 뜨거나 파묻히지 않게 하고, 장화 바닥을 땅 기울기에 맞춘다.
// 붙이는 곳: 따로 붙이지 않는다. CharacterLimbAnimator가 자기 안에 하나 갖고 매 프레임 부른다.
//            ([Serializable]이라 Inspector에서 CharacterLimbAnimator 아래에 숫자가 보인다)
//
// 다리에 무릎이 없다(한 덩어리). 그래서 발 자리를 먼저 정하고, 그 자리에 닿도록
//   다리를 기울이는 각도와 엉덩이를 내리거나 올리는 높이를 거꾸로 계산한다.
// 성능: 카메라에 가까운 대원만 발마다 Raycast 1번 (대원 한 명당 2번). 메모리 할당 없음.
// =============================================================================
using System;
using UnityEngine;

[Serializable]
public class CrewLegGait
{
    [Header("걸음")]
    [SerializeField, Tooltip("걸을 때 다리를 앞뒤로 뻗는 최대 각도 (도)")]
    private float walkReachAngle = 36f;
    [SerializeField, Tooltip("달릴 때 다리를 앞뒤로 뻗는 최대 각도 (도)")]
    private float runReachAngle = 42f;
    [SerializeField, Tooltip("아주 천천히 움직일 때 초당 걸음 (왼발+오른발 = 1번)")]
    private float slowCadence = 1.2f;
    [SerializeField, Tooltip("걷기 속도에서 초당 걸음")]
    private float walkCadence = 2f;
    [SerializeField, Tooltip("달리기 속도에서 초당 걸음")]
    private float runCadence = 2.2f;
    [SerializeField, Range(0.3f, 0.7f), Tooltip("천천히 걸을 때 한 발이 땅에 닿아 있는 비율. 0.5보다 크면 두 발이 같이 닿는 순간이 있다")]
    private float slowDuty = 0.6f;
    [SerializeField, Tooltip("걸을 때 발을 드는 높이 (미터)")]
    private float walkFootLift = 0.07f;
    [SerializeField, Tooltip("달릴 때 발을 드는 높이 (미터)")]
    private float runFootLift = 0.12f;
    [SerializeField, Range(0.2f, 1f), Tooltip("옆으로 걸을 때 다리를 벌리는 정도. 크면 두 다리가 서로 겹친다")]
    private float sidewaysReach = 0.5f;

    [Header("다리 치수 (캐릭터를 바꾸면 같이 바꾼다)")]
    [SerializeField, Tooltip("엉덩이에서 발목까지 (미터)")]
    private float hipToAnkle = 0.4f;

    [Header("땅에 맞추기")]
    [SerializeField, Tooltip("발마다 땅 높이를 잴지. 끄면 평지처럼 걷는다")]
    private bool followGround = true;
    [SerializeField, Tooltip("발을 땅에 맞추려고 올리거나 내리는 최대 높이 (미터)")]
    private float maxGroundOffset = 0.25f;
    [SerializeField, Tooltip("장화를 땅 기울기에 맞춰 눕히는 최대 각도 (도)")]
    private float maxFootTilt = 35f;
    [SerializeField, Tooltip("땅 높이를 따라가는 빠르기. 크면 계단에서 발이 툭 튄다")]
    private float groundFollowSpeed = 16f;
    [SerializeField, Tooltip("카메라에서 이보다 먼 대원은 땅을 재지 않는다 (미터)")]
    private float groundCheckDistance = 30f;

    // 발 하나에 필요한 조각과 기억. 왼발·오른발이 같은 계산을 쓰려고 묶었다.
    private class Foot
    {
        public Transform leg;
        public Transform boot;
        public Transform sole;
        public Vector3 legBase;
        public Vector3 bootBase;
        public Vector3 soleBase;
        public float groundOffset;             // 몸이 선 높이보다 이 발밑 땅이 얼마나 높은지 (m)
        public Vector3 groundNormal = Vector3.up; // 이 발밑 땅의 위쪽 방향 (캐릭터 기준)
    }

    private readonly Foot left = new Foot();
    private readonly Foot right = new Foot();
    private Transform root;
    private Transform cameraTransform;
    private Vector3 ankle;

    /// <summary>발이 땅에 닿게 하려고 몸통을 내려야 하는 높이 (미터). 다리가 몸통에서 빠져 보이지 않게 한다.</summary>
    public float BodyDrop { get; private set; }

    /// <summary>한 번만 부른다. 다리 조각을 찾고 처음 자리를 기억한다.</summary>
    public void Setup(Transform visualRoot, Transform leftLeg, Transform rightLeg)
    {
        root = visualRoot;
        ankle = new Vector3(0f, -hipToAnkle, 0f);
        SetupFoot(left, leftLeg);
        SetupFoot(right, rightLeg);
    }

    private static void SetupFoot(Foot foot, Transform leg)
    {
        foot.leg = leg;
        foot.legBase = leg.localPosition;
        // 장화 조각이 없는 모양이어도 다리는 움직이게, 없으면 비워 둔다
        foot.boot = leg.Find("Boot");
        foot.sole = leg.Find("Sole");
        foot.bootBase = foot.boot != null ? foot.boot.localPosition : Vector3.zero;
        foot.soleBase = foot.sole != null ? foot.sole.localPosition : Vector3.zero;
    }

    /// <summary>처음 자리로 되돌린다. 쓰러짐처럼 다른 동작이 다리를 넘겨받기 전에 부른다.</summary>
    public void ResetPose()
    {
        BodyDrop = 0f;
        ResetFoot(left);
        ResetFoot(right);
    }

    private static void ResetFoot(Foot foot)
    {
        if (foot.leg == null)
        {
            return; // Setup 전에 꺼졌다
        }
        foot.leg.localPosition = foot.legBase;
        foot.groundOffset = 0f;
        foot.groundNormal = Vector3.up;
        PlaceBoot(foot.boot, foot.bootBase, Vector3.zero, Quaternion.identity);
        PlaceBoot(foot.sole, foot.soleBase, Vector3.zero, Quaternion.identity);
    }

    /// <summary>지금 속도에서 초당 몇 걸음인지. 팔·몸 흔들기도 이 박자를 쓴다.</summary>
    public float GetCadence(float speed, float walkSpeed, float runSpeed)
    {
        return GaitMath.Cadence(speed, walkSpeed, runSpeed, slowCadence, walkCadence, runCadence);
    }

    /// <summary>
    /// 두 다리를 놓는다.
    /// moveDirection: 캐릭터 기준 움직이는 방향 (z = 앞, x = 오른쪽, 길이 0~1). 뒤로 걸으면 발도 뒤로 뻗는다.
    /// airWeight: 0 = 땅, 1 = 공중. 공중에서는 leftAirAngle, rightAirAngle 자세로 바뀐다.
    /// </summary>
    public void Apply(float speed, float cadence, float runWeight, Vector3 moveDirection, float phase,
        float airWeight, float leftAirAngle, float rightAirAngle, float brace, float deltaTime)
    {
        // 옆으로 갈수록 다리를 덜 벌린다 (두 다리가 서로 뚫지 않게)
        float sideways = Mathf.Abs(moveDirection.x);
        float reach = Mathf.Lerp(walkReachAngle, runReachAngle, runWeight) * Mathf.Deg2Rad;
        float maxTravel = 2f * hipToAnkle * Mathf.Sin(reach) * Mathf.Lerp(1f, sidewaysReach, sideways);
        float travel = GaitMath.StanceTravel(speed, cadence, maxTravel, slowDuty);
        float duty = GaitMath.DutyFactor(speed, cadence, travel, slowDuty);
        // 거의 멈추면 발을 들지 않는다 (제자리에서 발만 까딱이지 않게)
        float lift = Mathf.Lerp(walkFootLift, runFootLift, runWeight) * Mathf.Clamp01(travel / 0.2f);

        bool measureGround = followGround && airWeight < 1f && IsNearCamera() && root.up.y > 0.9f;
        float follow = 1f - Mathf.Exp(-groundFollowSpeed * deltaTime);
        float leftDrop = PlaceFoot(left, GaitMath.CycleFromPhase(phase, duty, false), duty, travel, lift, moveDirection,
            airWeight, leftAirAngle, -brace, measureGround, follow);
        float rightDrop = PlaceFoot(right, GaitMath.CycleFromPhase(phase, duty, true), duty, travel, lift, moveDirection,
            airWeight, rightAirAngle, brace, measureGround, follow);
        // 더 많이 내려가야 하는 다리에 몸통을 맞춘다. 갑자기 툭 떨어지지 않게 천천히 따라간다.
        // 걷는 동안은 발을 가장 멀리 뻗을 때를 미리 보고 조금 낮춰 둔다. 안 그러면 발이 닿는 순간마다
        // 다리만 먼저 내려가 몸통과 허벅지 사이가 벌어진다.
        float strideDrop = 0.7f * (1f - airWeight) * GaitMath.LegRise(GaitMath.LegAngleDegrees(travel * 0.5f, hipToAnkle), hipToAnkle);
        BodyDrop = Mathf.Lerp(BodyDrop, Mathf.Max(strideDrop, Mathf.Max(leftDrop, rightDrop)), follow);
    }

    // 발 하나를 놓고, 엉덩이를 얼마나 내렸는지 돌려준다 (올렸으면 음수).
    private float PlaceFoot(Foot foot, float cycle, float duty, float travel, float lift, Vector3 moveDirection,
        float airWeight, float airAngle, float brace, bool measureGround, float follow)
    {
        GaitMath.FootPosition(cycle, duty, out float along, out float lifted);
        Vector3 reach = moveDirection * (along * travel);
        float horizontal = reach.magnitude;
        float angle = GaitMath.LegAngleDegrees(horizontal, hipToAnkle);

        // 발밑 땅 재기. 재지 않을 때는 평지로 천천히 돌아간다.
        float targetOffset = 0f;
        Vector3 targetNormal = Vector3.up;
        if (measureGround)
        {
            MeasureGround(root.TransformPoint(new Vector3(foot.legBase.x + reach.x, 0f, foot.legBase.z + reach.z)), ref targetOffset, ref targetNormal);
        }
        foot.groundOffset = Mathf.Lerp(foot.groundOffset, targetOffset, follow);
        foot.groundNormal = Vector3.Slerp(foot.groundNormal, targetNormal, follow);

        // 다리 기울이기: "아래"를 발 자리 쪽으로 돌린다. 공중에서는 공중 자세와 섞는다.
        Vector3 toFoot = reach + Vector3.down * Mathf.Sqrt(Mathf.Max(0.0001f, hipToAnkle * hipToAnkle - horizontal * horizontal));
        Quaternion groundPose = Quaternion.FromToRotation(Vector3.down, toFoot);
        Quaternion legRotation = Quaternion.Slerp(groundPose, Quaternion.Euler(airAngle, 0f, 0f), airWeight) * Quaternion.Euler(0f, 0f, brace);
        foot.leg.localRotation = legRotation;

        // 엉덩이 높이: 기울인 만큼 올라간 발을 내리고, 땅이 낮으면 더 내리고, 드는 중이면 올린다.
        float groundWeight = 1f - airWeight;
        float drop = (GaitMath.LegRise(angle, hipToAnkle) - foot.groundOffset - lifted * lift) * groundWeight;
        foot.leg.localPosition = foot.legBase + Vector3.down * drop;

        // 장화 바닥: 땅에 닿은 동안은 땅과 나란히, 드는 동안은 다리를 따라 자연스럽게 (발끝이 처진다).
        Quaternion flatOnGround = Quaternion.Inverse(legRotation) * Quaternion.FromToRotation(Vector3.up, foot.groundNormal);
        Quaternion bootRotation = Quaternion.Slerp(Quaternion.identity, flatOnGround, (1f - 0.7f * lifted) * groundWeight);
        PlaceBoot(foot.boot, foot.bootBase, ankle, bootRotation);
        PlaceBoot(foot.sole, foot.soleBase, ankle, bootRotation);
        return drop;
    }

    // 발목을 축으로 장화 조각을 돌린다.
    private static void PlaceBoot(Transform part, Vector3 basePosition, Vector3 pivot, Quaternion rotation)
    {
        if (part != null)
        {
            part.localPosition = pivot + rotation * (basePosition - pivot);
            part.localRotation = rotation;
        }
    }

    // 발이 놓일 자리의 땅 높이와 기울기를 잰다. 닿을 땅이 없으면(낭떠러지 끝) 값을 바꾸지 않아 평지처럼 둔다.
    private void MeasureGround(Vector3 footPoint, ref float offset, ref Vector3 normal)
    {
        // 무릎 높이에서 아래로 쏜다. 더 높이서 쏘면 낮은 천장이나 들고 있는 물건에 먼저 맞을 수 있다.
        const float startHeight = 0.5f;
        if (!Physics.Raycast(footPoint + Vector3.up * startHeight, Vector3.down, out RaycastHit hit, startHeight + maxGroundOffset,
                Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore))
        {
            return;
        }
        float difference = hit.point.y - footPoint.y;
        if (difference > maxGroundOffset || Vector3.Angle(hit.normal, Vector3.up) > 60f)
        {
            return; // 벽이나 높은 턱이다. 발을 그 위로 끌어올리지 않는다
        }
        offset = difference;
        Vector3 upright = Vector3.RotateTowards(Vector3.up, hit.normal, maxFootTilt * Mathf.Deg2Rad, 0f);
        normal = root.InverseTransformDirection(upright);
    }

    private bool IsNearCamera()
    {
        if (cameraTransform == null)
        {
            // Camera.main은 태그로 찾는 함수라 매 프레임 부르지 않고 한 번 찾아 둔다
            Camera main = Camera.main;
            if (main == null)
            {
                return false;
            }
            cameraTransform = main.transform;
        }
        return (cameraTransform.position - root.position).sqrMagnitude < groundCheckDistance * groundCheckDistance;
    }
}
