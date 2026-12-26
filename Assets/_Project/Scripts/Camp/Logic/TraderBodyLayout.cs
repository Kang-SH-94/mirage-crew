// =============================================================================
// TraderBodyLayout.cs
// 역할: 야영지 상인 "저울지기"의 움직이는 부분(고개 돌리기·인사)과 등짐이 서로 뚫고 지나가지 않게 하는 치수와 검사.
// 붙이는 곳: 붙이지 않는다. TraderNpcBuilder(모양 만들기)와 TraderNpc(몸짓)가 이 값을 같이 쓰고, 자동 테스트가 확인한다.
//
// 왜 따로 두나: 2026-12-13 테스트에서 "저울지기 움직임에 맞춰 상체가 관통된다"는 지적이 나왔다.
//   - 고개 묶음의 회전 기준점이 목이 아니라 머리 위 1m 허공에 잡혀 있어서, 인사(고개 숙이기)를 하면 머리 전체가 가슴 속으로 밀려들었다.
//   - 고개를 55도까지 돌리면 삿갓 가장자리 방울이 등 뒤 지게(기둥·가로대·깔개 꾸러미)를 뚫고 지나갔다.
//   - 지게 꼭대기(2.05m)가 삿갓 챙 밑면보다 높아 가만히 있어도 챙을 뚫었다.
// 이 숫자들을 한곳에 모으고 테스트로 묶어 두면, 누가 각도나 지게 높이를 바꿔도 다시 뚫리는지 자동 검사가 잡는다.
//
// 좌표: 저울지기 뿌리 기준, 위 = +y, 앞(모닥불 쪽) = +z. 단위는 미터와 도.
// =============================================================================
using System;

public static class TraderBodyLayout
{
    // ---- 고개 (TraderNpc) ----
    /// <summary>고개 회전 기준점 높이 (목 꼭대기). 이 점을 축으로 돌아야 머리가 제자리에서 돈다.</summary>
    public const float HeadPivotHeight = 1.8f;
    /// <summary>고개 회전 기준점의 앞쪽 거리 (목이 몸 중심보다 조금 앞에 있다)</summary>
    public const float HeadPivotForward = 0.05f;
    /// <summary>고개를 좌우로 돌리는 최대 각도. 이보다 크면 삿갓 방울이 등 뒤 지게에 닿는다 (테스트가 확인).</summary>
    public const float MaxHeadYaw = 35f;
    /// <summary>인사로 고개를 숙이는 최대 각도. 이보다 크면 가면 아래 끝이 숄(어깨 천)에 닿는다.</summary>
    public const float MaxNodAngle = 10f;

    // ---- 삿갓 ----
    /// <summary>삿갓 중심의 앞쪽 거리 (머리 중심과 같다)</summary>
    public const float HatCenterForward = 0.07f;
    /// <summary>삿갓 챙 끝 반지름</summary>
    public const float HatBrimRadius = 0.555f;
    /// <summary>방울이 매달린 반지름 (챙 끝 조금 안쪽)</summary>
    public const float CharmRadius = 0.53f;
    /// <summary>방울 줄 위 끝 높이와 방울 아래 끝 높이 (가장 길게 늘어진 방울 기준)</summary>
    public const float CharmTop = 2.02f;
    public const float CharmBottom = 1.87f;

    /// <summary>
    /// 방울 자리 (도). 0도 = 오른쪽, 90도 = 뒤, 180도 = 왼쪽, 270도(-90도) = 앞.
    /// 뒤쪽(지게가 있는 쪽)은 비우고 옆·옆앞에만 단다. 고개를 MaxHeadYaw만큼 돌려도 뒤쪽 금지 구역에 들어가지 않는다.
    /// 가면은 앞 ±0.15m 폭이라 옆앞(-55도, 235도) 방울은 얼굴을 가리지 않는다.
    /// </summary>
    public static readonly float[] CharmDegrees = { -55f, -30f, -5f, 185f, 210f, 235f };

    /// <summary>방울이 가면 안 되는 뒤쪽 구역 (도, 몸 기준). 지게 기둥(x ±0.26)·깔개 꾸러미(x ±0.33)가 방울 원과 만나는 각도에 여유를 더했다.</summary>
    public const float PackBandStart = 35f;
    public const float PackBandEnd = 145f;

    // ---- 지팡이 (오른손) ----
    /// <summary>지팡이가 서는 자리: 오른쪽 거리, 앞쪽 거리. 삿갓 챙(반지름 0.555m) 밖이어야 한다 (예전 0.42, 0.36은 챙을 뚫었다).</summary>
    public const float StaffSide = 0.55f;
    public const float StaffForward = 0.42f;
    /// <summary>지팡이 반지름 (가죽 감김 포함)</summary>
    public const float StaffRadius = 0.036f;

    // ---- 지게 (등짐) ----
    /// <summary>지게 틀이 몸 중심에서 뒤로 떨어진 거리</summary>
    public const float PackBack = 0.37f;
    /// <summary>지게 기둥 꼭대기 높이 (예전 2.05m: 삿갓 챙을 뚫었다)</summary>
    public const float FramePostTop = 1.92f;
    /// <summary>지게 기둥 꼭대기의 옆 거리 (기둥은 위로 갈수록 조금 안으로 모인다)</summary>
    public const float FramePostTopSide = 0.234f;
    /// <summary>지게 맨 위 가로대 높이와 굵기</summary>
    public const float FrameTopBarHeight = 1.88f; // 깔개 꾸러미를 받치듯 바로 앞에 닿는 높이 (더 낮으면 꾸러미를 뚫는다)
    public const float FrameBarRadius = 0.022f;
    /// <summary>깔개 꾸러미(눕힌 원통) 중심 높이, 등에서 더 뒤로 나온 거리, 반지름 (끈 굵기 포함)</summary>
    public const float BundleHeight = 1.78f;
    public const float BundleOut = 0.18f;
    public const float BundleRadius = 0.205f;
    /// <summary>쇠띠 상자 윗면 높이 (깔개 꾸러미가 이 위에 얹힌다)</summary>
    public const float CrateTop = 1.57f;

