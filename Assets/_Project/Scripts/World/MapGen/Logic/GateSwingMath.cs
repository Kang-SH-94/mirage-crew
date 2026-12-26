// =============================================================================
// GateSwingMath.cs
// 역할: 경첩 문(매듭 울타리 등)이 열렸을 때 문 끝이 어디에 오는지, 옆 벽에 박히지 않는지,
//       사람이 지나갈 틈이 남는지를 엔진 없이 계산한다. 붙이는 곳 없음 (FenceBuilder와 테스트가 부른다).
// 2026-12-13 테스트 지적: "울타리를 열고 난 후 나무가 벽에 들어가 버려, 90도로 열 필요는 없어".
//   100도로 젖히면 문 끝이 경첩 기둥보다 바깥(벽 쪽)으로 넘어간다.
// 좌표: 문 가운데가 0, 경첩은 왼쪽(-x), 닫힌 문은 +x로 뻗고, 열면 -z(문 뒤)로 젖혀진다 (Unity y축 회전과 같은 방향).
// =============================================================================
using System;

public static class GateSwingMath
{
    // 열린 문 끝의 x 위치. hingeX = 경첩 x, length = 문짝 길이, swingDegrees = 젖힌 각도
    public static float OpenTipX(float hingeX, float length, float swingDegrees)
    {
        // Unity에서 y축으로 swing만큼 돌리면 +x 방향이 (cos, 0, -sin)이 된다
        return hingeX + length * (float)Math.Cos(swingDegrees * Math.PI / 180.0);
    }

    // 열린 문짝이 차지하는 가장 왼쪽 x (경첩과 문 끝 중 작은 쪽). 이 값이 벽(길 가장자리)보다 안쪽이어야 한다.
    public static float OpenLeftmostX(float hingeX, float length, float swingDegrees)
    {
        return Math.Min(hingeX, OpenTipX(hingeX, length, swingDegrees));
    }

    // 열린 뒤 사람이 지나갈 수 있는 폭: 문 끝(또는 경첩)부터 반대쪽 기둥 안쪽까지
    public static float OpenPassageWidth(float hingeX, float length, float swingDegrees, float otherPostInnerX)
    {
        float right = Math.Max(hingeX, OpenTipX(hingeX, length, swingDegrees));
        return otherPostInnerX - right;
    }
}
