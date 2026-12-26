// =============================================================================
// TraderBodyLayoutTests.cs  (자동 테스트, 에디터 전용)
// 역할: 저울지기(야영지 상인)가 고개를 돌리고 인사할 때 몸·등짐을 뚫지 않는지 치수로 확인한다.
//       2026-12-13 테스트 지적 "저울지기 움직임에 맞춰 상체가 관통된다"가 다시 생기지 않게 한다.
// 실행: Unity 메뉴 Window(창) → General(일반) → Test Runner(테스트 실행기) → EditMode 탭 → Run All(모두 실행)
// =============================================================================
using NUnit.Framework;

public class TraderBodyLayoutTests
{
    [Test]
    public void HatCharms_NeverSweepIntoPack_WhileLookingAround()
    {
        foreach (float degree in TraderBodyLayout.CharmDegrees)
        {
            Assert.IsTrue(TraderBodyLayout.CharmSweepClearsPack(degree, TraderBodyLayout.MaxHeadYaw),
                "방울 " + degree + "도가 고개를 돌리면 등 뒤 지게를 뚫는다");
        }
    }

    [Test]
    public void OldLayout_BackCharmWithWideYaw_IsCaught()
    {
        // 예전 값(뒤쪽 70도 방울, 55도 고개 돌리기)은 검사가 실패로 잡아야 한다
        Assert.IsFalse(TraderBodyLayout.CharmSweepClearsPack(70f, 55f));
        Assert.IsFalse(TraderBodyLayout.CharmSweepClearsPack(10f, 55f));
    }

    [Test]
    public void FramePosts_StayBelowHatBrim()
    {
        float back = TraderBodyLayout.PackBack + 0.02f + TraderBodyLayout.HatCenterForward;
        float r = (float)System.Math.Sqrt(TraderBodyLayout.FramePostTopSide * TraderBodyLayout.FramePostTopSide + back * back);
        Assert.Less(TraderBodyLayout.FramePostTop + 0.03f, TraderBodyLayout.HatUndersideHeight(r), "지게 기둥 꼭대기가 삿갓 챙에 닿는다");
        // 맨 위 가로대: 기둥 사이 어디든 챙 밑에 있어야 한다
        for (float x = -0.27f; x <= 0.27f; x += 0.03f)
        {
            float rb = (float)System.Math.Sqrt(x * x + back * back);
            Assert.Less(TraderBodyLayout.FrameTopBarHeight + TraderBodyLayout.FrameBarRadius + 0.03f, TraderBodyLayout.HatUndersideHeight(rb));
        }
    }

    [Test]
    public void Bundle_FitsBetweenCrateAndHatBrim()
    {
        Assert.GreaterOrEqual(TraderBodyLayout.BundleHeight - TraderBodyLayout.BundleRadius, TraderBodyLayout.CrateTop - 0.001f,
            "깔개 꾸러미가 상자를 뚫는다");
        float centerZ = -(TraderBodyLayout.PackBack + TraderBodyLayout.BundleOut);
        float rad = TraderBodyLayout.BundleRadius;
        for (float x = -0.33f; x <= 0.33f; x += 0.03f)
        {
            for (float dz = -rad; dz <= rad; dz += 0.01f)
            {
                float z = centerZ + dz;
                float top = TraderBodyLayout.BundleHeight + (float)System.Math.Sqrt(System.Math.Max(0f, rad * rad - dz * dz));
                float dzHat = z - TraderBodyLayout.HatCenterForward;
                float r = (float)System.Math.Sqrt(x * x + dzHat * dzHat);
                if (r > TraderBodyLayout.HatBrimRadius)
                {
                    continue; // 챙 밖: 위를 덮는 것이 없다
                }
                Assert.Less(top + 0.02f, TraderBodyLayout.HatUndersideHeight(r), "깔개 꾸러미가 삿갓 챙에 닿는다 (x " + x + ", z " + z + ")");
            }
        }
    }

    [Test]
    public void Nod_KeepsMaskAndChinTiesInFrontOfShawl()
    {
        // 고개 묶음에서 가장 아래·앞에 있는 점: 가면 아래 끝 뒷면, 턱끈 끝
        float[,] points = { { 1.65f, 0.29f }, { 1.68f, 0.27f } };
        for (int i = 0; i < points.GetLength(0); i++)
        {
            for (float nod = 0f; nod <= TraderBodyLayout.MaxNodAngle; nod += 1f)
            {
                TraderBodyLayout.RotateAboutHeadPivot(points[i, 0], points[i, 1], nod, out float h, out float f);
                Assert.Greater(f, TraderBodyLayout.ShawlFrontAt(h) + 0.02f, "인사할 때 " + i + "번 점이 숄을 뚫는다 (숙인 각도 " + nod + ")");
            }
        }
    }

    [Test]
    public void HeadPivot_IsAtNeck_NotFloatingAboveHead()
    {
        // 기준점이 머리 위 허공에 있으면 10도만 숙여도 머리가 크게 밀려난다. 목 기준이면 머리 중심(1.9m)은 2cm 안쪽만 움직인다.
        TraderBodyLayout.RotateAboutHeadPivot(1.9f, 0.1f, TraderBodyLayout.MaxNodAngle, out float h, out float f);
        Assert.Less(System.Math.Abs(f - 0.1f), 0.03f);
        Assert.Less(System.Math.Abs(h - 1.9f), 0.03f);
    }

    [Test]
    public void Staff_StandsOutsideHatBrim_EvenWhileNodding()
    {
        float dz = TraderBodyLayout.StaffForward - TraderBodyLayout.HatCenterForward;
        float r = (float)System.Math.Sqrt(TraderBodyLayout.StaffSide * TraderBodyLayout.StaffSide + dz * dz);
        // 인사로 고개를 숙이면 챙 앞쪽이 약간 앞으로 나온다: 챙 반지름 * (1 - cos)만큼이 아니라 넉넉히 2cm 여유
        Assert.Greater(r - TraderBodyLayout.StaffRadius, TraderBodyLayout.HatBrimRadius + 0.02f, "지팡이가 삿갓 챙을 뚫는다");
    }
}
