// =============================================================================
// SignalShapeBuilder.cs  (에디터 전용)
// 역할: 심리전 도구가 세우는 신호의 겉모습 두 가지를 코드로 만든다.
//         신호탄: 멀리서도 보이는 연기 기둥 + 타는 꼭대기 + 땅에 박힌 신호탄 통과 그을린 돌
//         위조 표식: 땅에 꽂은 말뚝과 화살 팻말(진짜 길표식과 똑같이 생겼다), 묶은 천, 받침 돌
// 붙이는 곳: 붙이지 않는다. RewardSystemBuilder가 "Signals" 오브젝트를 만들 때 견본으로 부른다.
//
// 규칙(CLAUDE.md 11번): 단순 도형을 그대로 쓰지 않고(끈, 받침 돌, 균열), 땅에 박혀 있게 하고, 빛은 그림자 없이 깜빡이지 않게 한다.
//   기둥은 반투명 판이 아니라 속이 찬 가는 원뿔대 (아래에서 봐도 판이 보이지 않는다).
// 기준점: 바닥 가운데가 땅에 닿는 곳이다. 앞쪽(+Z)이 화살이 가리키는 방향이다.
// =============================================================================
using UnityEngine;

public static class SignalShapeBuilder
{
    public static GameObject BuildFlare(Transform parent, Material smoke, Material fire, Material stone, Material dark)
    {
        GameObject root = new GameObject("FlareTemplate");
        root.transform.SetParent(parent, false);
        Transform t = root.transform;

        // 땅: 그을린 돌 세 개가 둥글게 둘러싼 자리와 꽂힌 신호탄 통
        for (int i = 0; i < 3; i++)
        {
            float angle = i * 120f + 20f;
            Vector3 pos = new Vector3(Mathf.Sin(angle * Mathf.Deg2Rad) * 0.32f, 0.07f, Mathf.Cos(angle * Mathf.Deg2Rad) * 0.32f);
            Place(t, "Rock", NatureMeshLibrary.GetLumpySphere("Lumpy_SignalRock", 1, 0.06f, 201 + i), stone, pos, Vector3.zero, new Vector3(0.16f, 0.1f, 0.13f));
        }
        Place(t, "Soot", NatureMeshLibrary.GetLumpySphere("Lumpy_SignalSoot", 1, 0.05f, 204), dark, new Vector3(0f, 0.01f, 0f), Vector3.zero, new Vector3(0.38f, 0.02f, 0.38f));
        Place(t, "Canister", NatureMeshLibrary.GetTaperedCylinder("Taper_SignalCanister", 0.05f, 0.045f, 0.34f, 8), fire,
            new Vector3(0f, 0f, 0f), Vector3.zero, Vector3.one);
        Place(t, "CanisterBand", NatureMeshLibrary.GetTaperedCylinder("Taper_SignalBand", 0.055f, 0.055f, 0.03f, 8), dark,
            new Vector3(0f, 0.2f, 0f), Vector3.zero, Vector3.one);

        // 기둥: 굵은 연기 기둥 안에 가는 불꽃 기둥, 위로 갈수록 가늘고 흐려진다 (깜빡임 없음)
        Place(t, "SmokeColumn", NatureMeshLibrary.GetTaperedCylinder("Taper_SignalSmoke", 0.32f, 0.1f, 16f, 10), smoke,
            new Vector3(0f, 0.34f, 0f), Vector3.zero, Vector3.one);
        Place(t, "FireCore", NatureMeshLibrary.GetTaperedCylinder("Taper_SignalCore", 0.16f, 0.05f, 11f, 8), fire,
            new Vector3(0f, 0.34f, 0f), Vector3.zero, Vector3.one);
        Place(t, "FireTip", NatureMeshLibrary.GetLumpySphere("Lumpy_SignalTip", 1, 0.08f, 205), fire,
            new Vector3(0f, 11.6f, 0f), Vector3.zero, new Vector3(0.28f, 0.42f, 0.28f));

        // 빛: 기둥 아래쪽에서 땅과 가까운 곳을 따뜻하게. 그림자 없음, 깜빡임 없음.
        GameObject lightObject = new GameObject("Glow");
        lightObject.transform.SetParent(t, false);
        lightObject.transform.localPosition = new Vector3(0f, 1.6f, 0f);
        Light glow = lightObject.AddComponent<Light>();
        glow.type = LightType.Point;
        glow.color = new Color(1f, 0.62f, 0.34f);
        glow.intensity = 1.4f;
        glow.range = 14f;
        glow.shadows = LightShadows.None;

        DisableShadows(root);
        return root;
    }

