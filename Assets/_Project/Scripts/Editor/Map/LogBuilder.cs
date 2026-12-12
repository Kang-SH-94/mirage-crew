// =============================================================================
// LogBuilder.cs  (에디터 전용)
// 역할: 잘린 통나무 하나를 만든다 (캠프 통나무 의자 등). 껍질 몸통 + 양 끝 나이테 단면 + 껍질 벗겨진 자리 + 잔가지 밑동.
//       예전에는 유니티 기본 원기둥을 늘려 써서 껍질 질감이 길게 늘어나고 끝이 밋밋했다 (디테일 원칙, CLAUDE.md 11번).
// 붙이는 곳: 어디에도 붙이지 않는다. CampBuilder 등이 LogBuilder.Build(...)를 부른다.
// 성능: 통나무 하나에 부품 7개, 메시는 크기별로 한 번만 만들어 같이 쓴다. 작은 부품은 그림자를 끈다.
// =============================================================================
using UnityEngine;

public static class LogBuilder
{
    /// <summary>
    /// from → to(부모 기준 좌표)로 누운 통나무를 만든다. 돌려주는 물체의 로컬 +Y가 통나무 방향이고,
    /// 기준점은 from 끝 가운데다. 충돌체가 필요하면 돌려받은 물체에 AddSolidCapsule을 부른다.
    /// </summary>
    public static GameObject Build(Transform parent, string name, Vector3 from, Vector3 to, float radius, TestMapMaterials m, int seed)
    {
        Vector3 direction = to - from;
        float length = direction.magnitude;
        GameObject log = new GameObject(name);
        log.transform.SetParent(parent, false);
        log.transform.localPosition = from;
        log.transform.localRotation = Quaternion.FromToRotation(Vector3.up, direction.normalized) * Quaternion.Euler(0f, seed * 47f, 0f);

        // 껍질 몸통: 실제 크기로 만든 9각 원기둥 (늘리지 않아 껍질 결이 고르다). 한쪽이 조금 가늘다
        string key = Mathf.RoundToInt(length * 100f) + "_" + Mathf.RoundToInt(radius * 100f);
        Mesh body = NatureMeshLibrary.GetTaperedCylinder("Log_" + key, radius, radius * 0.9f, length, 9);
        NatureDecorator.CreateMeshObject("Bark", log.transform, body, m.bark, Vector3.zero, Quaternion.identity, Vector3.one, local: true);

        // 양 끝 나이테 단면: 밝은 속나무 원판 + 진한 나이테 고리 두 줄 + 가운데 심
        AddEndGrain(log.transform, 0f, radius, -1f, m);
        AddEndGrain(log.transform, length, radius * 0.9f, 1f, m);

        // 껍질이 벗겨진 자리: 옆면 한 곳에 밝은 속나무가 드러난 납작한 조각
        Mesh peel = ProceduralMeshLibrary.GetRoundedBox("RBox_LogPeel", new Vector3(1f, 1f, 1f), 0.3f, 1);
        float peelAt = length * 0.6f;
        AddSmall(log.transform, "PeeledBark", peel, m.plankLight, new Vector3(radius * 0.93f, peelAt, 0f), Quaternion.Euler(0f, 0f, 0f),
            new Vector3(0.012f, length * 0.22f, radius * 0.7f));

        // 잘린 잔가지 밑동: 옆으로 짧게 튀어나온 가지 하나 (끝도 나이테 색)
        Mesh stub = RegionMeshKit.Cylinder(radius * 0.22f, radius * 0.17f, radius * 0.45f, 6);
        Quaternion stubTurn = Quaternion.Euler(0f, 0f, -75f) * Quaternion.Euler(0f, 30f, 0f);
        Vector3 stubBase = new Vector3(-radius * 0.85f, length * 0.3f, radius * 0.35f);
        AddSmall(log.transform, "BranchStub", stub, m.bark, stubBase, Quaternion.Euler(0f, 160f, 0f) * stubTurn, Vector3.one);
        return log;
    }

    /// <summary>Build로 만든 통나무에 단단한 충돌체(캡슐)를 붙인다. 통나무는 무릎 넘는 단단한 물체다.</summary>
    public static void AddSolidCapsule(GameObject log, float length, float radius)
    {
        CapsuleCollider capsule = log.AddComponent<CapsuleCollider>();
        capsule.direction = 1; // 로컬 Y 방향
        capsule.center = new Vector3(0f, length * 0.5f, 0f);
        capsule.height = length;
        capsule.radius = radius;
    }

    // 통나무 끝(로컬 y = endY)의 나이테 단면. outward = +1이면 +Y 쪽 끝, -1이면 -Y 쪽 끝.
    // 원판은 끝면보다 6mm 바깥으로 나와 껍질 뚜껑을 덮는다 (같은 자리에 겹쳐 깜빡이지 않게).
    private static void AddEndGrain(Transform log, float endY, float endRadius, float outward, TestMapMaterials m)
    {
        float diskRadius = endRadius * 0.9f; // 9각 통나무의 안쪽 반지름(약 0.94배)보다 작게
        Mesh disk = NatureMeshLibrary.GetTaperedCylinder("Log_EndDisk_" + Mathf.RoundToInt(diskRadius * 1000f), diskRadius, diskRadius, 0.012f, 9);
        Quaternion faceOut = outward > 0f ? Quaternion.identity : Quaternion.Euler(180f, 0f, 0f);
        AddSmall(log, "EndGrain", disk, m.plankLight, new Vector3(0f, endY - outward * 0.006f, 0f), faceOut, Vector3.one);
        float surfaceY = endY + outward * 0.007f;
        for (int ring = 1; ring <= 2; ring++)
        {
            float ringRadius = diskRadius * (ring == 1 ? 0.35f : 0.68f);
            Mesh torus = ProceduralMeshLibrary.GetTorus("Torus_LogRing_" + Mathf.RoundToInt(ringRadius * 1000f), ringRadius, 0.006f, 18, 4);
            // 고리 메시는 XY 평면에 누워 있어 X축으로 90도 돌리면 끝면(XZ 평면)에 눕는다. 두께 방향(Y)을 납작하게
            AddSmall(log, "GrainRing", torus, m.plankDark, new Vector3(0f, surfaceY, 0f), Quaternion.Euler(90f, 0f, 0f), new Vector3(1f, 1f, 0.4f));
        }
        Mesh pith = RegionMeshKit.Cylinder(diskRadius * 0.08f, diskRadius * 0.08f, 0.004f, 6);
        AddSmall(log, "Pith", pith, m.plankDark, new Vector3(0f, outward > 0f ? surfaceY - 0.002f : surfaceY - 0.002f, 0f), Quaternion.identity, Vector3.one);
    }

    private static void AddSmall(Transform parent, string name, Mesh mesh, Material material, Vector3 position, Quaternion rotation, Vector3 scale)
    {
        GameObject part = NatureDecorator.CreateMeshObject(name, parent, mesh, material, position, rotation, scale, local: true);
        part.GetComponent<MeshRenderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; // 작은 부품은 그림자 생략
    }
}
