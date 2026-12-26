// =============================================================================
// LanternBuilder.cs  (에디터 전용)
// 역할: 걸이 막대에 사슬로 매단 "진짜 랜턴" 모양을 만든다. 굴 입구 등불 기둥(PassageMouthBuilder)이 쓴다.
//         걸이 막대(기둥에서 뻗음) + 버팀목 → 사슬 고리 세 개 → 손잡이 고리 → 뚜껑(지붕) → 네 모서리 쇠 기둥과 위·아래 테
//         → 안쪽 따뜻한 빛 유리 + 심지 불꽃 → 빛(점 조명)은 불꽃 자리에서 나온다.
// 붙이는 곳: 어디에도 붙이지 않는다. 다른 빌더가 부른다.
//
// 왜 (테스트 지적): 예전 등불은 걸이 막대 아래 검은 상자와 빛나는 공이 따로 놀아 "빛이 허공에 떠" 보였다.
//   지금은 모든 조각이 위에서 아래로 이어져 매달려 있고, 빛나는 부분은 쇠 테 안에 갇혀 있다.
// 규칙: 빛은 그림자 없이, 깜빡임 없이 (CLAUDE.md 11번). 밝은 부분은 은은한 주황 (눈부시지 않게).
// =============================================================================
using UnityEngine;

public static class LanternBuilder
{
    /// <summary>
    /// 걸이 막대 hookStart(기둥 쪽) → hookEnd(끝)를 만들고, 끝에서 chainLength만큼 사슬로 랜턴을 매단다. 좌표는 parent 기준.
    /// </summary>
    public static void BuildHangingLantern(Transform parent, TestMapMaterials materials, Vector3 hookStart, Vector3 hookEnd, float chainLength)
    {
        Material iron = materials.plankDark; // 오래된 쇠 (어두운 색, 거친 결)

        // 걸이 막대: 기둥에서 바깥으로 뻗은 나무 막대 + 아래 45도 버팀목 (무게를 받친다)
        Mesh bar = NatureMeshLibrary.GetTaperedCylinder("Taper_LanternArm", 0.035f, 0.03f, 1f, 6);
        CreateBetween(parent, "LanternArm", bar, materials.bark, hookStart, hookEnd + (hookEnd - hookStart).normalized * 0.05f);
        Vector3 braceStart = hookStart + Vector3.down * 0.32f;
        Vector3 braceEnd = Vector3.Lerp(hookStart, hookEnd, 0.6f);
        CreateBetween(parent, "LanternBrace", bar, materials.bark, braceStart, braceEnd);
        BuildLanternAt(parent, materials, hookEnd, chainLength, 2.2f, 6f);
    }

