// =============================================================================
// FirstPersonLookMathTests.cs
// 역할: 1인칭으로 내려다볼 때 내 배가 시야를 가리지 않는지 숫자로 지킨다 (FirstPersonLookMath).
// 2026-12-13 테스트 지적: "아래를 봤을 때 배가 너무 튀어나와서 시야를 가려".
// 숫자 출처 (몸 치수를 바꾸면 여기도 같이 바꾼다):
//   눈 높이 1.8m = 몸 가운데 1.1m + PlayerCameraController.eyeHeight 0.7
//   배 가장 나온 곳 = MaskCrewCharacterBuilder HipHeight 0.54 + Torso 캡슐 가운데 0.47 → 발에서 1.01m,
//                     앞면 = 캡슐 지름 1 × z 배율 0.78 ÷ 2 → 몸 가운데에서 0.39m 앞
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
    private const float MaxLean = 0.3f;          // PlayerCameraController.lookDownLean 기본값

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
}
