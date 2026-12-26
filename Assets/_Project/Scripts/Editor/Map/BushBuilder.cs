// =============================================================================
// BushBuilder.cs  (에디터 전용)
// 역할: 길가 덤불(수풀) 하나를 만든다. 낮고 둥근 잎 덩어리 여러 개 + 밑동의 마른 가지 + 풀 몇 포기.
//       덤불은 통과할 수 있다(충돌체 없음). 함정(올가미, 가시 발판)을 숨기는 데 쓰고,
//       함정이 없는 덤불도 길가 곳곳에 같이 둬서 "덤불 = 함정"으로 읽히지 않게 한다 (CLAUDE.md 11번 함정 규칙).
// 붙이는 곳: 어디에도 붙이지 않는다. TestMapBuilder(길가 덤불)와 GroundTrapShapes(올가미 밑동)가 부른다.
// 좌표: position = 덤불 밑동 가운데 (부모 기준 로컬). 크기 1 = 폭 약 1.4m, 높이 약 0.8m.
// =============================================================================
using UnityEngine;

public static class BushBuilder
{
    /// <summary>덤불 하나. 같은 seed면 같은 모양. 잎 덩어리 4~6개라 메시 수가 적다 (그림자 켜도 부담이 작다).</summary>
    public static Transform CreateBush(Transform parent, string name, Vector3 localPosition, float size, TestMapMaterials m, int seed)
    {
        System.Random random = new System.Random(seed);
        Transform bush = new GameObject(name).transform;
        bush.SetParent(parent, false);
        bush.localPosition = localPosition;
        bush.localRotation = Quaternion.Euler(0f, Next(random, 0f, 360f), 0f);

        // 잎 덩어리: 가운데 큰 것 하나 + 둘레 작은 것들. 아래쪽이 땅속으로 조금 들어가게 놓아 떠 보이지 않는다.
        Mesh leaves = NatureMeshLibrary.GetLumpySphere("Lumpy_Bush", 1, 0.16f, 33);
        int lumps = 4 + random.Next(3);
        for (int i = 0; i < lumps; i++)
        {
            bool center = i == 0;
            float angle = Next(random, 0f, Mathf.PI * 2f);
            float distance = center ? 0f : Next(random, 0.3f, 0.55f) * size;
            float radius = (center ? 0.5f : Next(random, 0.28f, 0.4f)) * size;
            Vector3 position = new Vector3(Mathf.Cos(angle) * distance, radius * 0.55f, Mathf.Sin(angle) * distance);
            // 색은 지역 잎 두 가지를 섞어 한 덤불 안에서도 얼룩지게
            Material material = random.NextDouble() < 0.6 ? m.leavesOlive : m.leavesSage;
            NatureDecorator.CreateMeshObject("BushLeaves", bush, leaves, material, position,
                Quaternion.Euler(0f, Next(random, 0f, 360f), 0f), new Vector3(radius, radius * 0.75f, radius), local: true);
        }

        // 밑동 마른 가지 몇 개 (잎 사이로 살짝 보인다)
        for (int i = 0; i < 3; i++)
        {
            float angle = Next(random, 0f, Mathf.PI * 2f);
            Vector3 from = new Vector3(Mathf.Cos(angle) * 0.1f, -0.05f, Mathf.Sin(angle) * 0.1f) * size;
            Vector3 to = new Vector3(Mathf.Cos(angle) * 0.6f, Next(random, 0.25f, 0.5f), Mathf.Sin(angle) * 0.6f) * size;
            Vector3 direction = to - from;
            NatureDecorator.CreateMeshObject("BushTwig", bush, RegionMeshKit.Cylinder(0.022f, 0.008f, direction.magnitude, 5), m.bark,
                from, Quaternion.FromToRotation(Vector3.up, direction.normalized), Vector3.one, local: true);
        }

        // 둘레 마른 풀 (경계를 흐린다)
        TrapShapeBuilder.AddGrassRing(bush, m, 4, 0.7f * size, 0.8f, seed + 5);
        return bush;
    }

    private static float Next(System.Random random, float min, float max)
    {
        return min + (float)random.NextDouble() * (max - min);
    }
}
