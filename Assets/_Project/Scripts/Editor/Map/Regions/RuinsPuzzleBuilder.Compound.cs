// =============================================================================
// RuinsPuzzleBuilder.Compound.cs  (에디터 전용)
// 역할: 확대 유적 단지(RuinsCompoundBuilder)의 방 안에 퍼즐 물건을 놓는다.
//         1) 문간방: 압력판 둘 + 미는 돌(혼자 하기) + 돌판 문 (두 판을 동시에 밟아야 열린다)
//         2) 지하 사당: 다이얼 3개 + 돌문으로 닫힌 작은 방(보물), 천장 빛 구멍 아래에서 다이얼을 읽는다
//         3) 위층 서고: 힌트 비석 (환각에 걸린 사람에게는 일부 무늬가 다르게 보인다 = 서로 확인할지 믿을지 고르는 순간)
// 붙이는 곳: 어디에도 붙이지 않는다. RuinsRegionBuilder가 단지 미리보기를 만들 때 부른다.
//
// 왜 RuinsPuzzleBuilder의 일부(partial)인가: 압력판·미는 돌·다이얼·비석 만드는 부품이 모두 이 클래스 안의 private 도우미다.
//   같은 부품을 복사하지 않고 그대로 쓰려고 같은 클래스에 두었다 (기능은 이 파일 하나에 모았다).
// 정답 판정·힌트·문 열림은 기존 그대로 방장 PC가 정하고 RuinsPuzzleSync가 맞춘다 (CLAUDE.md 7번).
// 단지 방 바닥은 평평해서 땅 높이 공식 대신 방 바닥 높이를 쓴다 (GroundAt). 끝나면 옛 설정으로 되돌려 다른 맵에 번지지 않게 한다.
// =============================================================================
using UnityEngine;

public static partial class RuinsPuzzleBuilder
{
    /// <summary>단지 안 퍼즐을 만든다. compoundOrigin = 단지 좌표 (0,0,0)의 월드 위치.</summary>
    public static void BuildInCompound(Transform parent, Vector3 compoundOrigin, TestMapMaterials materials)
    {
        m = materials;
        paint = RegionMeshKit.GlowMaterial("M_Ruins_SymbolPaint", "#B8784A", 0.12f);
        Transform puzzles = new GameObject("CompoundPuzzles").transform;
        puzzles.SetParent(parent, false);
        try
        {
            BuildCompoundPlateDoor(puzzles, compoundOrigin);
            BuildCompoundDialShrine(puzzles, compoundOrigin);
            ConnectSync(puzzles);
        }
        finally
        {
            // 옛 구덩이 사당·신전 단 설정으로 되돌린다 (이 설정은 단지를 만드는 동안만 쓴다)
            groundHeightFunction = RuinsRegionBuilder.GroundHeight;
            shrineFloorOverride = null;
            shrineWallHeightOverride = 0f;
            shrineDoorHeightOverride = 0f;
            tabletBaseOverride = null;
        }
    }

    // ------------------------------------------------------------------ 1) 문간방 압력판 문