    /// <summary>
    /// hangPoint(막대·용마루 아래 점)에서 사슬로 랜턴을 매단다. 걸이 막대 없이 천막 용마루 등에 걸 때 쓴다.
    /// lightIntensity를 0으로 주면 불이 꺼진 랜턴(어두운 유리, 빛 없음)이 된다.
    /// </summary>
    public static void BuildLanternAt(Transform parent, TestMapMaterials materials, Vector3 hookEnd, float chainLength,
        float lightIntensity, float lightRange)
    {
        Material iron = materials.plankDark;

        // 사슬: 고리 세 개를 90도씩 엇갈려 위에서 아래로 잇는다
        Mesh link = ProceduralMeshLibrary.GetTorus("Torus_ChainLink", 0.028f, 0.007f, 10, 5);
        int linkCount = 3;
        float linkStep = chainLength / (linkCount + 1);
        for (int i = 0; i < linkCount; i++)
        {
            Vector3 at = hookEnd + Vector3.down * (linkStep * (i + 0.7f));
            // 고리가 세로로 서게 X축으로 90도, 하나씩 Y축으로 90도 돌려 서로 꿰인 모양
            NatureDecorator.CreateMeshObject("ChainLink", parent, link, iron, at, Quaternion.Euler(90f, i * 90f, 0f), Vector3.one, local: true);
        }

        // 랜턴 몸통 기준점: 사슬 아래. 손잡이 고리 → 지붕 → 테와 기둥 → 유리 → 받침
        Vector3 top = hookEnd + Vector3.down * chainLength;
        Mesh handle = ProceduralMeshLibrary.GetTorus("Torus_LanternHandle", 0.045f, 0.008f, 12, 5);
        NatureDecorator.CreateMeshObject("Handle", parent, handle, iron, top + Vector3.down * 0.02f, Quaternion.Euler(90f, 0f, 0f), Vector3.one, local: true);

        // 지붕: 네모 뿔 (꼭대기가 손잡이에 닿는다)
        Mesh roof = ProceduralMeshLibrary.GetCone("Cone_LanternRoof", 0.12f, 0.1f, 4);
        Vector3 roofCenter = top + Vector3.down * 0.11f;
        NatureDecorator.CreateMeshObject("Roof", parent, roof, iron, roofCenter, Quaternion.Euler(0f, 45f, 0f), Vector3.one, local: true);

        // 위·아래 테 (얇은 판)
        Mesh rim = ProceduralMeshLibrary.GetRoundedBox("RBox_LanternRim", new Vector3(0.17f, 0.02f, 0.17f), 0.005f, 1);
        Vector3 upperRim = roofCenter + Vector3.down * 0.055f;
        Vector3 lowerRim = upperRim + Vector3.down * 0.22f;
        NatureDecorator.CreateMeshObject("UpperRim", parent, rim, iron, upperRim, Quaternion.identity, Vector3.one, local: true);
        NatureDecorator.CreateMeshObject("LowerRim", parent, rim, iron, lowerRim, Quaternion.identity, Vector3.one, local: true);
        // 받침 발 (아래 테 밑의 짧은 원기둥)
        Mesh foot = NatureMeshLibrary.GetTaperedCylinder("Taper_LanternFoot", 0.06f, 0.07f, 0.03f, 8);
        NatureDecorator.CreateMeshObject("Foot", parent, foot, iron, lowerRim + Vector3.down * 0.04f, Quaternion.identity, Vector3.one, local: true);

        // 네 모서리 쇠 기둥: 위 테와 아래 테를 잇는다
        Mesh post = ProceduralMeshLibrary.GetRoundedBox("RBox_LanternPost", new Vector3(0.018f, 0.22f, 0.018f), 0.004f, 1);
        Vector3 middle = (upperRim + lowerRim) * 0.5f;
        for (int x = -1; x <= 1; x += 2)
        {
            for (int z = -1; z <= 1; z += 2)
            {
                NatureDecorator.CreateMeshObject("Post", parent, post, iron, middle + new Vector3(x * 0.075f, 0f, z * 0.075f),
                    Quaternion.identity, Vector3.one, local: true);
            }
        }

        // 유리(따뜻하게 빛나는 판): 쇠 기둥 안쪽에 들어가 있다. 모서리 기둥이 유리 바깥을 감싸 "쇠 틀 속 불빛"으로 보인다.
        Mesh glass = ProceduralMeshLibrary.GetRoundedBox("RBox_LanternGlass", new Vector3(0.14f, 0.2f, 0.14f), 0.01f, 1);
        // lightIntensity가 0 이하이면 꺼진 랜턴: 유리를 어둡게 두고 빛도 만들지 않는다 (빛 하나하나가 비용이다)
        bool isLit = lightIntensity > 0f;
        Material glassMaterial = isLit ? materials.ember : materials.tentShadow;
        NatureDecorator.CreateMeshObject("Glass", parent, glass, glassMaterial, middle, Quaternion.identity, Vector3.one, local: true);
        // 가운데 쇠 띠 (유리를 위아래로 나누는 창살) — 유리가 그냥 빛나는 상자로 보이지 않게
        Mesh bar2 = ProceduralMeshLibrary.GetRoundedBox("RBox_LanternBand", new Vector3(0.155f, 0.012f, 0.155f), 0.003f, 1);
        NatureDecorator.CreateMeshObject("Band", parent, bar2, iron, middle + Vector3.up * 0.02f, Quaternion.identity, Vector3.one, local: true);

        if (!isLit)
        {
            return;
        }

        // 빛: 유리 가운데(불꽃 자리)에서 나온다
        GameObject lightObject = new GameObject("LanternLight");
        lightObject.transform.SetParent(parent, false);
        lightObject.transform.localPosition = middle;
        Light light = lightObject.AddComponent<Light>();
        light.type = LightType.Point;
        light.color = TestMapMaterials.HexColor("#FFB878");
        light.intensity = lightIntensity;
        light.range = lightRange;
        light.shadows = LightShadows.None;
    }

    // 두 점 사이에 막대를 놓는다 (메시는 높이 1, 아래 끝이 기준점인 원기둥)
    private static void CreateBetween(Transform parent, string name, Mesh mesh, Material material, Vector3 from, Vector3 to)
    {
        Vector3 direction = to - from;
        Quaternion rotation = Quaternion.FromToRotation(Vector3.up, direction.normalized);
        NatureDecorator.CreateMeshObject(name, parent, mesh, material, from, rotation, new Vector3(1f, direction.magnitude, 1f), local: true);
    }
}
