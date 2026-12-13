// =============================================================================
// FirstPersonLookMathTests.cs
// 역할: 1인칭으로 내려다볼 때 내 배가 시야를 가리지 않는지 숫자로 지킨다 (FirstPersonLookMath).
// 2026-12-13 테스트 지적: "아래를 봤을 때 배가 너무 튀어나와서 시야를 가려".
// 숫자 출처 (몸 치수를 바꾸면 여기도 같이 바꾼다):
//   눈 높이 1.8m = 몸 가운데 1.1m + PlayerCameraController.eyeHeight 0.7
//   배 가장 나온 곳 = MaskCrewCharacterBuilder HipHeight 0.54 + Torso 캡슐 가운데 0.47 → 발에서 1.01m,
//                     앞면 = 캡슐 지름 1 × z 배율 0.78 ÷ 2 → 몸 가운데에서 0.39m 앞
//   배 앞면 세로 면: 위 = 캡슐 원통 윗끝 0.54 + 0.47 + 0.275 → 발에서 1.285m, 아래 = 허리띠 0.54 + 0.24 → 0.78m
//   앞면 거리(허리띠 포함, 가장 튀어나온 곳) = 허리띠 고리 0.42 × 0.945 + 굵기 0.035 → 0.432m
//   1인칭 얇은 몸통 = 앞뒤 두께 × FirstPersonBodyHider.slimDepth 0.5 → 0.216m
//   세로 시야각 60도 = GameSettingsData.fieldOfView 기본값
// =============================================================================
using NUnit.Framework;

public class FirstPersonLookMathTests
{
    private const float EyeHeight = 1.8f;
    private const float EyeForward = 0.1f;       // PlayerCameraController.eyeForward 기본값
    private const float BellyHeight = 1.01f;
    private const float BellyFront = 0.39f;
    private const float MaxPitch = 80f;          // PlayerCameraController.maxPitch 기본값
    private const float LeanStartPitch = 20f;    // PlayerCameraController.leanStartPitch 기본값
    private const float MaxLean = 0.35f;          // PlayerCameraController.lookDownLean 기본값
    private const float BellyTopHeight = 1.285f;
    private const float BellyBottomHeight = 0.78f;
    private const float BellyFrontWithBelt = 0.432f;
    private const float SlimDepth = 0.5f;        // FirstPersonBodyHider.slimDepth 기본값
    private const float VerticalFov = 60f;

    [Test]
    public void OldEye_LookingStraightDown_HitsBelly()
    {
        // 예전(앞으로 내밀지 않음)에는 끝까지 내려다본 시선이 배에 막혔다. 버그를 다시 보여 주는 기준.
        float reach = FirstPersonLookMath.SightForwardAtHeight(EyeHeight, EyeForward, MaxPitch, BellyHeight);
        Assert.Less(reach, BellyFront);
    }

    [Test]
    public void LeanedEye_LookingStraightDown_ClearsBelly()
    {
        float lean = FirstPersonLookMath.LookDownLean(MaxPitch, LeanStartPitch, MaxPitch, MaxLean);
        float reach = FirstPersonLookMath.SightForwardAtHeight(EyeHeight, EyeForward + lean, MaxPitch, BellyHeight);
        // 화면 가운데 시선이 배 앞면보다 10cm 넘게 앞으로 지나가야 발밑 땅이 보인다
        Assert.Greater(reach, BellyFront + 0.1f);
    }

    [Test]
    public void LeanedEye_StaysInsideBody()
    {
        // 눈을 너무 내밀면 몸 반지름(0.5m) 밖으로 나가 벽 속이 보일 수 있다
        float lean = FirstPersonLookMath.LookDownLean(MaxPitch, LeanStartPitch, MaxPitch, MaxLean);
        Assert.Less(EyeForward + lean, 0.5f);
    }

    [Test]
    public void NoLean_WhenLookingAhead()
    {
        Assert.AreEqual(0f, FirstPersonLookMath.LookDownLean(0f, LeanStartPitch, MaxPitch, MaxLean));
        Assert.AreEqual(0f, FirstPersonLookMath.LookDownLean(-40f, LeanStartPitch, MaxPitch, MaxLean));
        Assert.AreEqual(0f, FirstPersonLookMath.LookDownLean(LeanStartPitch, LeanStartPitch, MaxPitch, MaxLean));
    }

    [Test]
    public void Lean_GrowsSmoothly_AndStopsAtMax()
    {
        float previous = 0f;
        for (float pitch = LeanStartPitch; pitch <= MaxPitch; pitch += 5f)
        {
            float lean = FirstPersonLookMath.LookDownLean(pitch, LeanStartPitch, MaxPitch, MaxLean);
            Assert.GreaterOrEqual(lean, previous);
            Assert.LessOrEqual(lean - previous, 0.05f); // 5도 돌릴 때 5cm 넘게 튀지 않는다
            previous = lean;
        }
        Assert.AreEqual(MaxLean, FirstPersonLookMath.LookDownLean(90f, LeanStartPitch, MaxPitch, MaxLean), 0.0001f);
    }

    // ---- 2026-12-13 두 번째 지적: "아직 1인칭에서 배가 너무 튀어나와 보여. 완전 아래를 바라봐야 조금 보일 정도로"

    private static float BellyFraction(float pitch, float bellyFront)
    {
        float lean = FirstPersonLookMath.LookDownLean(pitch, LeanStartPitch, MaxPitch, MaxLean);
        return FirstPersonLookMath.BellyScreenFraction(EyeHeight, EyeForward + lean, pitch, BellyTopHeight, BellyBottomHeight, bellyFront, VerticalFov);
    }

    [Test]
    public void FullBelly_LookingStraightDown_FillsTooMuch()
    {
        // 예전 몸통(허리띠 앞면 0.43m)은 끝까지 내려다보면 화면 아래 1/3 넘게 배였다. 버그를 다시 보여 주는 기준.
        Assert.Greater(BellyFraction(MaxPitch, BellyFrontWithBelt), 0.25f);
    }

    [Test]
    public void SlimBelly_HiddenUntilLookingAlmostStraightDown()
    {
        // 앞·45도·60도·70도 아래에서는 배가 화면에 들어오지 않는다
        Assert.AreEqual(0f, BellyFraction(0f, BellyFrontWithBelt * SlimDepth));
        Assert.AreEqual(0f, BellyFraction(45f, BellyFrontWithBelt * SlimDepth));
        Assert.AreEqual(0f, BellyFraction(60f, BellyFrontWithBelt * SlimDepth));
        Assert.AreEqual(0f, BellyFraction(70f, BellyFrontWithBelt * SlimDepth));
    }

    [Test]
    public void SlimBelly_LookingStraightDown_ShowsOnlyALittle()
    {
        // 끝까지 내려다보면 화면 아래쪽에 배가 "조금"(15% 아래) 보인다. 아예 0이면 몸이 없는 것처럼 보이니 조금은 남긴다.
        float fraction = BellyFraction(MaxPitch, BellyFrontWithBelt * SlimDepth);
        Assert.Greater(fraction, 0.02f);
        Assert.Less(fraction, 0.15f);
    }
}