    private static void BuildCompoundPlateDoor(Transform puzzles, Vector3 origin)
    {
        groundHeightFunction = (x, z) => origin.y; // 문간방 바닥 높이 0
        RuinsCompoundLayout.Door door = FindCompoundDoor("StoneSlabDoor");
        Vector3 doorCenter = origin + new Vector3(door.x, 0f, door.z);
        Transform gate = new GameObject("StoneSlabGate").transform;
        gate.SetParent(puzzles, false);

        // 문 돌판: 벽 틈(폭 3m)을 꽉 채운다. 다 열리면 바닥 속으로 내려간다 (바닥 밑은 꽉 찬 기초라 돌판이 들어갈 자리가 있다).
        GameObject slab = RegionMeshKit.Block("GateSlab", gate,
            doorCenter + new Vector3(-door.width * 0.5f, -0.05f, -0.25f), doorCenter + new Vector3(door.width * 0.5f, door.height, 0.25f), m.boulder);
        SlidingStoneDoor slidingDoor = MakeMovingDoor(slab, door.height + 0.1f);
        gateDoor = slidingDoor;
        // 문간방 쪽(남쪽, -z)을 보는 가면 문양: 이 문이 퍼즐이라는 표시 (글 안내보다 모양이 먼저)
        Transform emblem = CreateFace("Emblem", slab.transform, doorCenter + new Vector3(0f, 2.3f, -0.251f), 180f);
        CreateMaskEmblem(emblem, 0.9f);

        // 압력판 둘: 서로 22m 떨어져 한 사람이 둘 다 밟을 수 없다 (RuinsCompoundLayout.MinPlateDistance로 지킨다)
        PressurePlate left = CreatePlate(puzzles, "PressurePlate_Left", origin + new Vector3(RuinsCompoundLayout.PlateA[0], 0f, RuinsCompoundLayout.PlateA[1]));
        PressurePlate right = CreatePlate(puzzles, "PressurePlate_Right", origin + new Vector3(RuinsCompoundLayout.PlateB[0], 0f, RuinsCompoundLayout.PlateB[1]));
        // 혼자 할 때 쓰는 미는 돌: 왼쪽 판 가까이 (끌린 자국이 판까지 이어진다)
        Vector3 stonePoint = origin + new Vector3(RuinsCompoundLayout.PushStone[0], 0f, RuinsCompoundLayout.PushStone[1]);
        pushStone = CreatePushStone(puzzles, stonePoint, origin + new Vector3(RuinsCompoundLayout.PlateA[0], 0f, RuinsCompoundLayout.PlateA[1]));

        GameObject lockObject = new GameObject("StoneSlabLock");
        lockObject.transform.SetParent(puzzles, false);
        lockObject.transform.position = doorCenter;
        PressurePlateDoorLock doorLock = lockObject.AddComponent<PressurePlateDoorLock>();
        EditorAssetUtility.SetReferenceArray(doorLock, "plates", new[] { left, right });
        EditorAssetUtility.SetReference(doorLock, "door", slidingDoor);
        gateLock = doorLock;
    }

    // ------------------------------------------------------------------ 2) 지하 사당 다이얼 + 위층 힌트 비석

    private static void BuildCompoundDialShrine(Transform puzzles, Vector3 origin)
    {
        float floorY = RuinsCompoundLayout.CryptFloorY;
        groundHeightFunction = (x, z) => origin.y + floorY;
        shrineFloorOverride = floorY;
        // 지하 천장 밑면이 바닥 위 2.5m (RuinsCompoundBuilder.CryptCeiling): 벽은 그 높이까지, 문은 2.4m (머리 여유 CrewBody.MinHeadroom)
        shrineWallHeightOverride = CrewBody.MinHeadroom;
        shrineDoorHeightOverride = RuinsCompoundLayout.MinDoorHeight;
        tabletBaseOverride = origin + new Vector3(RuinsCompoundLayout.HintTablet[0], RuinsCompoundLayout.PlatformFloorY, RuinsCompoundLayout.HintTablet[1]);

        Transform shrine = new GameObject("CryptShrine").transform;
        shrine.SetParent(puzzles, false);
        shrine.position = origin + new Vector3(RuinsCompoundLayout.CryptShrine[0], 0f, RuinsCompoundLayout.CryptShrine[1]);
        shrine.rotation = Quaternion.identity; // 앞(+z)이 북쪽 = 계단에서 내려온 사람 쪽

        // 사당 작은 방의 뒤·왼·오른쪽 벽 (앞벽과 돌문은 BuildMaskDialShrine이 만든다)
        float bottom = floorY - 0.45f;
        float top = floorY + CrewBody.MinHeadroom;
        float height = top - bottom;
        float centerY = (bottom + top) * 0.5f;
        PlaceLocal(shrine, "ShrineBack", new Vector3(0f, centerY, -1.6f), new Vector3(3.6f, height, 0.4f), m.cliffRock);
        PlaceLocal(shrine, "ShrineLeft", new Vector3(-1.6f, centerY, 0.025f), new Vector3(0.4f, height, 3.4f), m.cliffRock);
        PlaceLocal(shrine, "ShrineRight", new Vector3(1.6f, centerY, 0.025f), new Vector3(0.4f, height, 3.4f), m.cliffRock);

        BuildMaskDialShrine(puzzles, shrine);
    }

    private static RuinsCompoundLayout.Door FindCompoundDoor(string doorName)
    {
        foreach (RuinsCompoundLayout.Door d in RuinsCompoundLayout.Doors)
        {
            if (d.name == doorName) { return d; }
        }
        throw new System.ArgumentException("문 이름이 없다: " + doorName);
    }
}
