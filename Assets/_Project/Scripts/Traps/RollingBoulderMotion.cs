// =============================================================================
// RollingBoulderMotion.cs
// 역할: 굴러오는 바위의 움직임. 길을 가로지른 가는 줄을 건드리면 둔덕 위 바위를 받친 나무 쐐기가 빠지고,
//       바위가 둔덕을 굴러 내려와 몇 걸음 "앞쪽" 길을 가로질러 휩쓴 뒤, 길 건너 바위 무더기에 걸려 멈춘다.
// 붙이는 곳: 굴러오는 바위 함정 오브젝트 (Trap과 같이). 함정 루트 = 줄이 있는 자리.
//            바위·쐐기·둔덕은 받침(ExtraTrapShapes)이 만들고, 굴러갈 길(trackPoints)도 그때 땅을 재서 채운다.
//
// 심리전 (게임의 핵심): 줄을 건드린 사람이 아니라 "앞서 가던 사람"이 맞는다. 뒤에서 누가 줄을 건드렸는지가 의심거리.
//   줄을 건드린 사람도 그대로 걸어 나가면 맞을 수 있다 (멈추거나 물러서면 피한다).
// 환각: 줄(Visual)만 숨거나 가짜로 생긴다. 바위는 받침이라 늘 보인다 (안 보이는 바위에 맞는 일은 없다).
// 굴러간 바위는 그 자리에 남는다 (다시 장전하지 않는다. 지형이 크게 바뀌는 함정은 되돌리지 않는 규칙).
//
// 움직임 계산: 미리 잰 점들(trackPoints)을 이은 줄을 따라 "거리"로 움직인다. 처음엔 중력처럼 빨라지고(가속),
//   최고 속도에 닿으면 그 속도로, 마지막 몇 미터는 무더기에 걸려 느려진다. 구르는 각도 = 간 거리 / 반지름.
// =============================================================================
using UnityEngine;

public class RollingBoulderMotion : TrapMotion
{
    [Header("연결")]
    [SerializeField, Tooltip("구르는 바위 (받침 안에 있다)")]
    private Transform boulder;

    [SerializeField, Tooltip("바위를 받친 나무 쐐기. 발동하면 넘어진다")]
    private Transform chock;

    [SerializeField, Tooltip("길을 가로지른 가는 줄. 발동하면 끊어져 사라진다")]
    private GameObject tripwire;

    [SerializeField, Tooltip("바위의 충돌체. 구르는 동안에는 끈다 (움직이는 충돌체가 사람 몸 속으로 파고들어 끼이는 것을 막는다). 멈추면 다시 켜서 단단한 바위가 된다")]
    private Collider boulderCollider;

    [Header("굴러갈 길 (맵 만들기 도구가 채운다)")]
    [SerializeField, Tooltip("바위 가운데가 지나갈 점들 (월드 좌표). 첫 점 = 처음 자리, 끝 점 = 멈추는 자리")]
    private Vector3[] trackPoints;

    [SerializeField, Tooltip("trackPoints 중 길 한가운데를 지나는 점 번호. 이 점에 닿는 순간 = 맞는 순간")]
    private int crossingIndex = 4;

    [Header("움직임")]
    [SerializeField, Tooltip("바위 반지름 (미터). 구르는 빠르기 계산에 쓴다")]
    private float radius = 0.65f;

    [SerializeField, Tooltip("쐐기가 빠지고 바위가 움직이기 시작할 때까지 (초). '우지끈' 소리가 나는 시간")]
    private float startDelay = 0.3f;

    [SerializeField, Tooltip("빨라지는 정도 (초당 초당 미터)")]
    private float acceleration = 5f;

    [SerializeField, Tooltip("최고 속도 (초당 미터). 사람 달리기보다 조금 빠르게")]
    private float maxSpeed = 7f;

    [SerializeField, Tooltip("마지막에 무더기에 걸려 멈추는 거리 (미터)")]
    private float brakeDistance = 2f;

    [SerializeField, Tooltip("맞는 구역의 길 방향 반 폭 (미터). 바위 지름 정도")]
    private float strikeHalfDepth = 0.95f;

    [SerializeField, Tooltip("맞는 구역의 길 가로 반 폭 (미터). 길 폭의 반 + 여유")]
    private float strikeHalfWidth = 1.8f;

    public override TrapKind Kind => TrapKind.RollingBoulder;

    public override bool UsesStrikeZone => true;

    // 점마다 처음부터의 거리. Awake에서 한 번만 계산한다 (매 프레임 계산하지 않게).
    private float[] cumulative;
    private float totalLength;
    private Vector3 boulderRestPosition;
    private Quaternion boulderRestRotation;
    private Quaternion chockRestRotation;
    private int segment; // 지금 지나는 구간 번호 (앞으로만 간다)
    private bool isRigged; // 받침(바위·길)이 연결되어 있는지. 받침 없는 모양(환각 가짜)은 false라 아무것도 안 한다

    protected override void Awake()
    {
        base.Awake();
        isRigged = boulder != null && chock != null && tripwire != null && trackPoints != null && trackPoints.Length >= 2;
        if (!isRigged)
        {
            return;
        }
        boulderRestPosition = boulder.position;
        boulderRestRotation = boulder.rotation;
        chockRestRotation = chock.localRotation;

        cumulative = new float[trackPoints.Length];
        for (int i = 1; i < trackPoints.Length; i++)
        {
            cumulative[i] = cumulative[i - 1] + Vector3.Distance(trackPoints[i - 1], trackPoints[i]);
        }
        totalLength = cumulative[cumulative.Length - 1];

        // 맞는 순간 = 바위가 길 한가운데 점에 닿는 때
        int cross = Mathf.Clamp(crossingIndex, 0, trackPoints.Length - 1);
        impactDelay = startDelay + TimeToTravel(cumulative[cross]);
    }

