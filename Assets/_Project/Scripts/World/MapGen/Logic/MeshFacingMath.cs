// =============================================================================
// MeshFacingMath.cs  (엔진 없는 계산)
// 역할: 닫힌 덩어리 메시(통, 상자, 종유석, 바위)의 삼각형이 "바깥"을 보는지 계산으로 확인한다.
//       Editor의 FaceDirectionCheck(맵을 만든 뒤 검사)와 EditMode 테스트(MeshFacingMathTests)가 같이 쓴다.
// 붙이는 곳: 어디에도 붙이지 않는다 (static 함수).
//
// 왜 만들었나 (2026-12-13 테스트 지적: "오크통이 투명해", "종유석이 뚫려서 보여"):
//   유니티는 삼각형을 "보는 쪽에서 시계 방향"일 때만 그린다 (뒷면 컬링). 메시를 코드로 만들 때 점 순서가 거꾸로이면
//   그 면은 안쪽에서만 보여서, 속이 빈 껍데기나 투명한 물체처럼 보인다. 윗면·아랫면만 거꾸로였던 상자 버그(PR 194)를
//   고쳤지만 통·종유석·판자·굴뚝 등 다른 메시 생성 코드는 같은 실수가 남아 있었다. 눈으로는 못 찾으니 계산으로 찾는다.
//
// 방법 (닫힌 덩어리용 "광선 홀짝" 판정):
//   삼각형 가운데에서 그 삼각형의 앞쪽(외적 (b-a)x(c-a)) 방향으로 광선을 쏴서 같은 메시의 다른 삼각형을 몇 번 지나는지 센다.
//   앞쪽이 진짜 바깥이면 덩어리를 빠져나가므로 0번(또는 짝수), 앞쪽이 안쪽이면 덩어리 속을 지나 홀수 번 지나친다.
//   삼각형을 최대 maxSamples개 골라 "홀수 번"인 비율을 돌려준다. 0.5를 넘으면 메시가 뒤집혔다고 본다.
//   (구멍이 뚫린 껍데기나 일부러 안쪽을 보게 만든 방은 이 검사 대상이 아니다. 호출하는 쪽이 걸러낸다.)
// =============================================================================
public static class MeshFacingMath
{
    private const float RayStartOffset = 0.0005f; // 자기 삼각형을 다시 맞히지 않게 광선을 살짝 띄운다 (m)
    private const float Epsilon = 1e-9f;

    /// <summary>
    /// 앞쪽이 안쪽을 보는 삼각형의 비율 (0~1). positions = x,y,z가 이어진 점 목록, triangles = 점 번호 3개씩.
    /// 삼각형이 없으면 0.
    /// </summary>
    public static float InvertedFraction(float[] positions, int[] triangles, int maxSamples)
    {
        int triangleCount = triangles.Length / 3;
        if (triangleCount == 0)
        {
            return 0f;
        }
        int step = triangleCount <= maxSamples ? 1 : triangleCount / maxSamples;
        int sampled = 0;
        int inverted = 0;
        for (int t = 0; t < triangleCount; t += step)
        {
            if (IsFrontInside(positions, triangles, t))
            {
                inverted++;
            }
            sampled++;
        }
        return sampled == 0 ? 0f : inverted / (float)sampled;
    }

    // 삼각형 t의 앞쪽으로 쏜 광선이 이 메시를 홀수 번 지나면 true (= 앞쪽이 덩어리 안쪽)
    private static bool IsFrontInside(float[] p, int[] tri, int t)
    {
        int i0 = tri[t * 3] * 3, i1 = tri[t * 3 + 1] * 3, i2 = tri[t * 3 + 2] * 3;
        float ax = p[i0], ay = p[i0 + 1], az = p[i0 + 2];
        float e1x = p[i1] - ax, e1y = p[i1 + 1] - ay, e1z = p[i1 + 2] - az;
        float e2x = p[i2] - ax, e2y = p[i2 + 1] - ay, e2z = p[i2 + 2] - az;
        // 앞쪽 = 외적 (b-a)x(c-a)
        float nx = e1y * e2z - e1z * e2y;
        float ny = e1z * e2x - e1x * e2z;
        float nz = e1x * e2y - e1y * e2x;
        float length = (float)System.Math.Sqrt(nx * nx + ny * ny + nz * nz);
        if (length < 1e-8f)
        {
            return false; // 넓이가 없는 삼각형은 판단하지 않는다
        }
        nx /= length; ny /= length; nz /= length;
        // 광선 방향: 앞쪽에서 아주 조금 비튼다. 똑바로 쏘면 이웃 삼각형이 만나는 모서리를 정확히 지나가서
        // 두 번 세어 홀짝이 틀어진다 (원기둥 옆면 등). 비틀어도 "덩어리를 빠져나가는가"는 그대로다.
        float dx = nx + 0.0137f, dy = ny + 0.0091f, dz = nz - 0.0113f;
        float dLength = (float)System.Math.Sqrt(dx * dx + dy * dy + dz * dz);
        dx /= dLength; dy /= dLength; dz /= dLength;
        // 삼각형 한가운데를 광선 시작점으로 (앞쪽으로 조금 띄운다)
        float ox = ax + (e1x + e2x) / 3f + nx * RayStartOffset;
        float oy = ay + (e1y + e2y) / 3f + ny * RayStartOffset;
        float oz = az + (e1z + e2z) / 3f + nz * RayStartOffset;

        int crossings = 0;
        int count = tri.Length / 3;
        for (int k = 0; k < count; k++)
        {
            if (k == t)
            {
                continue;
            }
            if (RayHitsTriangle(p, tri[k * 3] * 3, tri[k * 3 + 1] * 3, tri[k * 3 + 2] * 3, ox, oy, oz, dx, dy, dz))
            {
                crossings++;
            }
        }
        return (crossings & 1) == 1;
    }

    // Möller–Trumbore: 광선(원점 o, 방향 d)이 삼각형을 앞쪽 거리 > 0에서 지나면 true. 양면 모두 센다.
    private static bool RayHitsTriangle(float[] p, int i0, int i1, int i2, float ox, float oy, float oz, float dx, float dy, float dz)
    {
        float ax = p[i0], ay = p[i0 + 1], az = p[i0 + 2];
        float e1x = p[i1] - ax, e1y = p[i1 + 1] - ay, e1z = p[i1 + 2] - az;
        float e2x = p[i2] - ax, e2y = p[i2 + 1] - ay, e2z = p[i2 + 2] - az;
        float px = dy * e2z - dz * e2y, py = dz * e2x - dx * e2z, pz = dx * e2y - dy * e2x;
        float det = e1x * px + e1y * py + e1z * pz;
        if (det > -Epsilon && det < Epsilon)
        {
            return false; // 광선과 거의 나란한 면
        }
        float inv = 1f / det;
        float tx = ox - ax, ty = oy - ay, tz = oz - az;
        float u = (tx * px + ty * py + tz * pz) * inv;
        if (u < 0f || u > 1f)
        {
            return false;
        }
        float qx = ty * e1z - tz * e1y, qy = tz * e1x - tx * e1z, qz = tx * e1y - ty * e1x;
        float v = (dx * qx + dy * qy + dz * qz) * inv;
        if (v < 0f || u + v > 1f)
        {
            return false;
        }
        float distance = (e2x * qx + e2y * qy + e2z * qz) * inv;
        return distance > 0f;
    }
}
