// =============================================================================
// TripwireFit.cs  (에디터 전용)
// 역할: 줄 함정(굴러오는 바위, 흔들 통나무)의 가는 줄과 양 끝 말뚝을 실제 땅 높이에 맞춘다.
//       테스트 지적(2026-12-13): 오르막에서 줄이 땅에 묻히거나 공중에 떴다.
//       원인: 줄 모양을 만들 때 높이를 함정 가운데 땅 기준 9cm로 고정했다. 줄 양 끝(±1.7m)의 땅 높이는 비탈 때문에 서로 달랐다.
//       이제 함정을 자리에 놓은 뒤 줄을 따라 땅 높이를 재서 양 끝을 각자 땅 위 9cm에 걸고 (기울어진 줄),
//       가운데 땅이 볼록하면 줄 전체를 들어 올린다. 계산은 TripwireWireRules(테스트 있음).
// 붙이는 곳: 어디에도 붙이지 않는다. TrapPlacer.Place가 줄 함정을 놓은 직후 Fit을, TrapPlacementCheck가 Check를 부른다.
// =============================================================================
using UnityEngine;

public static class TripwireFit
{
    private const float WireHalf = 1.7f;   // 줄 반 길이: RiggedTrapShapes·ExtraTrapShapes의 줄과 같다
    private const int SampleCount = 9;     // 줄을 따라 땅을 재는 곳 수 (0.43m 간격)
    private const float PegAboveGround = 0.02f;

    /// <summary>함정 모양 루트 아래의 줄과 말뚝을 땅에 맞춘다. 줄이 없는 함정이면 아무것도 하지 않는다.</summary>
    public static void Fit(Transform shapeRoot)
    {
        Transform wire = FindWire(shapeRoot);
        if (wire == null)
        {
            return;
        }
        Transform visual = wire.parent;
        float[] ground = SampleGround(visual);
        TripwireWireRules.FitWire(ground, out float startY, out float endY);
        Vector3 startWorld = visual.TransformPoint(new Vector3(-WireHalf, 0f, 0f));
        Vector3 endWorld = visual.TransformPoint(new Vector3(WireHalf, 0f, 0f));
        startWorld.y = startY;
        endWorld.y = endY;
        TrapMotion.StretchBetween(wire, startWorld, endWorld, 0.006f);

        // 말뚝과 말뚝 돌도 각자 끝의 땅에 붙인다 (예전엔 가운데 땅 높이라 비탈에서 뜨거나 묻혔다)
        for (int i = 0; i < visual.childCount; i++)
        {
            Transform child = visual.GetChild(i);
            if (child.name != "WirePeg" && child.name != "PegStone")
            {
                continue;
            }
            float localX = visual.InverseTransformPoint(child.position).x;
            float groundHere = ground[localX < 0f ? 0 : ground.Length - 1];
            Vector3 p = child.position;
            p.y = groundHere + PegAboveGround;
            child.position = p;
        }
    }

    /// <summary>줄이 땅 위 알맞은 높이에 있는지 잰다. 아니면 이유를 돌려준다 (줄 함정이 아니면 true).</summary>
    public static bool Check(Transform shapeRoot, out string reason)
    {
        reason = null;
        Transform wire = FindWire(shapeRoot);
        if (wire == null)
        {
            return true;
        }
        Transform visual = wire.parent;
        float[] ground = SampleGround(visual);
        // 줄 실제 양 끝 높이 = 원기둥 가운데에서 세로축 방향으로 반 길이씩
        Vector3 axis = wire.up * wire.localScale.y; // 원기둥 기본 높이 2m, 스케일 y = 반 길이
        float a = wire.position.y - axis.y;
        float b = wire.position.y + axis.y;
        // 줄 방향이 -X → +X가 되도록 맞춘다
        if (visual.InverseTransformPoint(wire.position - axis).x > visual.InverseTransformPoint(wire.position + axis).x)
        {
            float swap = a; a = b; b = swap;
        }
        return TripwireWireRules.IsWireOk(ground, a, b, out reason);
    }

    // 줄 이름이 "Tripwire"이고 말뚝(WirePeg)이 같은 부모 아래에 있는 것만 (가짜 함정의 줄도 같은 구조)
    private static Transform FindWire(Transform root)
    {
        Transform[] all = root.GetComponentsInChildren<Transform>(true);
        for (int i = 0; i < all.Length; i++)
        {
            if (all[i].name == "Tripwire")
            {
                return all[i];
            }
        }
        return null;
    }

    private static float[] SampleGround(Transform visual)
    {
        float[] ground = new float[SampleCount];
        for (int i = 0; i < SampleCount; i++)
        {
            float x = Mathf.Lerp(-WireHalf, WireHalf, i / (float)(SampleCount - 1));
            Vector3 world = visual.TransformPoint(new Vector3(x, 0f, 0f));
            ground[i] = TrapGround.HeightAt(world.x, world.z);
        }
        return ground;
    }
}