    protected override void OnPlay(Vector3 victimPosition)
    {
        if (!isRigged)
        {
            return;
        }
        tripwire.SetActive(false);
        segment = 0;
        if (boulderCollider != null)
        {
            boulderCollider.enabled = false;
        }
    }

    protected override bool UpdateMotion(float time)
    {
        if (!isRigged)
        {
            return true;
        }
        // 쐐기가 바깥으로 넘어간다 (0.25초)
        float chockT = Mathf.Clamp01(time / 0.25f);
        chock.localRotation = chockRestRotation * Quaternion.Euler(0f, 0f, -70f * EaseOut(chockT));
        if (time < startDelay)
        {
            return false;
        }

        float distance = DistanceAtTime(time - startDelay);
        bool finished = distance >= totalLength;
        if (finished)
        {
            distance = totalLength;
        }

        // 지금 거리가 들어 있는 구간을 찾는다 (앞으로만 가므로 지난 번 구간부터)
        while (segment < trackPoints.Length - 2 && cumulative[segment + 1] < distance)
        {
            segment++;
        }
        float segmentLength = cumulative[segment + 1] - cumulative[segment];
        float t = segmentLength > 0.0001f ? (distance - cumulative[segment]) / segmentLength : 1f;
        Vector3 from = trackPoints[segment];
        Vector3 to = trackPoints[segment + 1];
        boulder.position = Vector3.Lerp(from, to, t);

        // 구르기: 굴러가는 방향에 수직인 축으로, 간 거리 / 반지름 (라디안)만큼 돈다.
        Vector3 direction = to - from;
        direction.y = 0f;
        if (direction.sqrMagnitude > 0.0001f)
        {
            Vector3 axis = Vector3.Cross(Vector3.up, direction.normalized);
            float angle = distance / radius * Mathf.Rad2Deg;
            boulder.rotation = Quaternion.AngleAxis(angle, axis) * boulderRestRotation;
        }
        if (finished && boulderCollider != null)
        {
            boulderCollider.enabled = true; // 멈춘 바위는 다시 막는 바위
        }
        return finished;
    }

    protected override void OnResetToArmed()
    {
        if (!isRigged)
        {
            return;
        }
        boulder.SetPositionAndRotation(boulderRestPosition, boulderRestRotation);
        chock.localRotation = chockRestRotation;
        tripwire.SetActive(true);
        segment = 0;
        if (boulderCollider != null)
        {
            boulderCollider.enabled = true;
        }
    }

    public override void GetStrikeZone(out Vector3 center, out Vector3 halfExtents, out Quaternion rotation)
    {
        // 길 한가운데 점에서, 길을 가로지르는 띠. 함정 루트 기준: 길은 Z 방향, 바위는 X 방향으로 지나간다.
        center = isRigged ? trackPoints[Mathf.Clamp(crossingIndex, 0, trackPoints.Length - 1)] : transform.position;
        rotation = transform.rotation;
        halfExtents = new Vector3(strikeHalfWidth, 1.1f, strikeHalfDepth);
    }

    public override Vector3 GetImpactPoint(Vector3 victimPosition)
    {
        if (!isRigged)
        {
            return transform.position;
        }
        return trackPoints[Mathf.Clamp(crossingIndex, 0, trackPoints.Length - 1)];
    }

    public override Vector3 GetKnockbackDirection(Vector3 victimPosition)
    {
        // 바위가 굴러가는 방향으로 밀린다
        if (!isRigged)
        {
            return transform.right;
        }
        int cross = Mathf.Clamp(crossingIndex, 1, trackPoints.Length - 1);
        return GetHorizontalDirection(trackPoints[cross - 1], trackPoints[cross], transform.right);
    }

    // 움직이기 시작하고 time초 뒤 간 거리. 가속 → 최고 속도 → 끝 brakeDistance에서 감속.
    private float DistanceAtTime(float time)
    {
        float accelTime = maxSpeed / acceleration;
        float accelDistance = 0.5f * acceleration * accelTime * accelTime;
        float distance = time < accelTime
            ? 0.5f * acceleration * time * time
            : accelDistance + maxSpeed * (time - accelTime);

        // 끝 부분: 남은 거리가 brakeDistance보다 짧으면 부드럽게 멈춘다 (무더기에 걸림).
        float brakeStart = totalLength - brakeDistance;
        if (distance > brakeStart && brakeDistance > 0.01f)
        {
            float over = (distance - brakeStart) / (brakeDistance * 2f); // 두 배 길이에 걸쳐 감속
            distance = brakeStart + brakeDistance * EaseOut(over);
            if (over >= 1f)
            {
                distance = totalLength;
            }
        }
        return distance;
    }

    // distance까지 가는 데 걸리는 시간 (DistanceAtTime의 반대, 감속 전 구간만)
    private float TimeToTravel(float distance)
    {
        float accelTime = maxSpeed / acceleration;
        float accelDistance = 0.5f * acceleration * accelTime * accelTime;
        if (distance <= accelDistance)
        {
            return Mathf.Sqrt(2f * distance / acceleration);
        }
        return accelTime + (distance - accelDistance) / maxSpeed;
    }
}
