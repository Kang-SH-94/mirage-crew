// =============================================================================
// InteractAimMath.cs  (엔진 없는 계산, 자동 테스트가 지킨다)
// 역할: 화면 가운데 시선(눈에서 앞으로 뻗는 반직선)이 물체의 "조준 기둥"(세로 선분)에서 얼마나 떨어져 지나는지 잰다.
// 붙이는 곳: 어디에도 붙이지 않는다. PlayerInteractor가 상호작용 물체를 고를 때 부르고, EditMode 테스트가 검사한다.
//
// 왜 필요한가 (2026-12-13 테스트 지적: "상호작용이 바라보는 방향에 따라 활성화가 안 된다"):
//   예전에는 몸 방향(좌우)과 거리만 봐서, 내려다보는 물체를 정면으로 봐도 손 아이콘이 안 뜨거나 옆 물체가 골렸다.
//   1인칭 게임들처럼 가까운 후보 중 "화면 가운데로 보고 있는 것"을 고른다. 물리 광선 대신 선분 거리 계산이라 싸다.
// 엔진 없는 어셈블리라 Vector3 대신 float 세 개씩 받는다.
// =============================================================================
public static class InteractAimMath
{
    /// <summary>
    /// 눈(eye)에서 방향(look, 길이 1)으로 뻗는 시선과, (x, bottomY, z)~(x, topY, z) 세로 선분 사이의 가장 가까운 거리.
    /// along: 가장 가까운 자리가 시선을 따라 눈에서 얼마나 앞인지 (0 이하면 등 뒤).
    /// </summary>
    public static float RayToVerticalSegment(
        float eyeX, float eyeY, float eyeZ,
        float lookX, float lookY, float lookZ,
        float x, float bottomY, float topY, float z,
        out float along)
    {
        // 선분 위의 점 = (x, bottomY + s, z), s는 0~height. 시선 위의 점 = eye + t*look, t는 0 이상.
        float height = topY > bottomY ? topY - bottomY : 0f;
        float wx = eyeX - x;
        float wy = eyeY - bottomY;
        float wz = eyeZ - z;
        float lookDotW = lookX * wx + lookY * wy + lookZ * wz;
        float denom = 1f - lookY * lookY; // 시선이 거의 수직이면 0에 가깝다

        float s;
        if (denom > 0.0001f)
        {
            // 두 직선의 가장 가까운 점 공식 (선분 방향 = 위쪽 단위 벡터)
            s = (wy - lookY * lookDotW) / denom;
        }
        else
        {
            s = wy; // 수직으로 보는 중: 눈 높이에 가까운 쪽
        }
        s = Clamp(s, 0f, height);
        // 정한 선분 점에서 시선에 수선을 내린다
        float t = (0f - wx) * lookX + (s - wy) * lookY + (0f - wz) * lookZ;
        along = t;
        if (t < 0f)
        {
            t = 0f;
        }
        // 시선 점이 정해졌으니 선분 위 가장 가까운 점을 다시 고른다
        s = Clamp(wy + t * lookY, 0f, height);
        float dx = wx + t * lookX;
        float dy = wy + t * lookY - s;
        float dz = wz + t * lookZ;
        return (float)System.Math.Sqrt(dx * dx + dy * dy + dz * dz);
    }

    private static float Clamp(float value, float min, float max)
    {
        return value < min ? min : (value > max ? max : value);
    }
}