    // ---- 숄 (어깨를 덮는 두꺼운 천, 숨쉬기로 오르내리는 상체 묶음) ----
    /// <summary>숄 돌림 모양의 옆모습: 반지름, 높이 번갈아 (아래 → 위). TraderNpcBuilder가 이 값으로 숄을 만든다.</summary>
    public static readonly float[] ShawlProfile = { 0.43f, 1.22f, 0.42f, 1.3f, 0.38f, 1.44f, 0.3f, 1.56f, 0.2f, 1.65f, 0.11f, 1.69f };
    /// <summary>숄 앞뒤 납작함 (옆 반지름 대비 앞 반지름 비율)</summary>
    public const float ShawlDepth = 0.8f;
    /// <summary>숄이 몸 중심보다 뒤로 놓인 거리</summary>
    public const float ShawlBack = 0.03f;
    /// <summary>숨쉬기로 상체가 오르내리는 최대 높이 (TraderNpc.breatheHeight 기본값)</summary>
    public const float BreatheHeight = 0.012f;

    /// <summary>
    /// 높이 height에서 숄 앞면의 앞쪽 거리. 숨을 들이쉬어 숄이 가장 높이 올라간 때(가장 앞으로 나온 때)를 돌려준다.
    /// 숄보다 위면 음의 무한대.
    /// </summary>
    public static float ShawlFrontAt(float height)
    {
        float front = float.NegativeInfinity;
        // 숨쉬기 범위 안 여러 높이를 보고 가장 앞으로 나온 값을 쓴다
        for (int k = 0; k <= 4; k++)
        {
            float shifted = height - BreatheHeight * k / 4f;
            float radius = ProfileRadiusAt(ShawlProfile, shifted);
            if (!float.IsNegativeInfinity(radius))
            {
                front = Math.Max(front, radius * ShawlDepth - ShawlBack);
            }
        }
        return front;
    }

    /// <summary>
    /// 삿갓 챙 밑면 높이. r = 삿갓 중심에서 떨어진 수평 거리. 챙 밖이면 음의 무한대(덮지 않음).
    /// 모양은 TraderNpcBuilder의 삿갓 돌림 모양 아랫면 점(0.12, 2.155) (0.3, 2.1) (0.555, 2.015)과 같다.
    /// </summary>
    public static float HatUndersideHeight(float r)
    {
        if (r > HatBrimRadius)
        {
            return float.NegativeInfinity;
        }
        if (r <= 0.3f)
        {
            return Lerp(2.155f, 2.1f, Clamp01((r - 0.12f) / 0.18f));
        }
        return Lerp(2.1f, 2.015f, (r - 0.3f) / (HatBrimRadius - 0.3f));
    }

    /// <summary>방울 하나가 고개를 ±maxYaw 돌리는 동안 뒤쪽 금지 구역(지게)에 들어가는지. 들어가지 않으면 true.</summary>
    public static bool CharmSweepClearsPack(float charmDegree, float maxYaw)
    {
        // 돌아가는 범위 [c - yaw, c + yaw]를 1도 간격으로 훑는다 (계산이 가벼워 단순하게)
        int steps = (int)Math.Ceiling(maxYaw * 2f) + 1;
        for (int i = 0; i <= steps; i++)
        {
            float angle = charmDegree - maxYaw + 2f * maxYaw * i / steps;
            float wrapped = Wrap360(angle);
            if (wrapped > PackBandStart && wrapped < PackBandEnd)
            {
                return false;
            }
        }
        return true;
    }

    /// <summary>
    /// 고개 묶음 안 부품이 숙이기(pitch) nodDegrees만큼 기울었을 때의 높이·앞쪽 거리.
    /// height/forward는 뿌리 기준 원래 자리. 기준점(목 꼭대기)을 축으로 돈다.
    /// </summary>
    public static void RotateAboutHeadPivot(float height, float forward, float nodDegrees, out float newHeight, out float newForward)
    {
        double a = nodDegrees * Math.PI / 180.0;
        double dy = height - HeadPivotHeight;
        double dz = forward - HeadPivotForward;
        // 앞으로 숙이면 앞쪽(+z)이 아래(-y)로 내려간다
        newHeight = (float)(HeadPivotHeight + dy * Math.Cos(a) - dz * Math.Sin(a));
        newForward = (float)(HeadPivotForward + dy * Math.Sin(a) + dz * Math.Cos(a));
    }

    // 돌림 모양 옆모습(반지름, 높이 번갈아)에서 높이 h의 반지름. 범위 밖이면 음의 무한대.
    private static float ProfileRadiusAt(float[] pairs, float h)
    {
        for (int i = 0; i + 3 < pairs.Length; i += 2)
        {
            float r0 = pairs[i], h0 = pairs[i + 1], r1 = pairs[i + 2], h1 = pairs[i + 3];
            if (h >= h0 && h <= h1)
            {
                return Lerp(r0, r1, (h - h0) / (h1 - h0));
            }
        }
        return float.NegativeInfinity;
    }

    private static float Wrap360(float degrees)
    {
        float r = degrees % 360f;
        return r < 0f ? r + 360f : r;
    }

    private static float Lerp(float a, float b, float t)
    {
        return a + (b - a) * t;
    }

    private static float Clamp01(float t)
    {
        return t < 0f ? 0f : (t > 1f ? 1f : t);
    }
}