    public static GameObject BuildMarker(Transform parent, Material paint, Material wood, Material cloth, Material stone, Material dark)
    {
        GameObject root = new GameObject("MarkerTemplate");
        root.transform.SetParent(parent, false);
        Transform t = root.transform;

        // 받침 돌 셋 (말뚝이 땅에 박힌 것처럼)
        for (int i = 0; i < 3; i++)
        {
            float angle = i * 120f + 50f;
            Vector3 pos = new Vector3(Mathf.Sin(angle * Mathf.Deg2Rad) * 0.1f, 0.03f, Mathf.Cos(angle * Mathf.Deg2Rad) * 0.1f);
            Place(t, "BaseRock", NatureMeshLibrary.GetLumpySphere("Lumpy_MarkerRock", 1, 0.06f, 211 + i), stone, pos, Vector3.zero, new Vector3(0.07f, 0.05f, 0.06f));
        }
        // 말뚝: 아래가 굵은 나무 기둥, 윗머리는 둥글게 깎였다
        Place(t, "Post", NatureMeshLibrary.GetTaperedCylinder("Taper_MarkerPost", 0.045f, 0.035f, 1.05f, 8), wood, Vector3.zero, Vector3.zero, Vector3.one);
        Place(t, "PostCap", NatureMeshLibrary.GetLumpySphere("Lumpy_MarkerCap", 1, 0.03f, 214), wood, new Vector3(0f, 1.05f, 0f), Vector3.zero, new Vector3(0.04f, 0.03f, 0.04f));

        // 화살 팻말: 널빤지 + 뾰족한 머리(앞쪽 +Z). 널빤지는 말뚝에 못으로 박힌다.
        Transform sign = new GameObject("Sign").transform;
        sign.SetParent(t, false);
        sign.localPosition = new Vector3(0f, 0.86f, 0.05f);
        Place(sign, "Board", ProceduralMeshLibrary.GetRoundedBox("RBox_MarkerBoard", new Vector3(0.05f, 0.2f, 0.52f), 0.012f, 2), paint,
            new Vector3(0f, 0f, 0.1f), Vector3.zero, Vector3.one);
        Place(sign, "ArrowHead", ProceduralMeshLibrary.GetCone("Cone_MarkerHead", 0.14f, 0.22f, 4), paint,
            new Vector3(0f, 0f, 0.46f), new Vector3(90f, 0f, 0f), new Vector3(0.38f, 1f, 1f));
        Place(sign, "Stripe", ProceduralMeshLibrary.GetRoundedBox("RBox_MarkerStripe", new Vector3(0.056f, 0.03f, 0.36f), 0.006f, 2), dark,
            new Vector3(0f, 0f, 0.1f), Vector3.zero, Vector3.one);
        for (int side = -1; side <= 1; side += 2)
        {
            Place(sign, "Nail", NatureMeshLibrary.GetLumpySphere("Lumpy_MarkerNail", 1, 0.01f, 215), dark,
                new Vector3(0f, 0.07f, -0.1f + (side + 1) * 0.06f), Vector3.zero, new Vector3(0.03f, 0.016f, 0.016f));
        }
        // 말뚝에 묶은 낡은 천 조각 (바람에 한쪽으로 처진 모양)
        Place(t, "ClothKnot", NatureMeshLibrary.GetLumpySphere("Lumpy_MarkerKnot", 1, 0.03f, 216), cloth, new Vector3(0f, 0.6f, 0f), Vector3.zero, new Vector3(0.06f, 0.035f, 0.06f));
        Place(t, "ClothTail", ProceduralMeshLibrary.GetRoundedBox("RBox_MarkerCloth", new Vector3(0.025f, 0.22f, 0.05f), 0.008f, 2), cloth,
            new Vector3(0.05f, 0.5f, 0f), new Vector3(0f, 0f, -14f), Vector3.one);

        DisableShadows(root);
        return root;
    }

    // 작은 부품이라 그림자를 끈다 (CLAUDE.md: 작은 부품은 그림자를 끄고 비용을 줄인다)
    private static void DisableShadows(GameObject root)
    {
        foreach (MeshRenderer meshRenderer in root.GetComponentsInChildren<MeshRenderer>())
        {
            meshRenderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        }
    }

    private static void Place(Transform parent, string name, Mesh mesh, Material material, Vector3 localPosition, Vector3 localEuler, Vector3 scale)
    {
        NatureDecorator.CreateMeshObject(name, parent, mesh, material, localPosition, Quaternion.Euler(localEuler), scale, local: true);
    }
}
