// =============================================================================
// CaveShaftCap.cs  (에디터 전용)
// 역할: 동굴 "나가는 구멍"(다음 지역으로 사다리로 올라가는 굴뚝)의 꼭대기를 닫는다.
//       굴뚝 위에 던전 바닥 구멍과 같은 마름돌 테(네모난 구멍 + 둘레 돌)를 두고, 그 위는 막힌 천장이라 하늘이 안 보인다.
//       은은한 따뜻한 불빛 하나로 "위에 이어지는 곳이 있다"만 알린다 (그림자·깜빡임 없음).
// 붙이는 곳: 어디에도 붙이지 않는다. CaveRegionBuilder, WideCaveRegionBuilder가 부른다.
// 시안: 프로젝트 파일 art-mock/cave-dungeon-finish/3-ladder-shaft.png
//
// 왜 만들었나 (2026-12-13 테스트 지적): 사다리를 올라온 뒤(던전 바닥 구멍)와 오르기 전(하늘이 보이는 바위 굴뚝)의 디자인이 안 맞고,
//   아래에서 올려다보면 하늘이 보였다. 이제 올려다보면 같은 마름돌 테와 어둠이 보이고, 던전 쪽 구멍 아래에는 같은 바위 굴뚝 벽이 이어진다.
// =============================================================================
using UnityEngine;

public static class CaveShaftCap
{
    /// <summary>나가는 구멍 굴뚝 높이 (천장 아래 0.5m부터 위로). 들어오는 구멍(3.6m)보다 낮게 두어 사다리가 꼭대기 테에 닿는다.</summary>
    public const float ExitShaftHeight = 2.4f;

    // 네모 구멍 크기 (던전 바닥 구멍 DungeonRegionBuilder.HatchX/HatchZ와 같다)
    private const float OpeningHalfX = 0.8f;
    private const float OpeningHalfZ = 0.7f;

    /// <summary>굴뚝 꼭대기 높이 (월드). 사다리 위 끝은 이 아래에 닿는다.</summary>
    public static float CapY(float ceilingY)
    {
        return ceilingY - 0.5f + ExitShaftHeight;
    }

    /// <summary>
    /// 굴뚝 꼭대기에 마름돌 테와 막힌 천장을 만든다. brick은 던전 벽돌 재질 (같은 모양으로 이어 보이게).
    /// 굴뚝 안쪽 반지름(굴 반지름 + 여유)보다 넓은 돌판으로 덮어서, 가장자리로 하늘이나 빈 곳이 보이지 않는다.
    /// </summary>
    public static void Build(Transform root, Vector3 holeFloor, float ceilingY, Material brick)
    {
        Transform cap = new GameObject("ShaftCap").transform;
        cap.SetParent(root, false);
        float y = CapY(ceilingY);
        const float outer = 2.6f;     // 굴뚝 바깥 반지름(약 2.3m)보다 넓게
        const float thickness = 0.5f; // 돌판 두께: 구멍 안쪽 면이 보인다

        Vector3 c = new Vector3(holeFloor.x, y, holeFloor.z);
        // 구멍 둘레 네 조각 (남·북은 구멍 폭만큼, 동·서는 전체 길이)
        RegionMeshKit.Block("CapWest", cap, c + new Vector3(-outer, 0f, -outer), c + new Vector3(-OpeningHalfX, thickness, outer), brick);
        RegionMeshKit.Block("CapEast", cap, c + new Vector3(OpeningHalfX, 0f, -outer), c + new Vector3(outer, thickness, outer), brick);
        RegionMeshKit.Block("CapSouth", cap, c + new Vector3(-OpeningHalfX, 0f, -outer), c + new Vector3(OpeningHalfX, thickness, -OpeningHalfZ), brick);
        RegionMeshKit.Block("CapNorth", cap, c + new Vector3(-OpeningHalfX, 0f, OpeningHalfZ), c + new Vector3(OpeningHalfX, thickness, outer), brick);
        // 구멍 위 막개: 올려다보면 어두운 돌 천장 (하늘 대신)
        RegionMeshKit.Block("CapRoof", cap, c + new Vector3(-OpeningHalfX, thickness, -OpeningHalfZ), c + new Vector3(OpeningHalfX, thickness + 0.3f, OpeningHalfZ), brick,
            RegionMeshKit.ColliderKind.None, false);

        // 위에서 새어 드는 은은한 따뜻한 불빛 (점 조명, 그림자 없음, 깜빡임 없음)
        GameObject lightObject = new GameObject("CapGlow");
        lightObject.transform.SetParent(cap, false);
        lightObject.transform.position = c + Vector3.down * 0.3f;
        Light glow = lightObject.AddComponent<Light>();
        glow.type = LightType.Point;
        glow.color = TestMapMaterials.HexColor("#FFB878");
        glow.intensity = 2.5f;
        glow.range = 4.5f;
        glow.shadows = LightShadows.None;
    }
}
