// =============================================================================
// PouchBuilder.cs  (에디터 전용)
// 역할: 끈으로 입구를 졸라 묶은 가죽 돈주머니를 만든다. 바닥에 떨어진 탐험가 주머니(LootShapeBuilder)와
//       보물 상자 속 주머니(RewardSystemBuilder)가 같이 쓴다.
//       테스트 지적 "주머니 디테일이 부족하다(갈색 덩어리)" → 한눈에 "돈주머니"로 읽히게 부분을 나눴다:
//         통통한 몸통(바닥이 눌려 앉음) + 졸라맨 목 + 위로 벌어진 주름진 입구 천 + 목에 두 번 감은 끈과 매듭,
//         늘어진 끈 두 가닥과 끝 매듭 + 옆면 꿰맨 솔기와 땀 + 덧댄 가죽 조각.
// 붙이는 곳: 어디에도 붙이지 않는다. 다른 빌더가 PouchBuilder.Build(...)를 부른다.
// 성능: 부품 약 20개, 삼각형 약 2천 개. 맵에 몇 개뿐이라 저사양 60fps에 영향이 거의 없다. 그림자는 몸통만 만든다.
// =============================================================================
using UnityEngine;

public static class PouchBuilder
{
    /// <summary>
    /// 주머니 하나를 만든다. basePoint = 바닥 가운데(땅·깔개 표면), radius = 몸통 반지름(보통 0.07~0.13m).
    /// leanDegrees만큼 옆으로 살짝 기울여(무게로 처진 느낌) 놓는다. 만든 묶음(Transform)을 돌려준다.
    /// </summary>
    public static Transform Build(Transform parent, string name, Vector3 basePoint, float radius, float leanDegrees,
        Material leather, Material seamLeather, Material rope, Material patch)
    {
        Transform pouch = new GameObject(name).transform;
        pouch.SetParent(parent, false);
        pouch.localPosition = basePoint;
        pouch.localRotation = Quaternion.Euler(0f, 0f, leanDegrees);

        // 1) 몸통: 매끈한 공을 납작하게 눌러 바닥이 땅에 앉게 (중심 높이 = 0.72 x 반지름, 아래 3%는 땅에 묻힘)
        float bodyHeight = radius * 0.78f;
        Vector3 bodyCenter = new Vector3(0f, bodyHeight * 0.92f, 0f);
        Mesh body = NatureMeshLibrary.GetLumpySphere("Lumpy_PouchBody", 2, 0.035f, 19);
        Place(pouch, "Body", body, leather, bodyCenter, Quaternion.identity, new Vector3(radius, bodyHeight, radius * 0.92f), true);

        // 2) 졸라맨 목: 몸통 꼭대기에서 위로 가늘어지는 짧은 원기둥 (천이 모여 잘록해진 곳)
        float bodyTop = bodyCenter.y + bodyHeight * 0.9f;
        float neckHeight = radius * 0.32f;
        Mesh neck = RegionMeshKit.Cylinder(radius * 0.42f, radius * 0.24f, neckHeight, 10);
        Place(pouch, "Neck", neck, leather, new Vector3(0f, bodyTop - radius * 0.08f, 0f), Quaternion.identity, Vector3.one, false);

        // 3) 입구 주름 천: 목 위로 꽃잎처럼 벌어진 가죽 자락 7장 (끝이 바깥·아래로 살짝 처진다)
        float neckTop = bodyTop - radius * 0.08f + neckHeight;
        Mesh flap = ProceduralMeshLibrary.GetRoundedBox("RBox_PouchFlap", new Vector3(1f, 1f, 1f), 0.25f, 2);
        for (int i = 0; i < 7; i++)
        {
            float angle = i * 360f / 7f + (i % 2) * 9f;
            Quaternion around = Quaternion.Euler(0f, angle, 0f);
            Quaternion tilt = around * Quaternion.Euler(28f + (i % 3) * 8f, 0f, 0f); // 바깥으로 젖혀짐
            Vector3 offset = around * new Vector3(0f, radius * 0.12f, radius * 0.17f);
            Place(pouch, "MouthFold", flap, leather, new Vector3(0f, neckTop, 0f) + offset, tilt,
                new Vector3(radius * 0.26f, radius * 0.36f, radius * 0.05f), false);
        }

        // 4) 끈: 목에 두 번 감은 고리 + 앞쪽 매듭 + 늘어진 두 가닥 (끝에 작은 매듭)
        Mesh loop = ProceduralMeshLibrary.GetTorus("Torus_PouchString", 1f, 0.12f, 18, 6);
        float loopY = bodyTop + neckHeight * 0.25f;
        for (int turn = 0; turn < 2; turn++)
        {
            float loopRadius = radius * (0.36f - turn * 0.04f);
            // 고리 메시는 XY 평면에 누워 있어 X축으로 90도 돌려 수평으로 감는다
            Place(pouch, "StringLoop", loop, rope, new Vector3(0f, loopY + turn * radius * 0.07f, 0f),
                Quaternion.Euler(90f, turn * 30f, turn * 4f), Vector3.one * loopRadius, false);
        }
        Vector3 knot = new Vector3(0f, loopY + radius * 0.04f, radius * 0.36f);
        Mesh knotMesh = NatureMeshLibrary.GetLumpySphere("Lumpy_PouchKnot", 1, 0.08f, 5);
        Place(pouch, "StringKnot", knotMesh, rope, knot, Quaternion.identity, Vector3.one * radius * 0.13f, false);
        Mesh tail = RegionMeshKit.Cylinder(radius * 0.035f, radius * 0.03f, 1f, 5);
        for (int side = -1; side <= 1; side += 2)
        {
            // 매듭에서 몸통 앞면을 따라 아래로 늘어진 끈 (원기둥을 아래로 뒤집어 매듭에서 시작)
            Vector3 tailEnd = knot + new Vector3(side * radius * 0.18f, -radius * 0.55f, radius * 0.22f);
            Vector3 direction = tailEnd - knot;
            Place(pouch, "StringTail", tail, rope, knot, Quaternion.FromToRotation(Vector3.up, direction.normalized),
                new Vector3(1f, direction.magnitude, 1f), false);
            Place(pouch, "StringEndKnot", knotMesh, rope, tailEnd, Quaternion.identity, Vector3.one * radius * 0.07f, false);
        }

        // 5) 옆면 솔기: 몸통 오른쪽을 위아래로 지나는 어두운 꿰맨 줄 + 가로 땀 다섯 개
        Mesh seam = ProceduralMeshLibrary.GetRoundedBox("RBox_PouchSeam", new Vector3(1f, 1f, 1f), 0.3f, 1);
        for (int i = 0; i < 5; i++)
        {
            float t = (i - 2) / 2.6f;                                  // -0.77 ~ 0.77 (몸통 위아래)
            float y = bodyCenter.y + t * bodyHeight * 0.85f;
            float x = radius * Mathf.Sqrt(Mathf.Max(0.05f, 1f - t * t)) * 0.99f; // 몸통 표면 위
            Place(pouch, "Stitch", seam, seamLeather, new Vector3(x, y, 0f), Quaternion.Euler(0f, 0f, -t * 50f),
                new Vector3(radius * 0.03f, radius * 0.025f, radius * 0.16f), false);
        }

        // 6) 덧댄 가죽 조각: 앞면 아래쪽 (닳아서 기운 자리). 색이 다른 천이라 손때 묻은 물건으로 보인다
        Mesh patchMesh = ProceduralMeshLibrary.GetRoundedBox("RBox_PouchPatch", new Vector3(1f, 1f, 1f), 0.3f, 2);
        Vector3 patchPoint = bodyCenter + new Vector3(-radius * 0.3f, -bodyHeight * 0.2f, radius * 0.85f);
        Place(pouch, "Patch", patchMesh, patch, patchPoint, Quaternion.Euler(-15f, -20f, 12f),
            new Vector3(radius * 0.42f, radius * 0.34f, radius * 0.04f), false);

        return pouch;
    }

    private static void Place(Transform parent, string name, Mesh mesh, Material material, Vector3 localPosition,
        Quaternion localRotation, Vector3 scale, bool castShadows)
    {
        GameObject part = NatureDecorator.CreateMeshObject(name, parent, mesh, material, localPosition, localRotation, scale, local: true);
        if (!castShadows)
        {
            // 작은 부품은 그림자를 만들지 않는다 (그림자 계산을 줄여 저사양에서 가볍게). 몸통 그림자가 대신한다
            part.GetComponent<MeshRenderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        }
    }
}
