// =============================================================================
// GroundAlign.cs
// 역할: 땅에 깔리는 물건(가시 발판, 올가미 같은 함정 판)을 놓인 자리의 비탈에 맞춰 기울인다.
//       발밑 네 점의 땅 높이를 아래로 쏜 광선(Raycast)으로 재서, 그 네 점이 이루는 면에 맞게 눕히고 높이를 맞춘다.
//       평평한 판을 비탈에 그대로 두면 한쪽이 땅 위로 튀어나와 함정이 보인다 (테스트 지적).
// 붙이는 곳: 어디에도 붙이지 않는다. 맵 빌더(에디터)와 환각 가짜 함정(PhantomObject.Show)이 부른다.
//
// 성능: 광선 4~5개. 맵을 만들 때, 또는 가짜 함정이 나타날 때 한 번만 쓴다 (매 프레임 쓰지 않는다).
// =============================================================================
using UnityEngine;

public static class GroundAlign
{
    // 이보다 가파른 땅(법선 y가 작을수록 가파름)에는 눕히지 않고 똑바로 둔다. 0.8 ≈ 37도
    private const float MaxSlopeNormalY = 0.8f;
    private const float RayHeight = 1.2f;
    private const float RayLength = 3f;

    /// <summary>
    /// target을 발밑 땅에 맞춘다. radius = 판 반지름(미터). sink = 땅보다 얼마나 낮게 묻을지(미터).
    /// 맞춘 결과 판 가장자리와 땅의 가장 큰 높이 차(미터)를 돌려준다. 땅을 못 찾으면 -1.
    /// </summary>
    public static float Align(Transform target, float radius, float sink)
    {
        // 자기 몸의 충돌체(올가미 나무 등)를 땅으로 잘못 재지 않게 잠깐 끈다
        Collider[] own = target.GetComponentsInChildren<Collider>();
        bool[] wasEnabled = new bool[own.Length];
        for (int i = 0; i < own.Length; i++)
        {
            wasEnabled[i] = own[i].enabled;
            own[i].enabled = false;
        }
        float result = AlignInternal(target, radius, sink);
        for (int i = 0; i < own.Length; i++)
        {
            own[i].enabled = wasEnabled[i];
        }
        return result;
    }

    private static float AlignInternal(Transform target, float radius, float sink)
    {
        Vector3 center = target.position;
        float yaw = target.eulerAngles.y;
        Vector3 forward = Quaternion.Euler(0f, yaw, 0f) * Vector3.forward;
        Vector3 right = Quaternion.Euler(0f, yaw, 0f) * Vector3.right;

        if (!TryGround(center, out Vector3 middle)
            || !TryGround(center + forward * radius, out Vector3 front)
            || !TryGround(center - forward * radius, out Vector3 back)
            || !TryGround(center + right * radius, out Vector3 rightPoint)
            || !TryGround(center - right * radius, out Vector3 leftPoint))
        {
            return -1f;
        }

        // 앞뒤 기울기와 좌우 기울기로 면의 법선을 만든다 (두 방향 벡터의 외적 = 면에 수직인 방향)
        Vector3 normal = Vector3.Cross(front - back, rightPoint - leftPoint).normalized;
        if (normal.y < 0f)
        {
            normal = -normal;
        }
        if (normal.y < MaxSlopeNormalY)
        {
            normal = Vector3.up; // 너무 가파른 곳: 기울이지 않는다 (함정을 그런 곳에 두지 않는 것이 맞다 → 아래 반환값으로 경고)
        }

        // 네 점 평균 높이와 가운데 높이 중 낮은 쪽에 놓아, 볼록한 땅에서 판이 뜨지 않게 한다
        float average = (front.y + back.y + rightPoint.y + leftPoint.y) * 0.25f;
        float y = Mathf.Min(average, middle.y) - sink;
        target.SetPositionAndRotation(new Vector3(center.x, y, center.z),
            Quaternion.FromToRotation(Vector3.up, normal) * Quaternion.Euler(0f, yaw, 0f));

        // 판 가장자리 네 점이 땅과 얼마나 벌어지는지 (위로 뜬 쪽만 센다)
        Plane plane = new Plane(normal, target.position);
        float worst = 0f;
        worst = Mathf.Max(worst, -plane.GetDistanceToPoint(front));
        worst = Mathf.Max(worst, -plane.GetDistanceToPoint(back));
        worst = Mathf.Max(worst, -plane.GetDistanceToPoint(rightPoint));
        worst = Mathf.Max(worst, -plane.GetDistanceToPoint(leftPoint));
        return worst;
    }

    private static bool TryGround(Vector3 point, out Vector3 ground)
    {
        // 트리거(함정 감지 범위 등)는 무시하고 단단한 땅만 맞힌다
        if (Physics.Raycast(point + Vector3.up * RayHeight, Vector3.down, out RaycastHit hit, RayLength,
                Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore))
        {
            ground = hit.point;
            return true;
        }
        ground = point;
        return false;
    }
}
