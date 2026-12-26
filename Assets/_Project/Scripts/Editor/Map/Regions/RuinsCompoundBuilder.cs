// =============================================================================
// RuinsCompoundBuilder.cs  (에디터 전용)
// 역할: 확대한 유적 단지(약 92x102m)의 건물 뼈대를 만든다: 바깥 담, 문간방, 대기둥홀, 서쪽 회랑과 지하 사당 구덩이,
//       위층 서고, 큰 계단, 거석 신전 단, 성소. 방 배치는 RuinsCompoundLayout(엔진 없는 표)에서 읽는다.
//       벽은 다듬어 맞춘 돌쌓기(FittedMasonry), 바닥은 돌판, 지붕은 석판 + 빛이 드는 틈과 무너진 구멍.
// 붙이는 곳: 어디에도 붙이지 않는다. RuinsRegionBuilder가 기능 스위치(UseCompound)가 켜졌을 때 부른다.
//
// 이 파일에 아직 없는 것 (다음 단계): 압력판·돌판 문·가면 다이얼·힌트 비석 같은 퍼즐 물건, 보물 자리, 이끼·덩굴 장식, 땅 고르기.
//   뼈대만 먼저 올려 크기와 길을 눈으로 확인한 뒤 퍼즐을 얹는다 (한 PR에 변경 하나).
//
// 규칙 지킴: 지붕 석판은 벽 꼭대기에 닿게 놓고(허공에 뜨지 않음), 안쪽 방은 머리 여유(CrewBody.MinHeadroom) 이상,
//   모든 메시는 닫힌 모양, 계단은 땅속까지 꽉 찬 덩어리, 벽 토막마다 상자 충돌체 하나.
// 성능: 벽 토막 하나 = 메시 하나, 바닥 방 하나 = 메시 하나. 돌 수백 개가 오브젝트 수십 개로 묶인다.
// =============================================================================
using System.Collections.Generic;
using UnityEngine;

public static class RuinsCompoundBuilder
{
    private const float WallThickness = 1.6f;
    private const float FoundationDepth = 3f;     // 바닥 밑 보이지 않는 기초 (땅이 올라와도 돌이 떠 보이지 않게)
    private const float RoofSlabThickness = 1.0f;
    private const float RoofSlabLength = 4.6f;    // 지붕 석판 한 장의 너비
    private const float RoofSlitWidth = 0.9f;     // 석판 사이 빛이 드는 틈
    private const float RoofCollapseChance = 0.22f; // 무너져 빠진 석판 (큰 빛 구멍)

    private static Vector3 origin;
    private static TestMapMaterials m;
    private static Transform root;
    private static System.Random rng;

    /// <summary>단지 뼈대를 만든다. regionOrigin = 단지 좌표 (0,0,0)의 월드 위치.</summary>
    public static Transform Build(Transform parent, Vector3 regionOrigin, TestMapMaterials materials, int seed)
    {
        origin = regionOrigin;
        m = materials;
        rng = new System.Random(seed);
        root = new GameObject("RuinsCompound").transform;
        root.SetParent(parent, false);

        BuildOuterWall();
        BuildAntechamber();
        BuildHall();
        BuildWestCloisterAndCrypt();
        BuildLibrary();
        BuildGrandStairAndPlatform();
        BuildSanctum();
        BuildSideCells();
        BuildWear();
        return root;
    }

    private static Vector3 W(float x, float y, float z) { return origin + new Vector3(x, y, z); }

    // ---------------------------------------------------------------- 바깥 담

    private static void BuildOuterWall()
    {
        float ox = RuinsCompoundLayout.OuterHalfX, z0 = RuinsCompoundLayout.OuterZMin, z1 = RuinsCompoundLayout.OuterZMax;
        float h = RuinsCompoundLayout.WallHeight;
        WallLine("OuterSouth", -ox, z0, ox, z0, h, 0f, GapsFor("OuterGate"), 0.3f);
        WallLine("OuterNorth", -ox, z1, ox, z1, h, 0f, new List<float[]> { new[] { 0f, 21.6f } }, 0.25f); // 성소(폭 20m)가 담 밖으로 이어진다
        WallLine("OuterWest", -ox, z0, -ox, z1, h, 0f, null, 0.2f);
        WallLine("OuterEast", ox, z0, ox, z1, h, 0f, null, 0.2f);
        // 앞마당 바닥은 돌판이 아니라 모래 섞인 흙 (바깥이라 지역 땅 그대로). 문 틀 기둥만 둔다.
        DoorFrame(DoorByName("OuterGate"), 0f);
    }

    // ---------------------------------------------------------------- 문간방 (압력판 퍼즐 1이 들어갈 방)

    private static void BuildAntechamber()
    {
        RuinsCompoundLayout.Room r = RuinsCompoundLayout.FindRoom("Antechamber");
        float h = RuinsCompoundLayout.WallHeight;
        WallLine("AnteSouth", r.x0, r.z0, r.x1, r.z0, h, 0f, GapsFor("AntechamberGate"), 0f);
        WallLine("AnteWest", r.x0, r.z0, r.x0, r.z1, h, 0f, null, 0f);
        WallLine("AnteEast", r.x1, r.z0, r.x1, r.z1, h, 0f, null, 0f);
        WallLine("AnteNorth", r.x0, r.z1, r.x1, r.z1, h, 0f, GapsFor("StoneSlabDoor"), 0f);
        DoorFrame(DoorByName("AntechamberGate"), 0f);
        DoorFrame(DoorByName("StoneSlabDoor"), 0f);
        Floor("AnteFloor", r.x0, r.z0, r.x1, r.z1, 0f);
        Roof("AnteRoof", r, h, true);
    }

    // ---------------------------------------------------------------- 대기둥홀 (지붕 없는 열린 하늘, 기둥 열두 개)

    private static void BuildHall()
    {
        RuinsCompoundLayout.Room r = RuinsCompoundLayout.FindRoom("Hall");
        float h = RuinsCompoundLayout.WallHeight; // 서쪽 회랑·문간방 지붕 석판이 걸치는 벽이라 같은 높이
        WallLine("HallWest", r.x0, r.z0, r.x0, r.z1, h, 0f, GapsFor("HallToWest"), 0.15f);
        WallLine("HallEast", r.x1, r.z0, r.x1, r.z1, h, 0f, GapsFor("HallToLibrary"), 0.15f);
        // 남쪽: 가운데 28m는 문간방 북쪽 벽이 이미 있으니 양옆만
        WallLine("HallSouthW", r.x0, r.z0, -14f, r.z0, h, 0f, null, 0f);
        WallLine("HallSouthE", 14f, r.z0, r.x1, r.z0, h, 0f, null, 0f);
        // 북쪽: 큰 계단 폭(8m)만 열고 무너진 담
        WallLine("HallNorth", r.x0, r.z1, r.x1, r.z1, h, 0f, new List<float[]> { new[] { 0f, 8.4f } }, 0.3f);
        Floor("HallFloor", r.x0, r.z0, r.x1, r.z1, 0f);
        DoorFrame(DoorByName("HallToWest"), 0f);
        DoorFrame(DoorByName("HallToLibrary"), 0f);
        // 기둥 12개: 몇 개는 부러지거나 쓰러졌다 (오래된 느낌, 시안과 같은 배치)
        float[] westHeights = { 7f, 7f, 7f, 3.2f, 7f, 5f };
        float[] eastHeights = { 7f, 7f, 2.4f, 7f, 7f, 7f };
        for (int i = 0; i < 6; i++)
        {
            Column("HallColumnW" + i, -10f, 44f + i * 5.5f, 0f, westHeights[i], 0.95f, 0.78f);
            Column("HallColumnE" + i, 10f, 44f + i * 5.5f, 0f, eastHeights[i], 0.95f, 0.78f);
        }
    }

    // ---------------------------------------------------------------- 서쪽 회랑 + 지하 사당

    private static void BuildWestCloisterAndCrypt()
    {
        RuinsCompoundLayout.Room r = RuinsCompoundLayout.FindRoom("WestCloister");
        RuinsCompoundLayout.Room crypt = RuinsCompoundLayout.FindRoom("Crypt");
        float h = RuinsCompoundLayout.WallHeight;
        WallLine("CloisterWest", r.x0, r.z0, r.x0, r.z1, h, 0f, null, 0.2f);
        WallLine("CloisterSouth", r.x0, r.z0, r.x1, r.z0, h, 0f, null, 0f);
        WallLine("CloisterNorth", r.x0, r.z1, r.x1, r.z1, h, 0f, null, 0.1f);
        // 바닥: 지하 사당 구멍과 계단 구멍을 뺀 여섯 조각
        float cx0 = RuinsCompoundLayout.CryptStairX0, cx1 = RuinsCompoundLayout.CryptStairX1;
        float cz0 = RuinsCompoundLayout.CryptStairZ0, cz1 = RuinsCompoundLayout.CryptStairZ1;
        Floor("CloisterFloorS", r.x0, r.z0, r.x1, crypt.z0, 0f);
        Floor("CloisterFloorW", r.x0, crypt.z0, crypt.x0, crypt.z1, 0f);
        Floor("CloisterFloorE", crypt.x1, crypt.z0, r.x1, crypt.z1, 0f);
        Floor("CloisterFloorN", r.x0, cz1, r.x1, r.z1, 0f);
        Floor("CloisterFloorNW", r.x0, crypt.z1, cx0, cz1, 0f);
        Floor("CloisterFloorNE", cx1, crypt.z1, r.x1, cz1, 0f);
        Roof("CloisterRoof", r, h, true);
        // 지하 사당: 바닥, 둘레 벽(바닥에서 지면까지), 천장 석판(빛 구멍 하나), 내려가는 계단
        Floor("CryptFloor", crypt.x0, crypt.z0, crypt.x1, crypt.z1, crypt.floorY);
        float depth = -crypt.floorY - RoofSlabThickness; // 벽 꼭대기 = 천장 석판 밑면 (머리 여유 2.5m)
        WallLine("CryptWest", crypt.x0, crypt.z0, crypt.x0, crypt.z1, depth, crypt.floorY, null, 0f);
        WallLine("CryptEast", crypt.x1, crypt.z0, crypt.x1, crypt.z1, depth, crypt.floorY, null, 0f);
        WallLine("CryptSouth", crypt.x0, crypt.z0, crypt.x1, crypt.z0, depth, crypt.floorY, null, 0f);
        // 북쪽 벽은 계단 입구(폭 6m)를 비운다: 문 하나로 취급
        WallLine("CryptNorth", crypt.x0, crypt.z1, crypt.x1, crypt.z1, depth, crypt.floorY,
            new List<float[]> { new[] { (cx0 + cx1) * 0.5f, cx1 - cx0 } }, 0f);
        CryptCeiling(crypt);
        Stairs("CryptStair", cx0, cx1, cz1, cz0, 0f, crypt.floorY); // 북(z1, 높이 0)에서 남(z0, 지하 바닥)으로 내려간다
    }

    private static void CryptCeiling(RuinsCompoundLayout.Room crypt)
    {
        // 지하 천장은 지면 높이(0)에 얹은 석판. 가운데 한 장을 비워 위에서 빛이 쏟아지게 한다 (다이얼이 읽히게).
        float width = crypt.x1 - crypt.x0;
        int count = Mathf.CeilToInt((crypt.z1 - crypt.z0) / (RoofSlabLength + RoofSlitWidth));
        float step = (crypt.z1 - crypt.z0) / count;
        for (int i = 0; i < count; i++)
        {
            if (i == 1) { continue; } // 빛 구멍: 다이얼 서는 자리(z 51) 위
            float zc = crypt.z0 + step * (i + 0.5f);
            Slab("CryptCeiling" + i, (crypt.x0 + crypt.x1) * 0.5f, zc, width + 0.6f, step - RoofSlitWidth, -RoofSlabThickness);
        }
    }

    // ---------------------------------------------------------------- 위층 서고

    private static void BuildLibrary()
    {
        RuinsCompoundLayout.Room r = RuinsCompoundLayout.FindRoom("Library");
        float h = RuinsCompoundLayout.WallHeight;
        float baseY = r.floorY;
        WallLine("LibrarySouth", r.x0, r.z0, r.x1, r.z0, h + baseY, 0f, null, 0f);
        WallLine("LibraryNorth", r.x0, r.z1, r.x1, r.z1, h + baseY, 0f, null, 0.3f);
        // 동쪽은 바깥 담(높이 5.6) 위에 한 단 더 쌓아 위층 벽이 되게 한다
        WallLine("LibraryEastRaise", r.x1, r.z0, r.x1, r.z1, baseY, h, null, 0.25f);
        // 아래 승강장(높이 0): 동쪽 벽 아래, 계단 앞
        Floor("LibraryLanding", r.x0, r.z0, r.x1, RuinsCompoundLayout.LibraryStairZ0, 0f);
        Stairs("LibraryStair", RuinsCompoundLayout.LibraryStairX0, RuinsCompoundLayout.LibraryStairX1,
            RuinsCompoundLayout.LibraryStairZ0, RuinsCompoundLayout.LibraryStairZ1, 0f, baseY);
        // 위층 바닥 = 높이 4.5의 꽉 찬 단 (계단 구멍을 뺀 세 조각) + 돌판
        SolidFloor("LibraryUpperN", r.x0, RuinsCompoundLayout.LibraryStairZ1, r.x1, r.z1, baseY);
        SolidFloor("LibraryUpperE", RuinsCompoundLayout.LibraryStairX1, RuinsCompoundLayout.LibraryStairZ0, r.x1, RuinsCompoundLayout.LibraryStairZ1, baseY);
        SolidFloor("LibraryUpperW", r.x0, RuinsCompoundLayout.LibraryStairZ0, RuinsCompoundLayout.LibraryStairX0, RuinsCompoundLayout.LibraryStairZ1, baseY);
    }

    // ---------------------------------------------------------------- 큰 계단 + 거석 신전 단

    private static void BuildGrandStairAndPlatform()
    {
        RuinsCompoundLayout.Room p = RuinsCompoundLayout.FindRoom("Platform");
        float top = p.floorY;
        Stairs("GrandStair", RuinsCompoundLayout.StairX0, RuinsCompoundLayout.StairX1,
            RuinsCompoundLayout.StairZ0, RuinsCompoundLayout.StairZ1, 0f, top);
        // 단 윗면: 꽉 찬 덩어리 (땅속부터) + 돌판. 옆면은 거석 받침 돌로 두른다.
        SolidFloor("PlatformTop", p.x0, p.z0, p.x1, p.z1, top);
        // 거석 받침: 큰 돌 여러 개를 단 둘레에 (시안 2번). 남쪽은 계단 자리를 비운다.
        float[] southX = { -20f, -13f, -7f, 7f, 13f, 20f };
        for (int i = 0; i < southX.Length; i++)
        {
            Megalith("PlatformStoneS" + i, southX[i], p.z0 + 0.2f, 3.8f, 1.8f, top);
        }
        for (int i = 0; i < 4; i++)
        {
            Megalith("PlatformStoneW" + i, p.x0 + 0.2f, p.z0 + 3f + i * 5.5f, 1.8f, 3.4f, top);
            Megalith("PlatformStoneE" + i, p.x1 - 0.2f, p.z0 + 3f + i * 5.5f, 1.8f, 3.4f, top);
        }
        // 단 위 기둥 여섯 개 (몇 개는 낮게 부러짐)
        float[] west = { 6f, 6f, 3.4f }, east = { 3f, 6f, 6f };
        for (int i = 0; i < 3; i++)
        {
            Column("PlatformColumnW" + i, -14f, 86f + i * 7f, top, west[i], 0.85f, 0.7f);
            Column("PlatformColumnE" + i, 14f, 86f + i * 7f, top, east[i], 0.85f, 0.7f);
        }
    }

    // ---------------------------------------------------------------- 성소 + 홀로 선 관문

    private static void BuildSanctum()
    {
        RuinsCompoundLayout.Room s = RuinsCompoundLayout.FindRoom("Sanctum");
        float top = s.floorY;
        // 홀로 선 관문: 기둥 둘 + 들보 (들보는 두 기둥 머리 위에 걸친다)
        float gateHeight = DoorByName("SanctumGate").height;
        Column("SanctumGateW", -4f, s.z0 - 1f, top, gateHeight, 0.85f, 0.7f);
        Column("SanctumGateE", 4f, s.z0 - 1f, top, gateHeight, 0.85f, 0.7f);
        Lintel("SanctumGateLintel", 0f, s.z0 - 1f, 11f, top + gateHeight + 0.5f);
        // 관문 양옆의 낮게 무너진 담 (남쪽 끝은 신전 단 북쪽 가장자리)
        WallLine("SanctumFenceW", -24f, s.z0, -6f, s.z0, 2.4f, top, null, 0.15f);
        WallLine("SanctumFenceE", 6f, s.z0, 24f, s.z0, 1.8f, top, null, 0.3f);
        SolidFloor("SanctumTop", s.x0, s.z0, s.x1, s.z1, top);
        WallLine("SanctumWest", s.x0, s.z0 + 2f, s.x0, s.z1, 3.8f, top, null, 0.2f);
        WallLine("SanctumEast", s.x1, s.z0 + 2f, s.x1, s.z1, 3.8f, top, null, 0.3f);
        WallLine("SanctumNorth", s.x0, s.z1, s.x1, s.z1, 3.8f, top, GapsForExit(), 0.2f);
    }

    private static List<float[]> GapsForExit()
    {
        return new List<float[]> { new[] { 0f, 5f } }; // 출구 문 폭 5m
    }


    // ---------------------------------------------------------------- 옆방 둘 (서쪽 회랑 북쪽 끝, 지하 계단 양옆)

    private static void BuildSideCells()
    {
        RuinsCompoundLayout.Room a = RuinsCompoundLayout.FindRoom("SideCellA");
        RuinsCompoundLayout.Room b = RuinsCompoundLayout.FindRoom("SideCellB");
        float h = RuinsCompoundLayout.WallHeight;
        // 각 옆방은 계단 쪽(안쪽) 담에 문 하나, 남쪽 담은 막힘. 북쪽·바깥쪽은 회랑의 담이 이미 있다.
        WallLine("SideCellA_East", a.x1, a.z0, a.x1, a.z1, h, 0f, GapsFor("SideCellADoor"), 0f);
        WallLine("SideCellA_South", a.x0, a.z0, a.x1, a.z0, h, 0f, null, 0f);
        WallLine("SideCellB_West", b.x0, b.z0, b.x0, b.z1, h, 0f, GapsFor("SideCellBDoor"), 0f);
        WallLine("SideCellB_South", b.x0, b.z0, b.x1, b.z0, h, 0f, null, 0f);
        DoorFrame(DoorByName("SideCellADoor"), 0f);
        DoorFrame(DoorByName("SideCellBDoor"), 0f);
    }

    // ---------------------------------------------------------------- 낡은 흔적: 모래 쌓임, 무너져 떨어진 돌

    // 이 시안(1차)의 낡은 흔적은 모양으로 만든다: 모래 더미(닫힌 낮은 원뿔대)와 떨어진 큰 돌.
    // 이끼·덩굴·금 간 자국은 재질 작업이라 따로 한다 (한 PR에 변경 하나).
    private static void BuildWear()
    {
        Material sand = EditorAssetUtility.CreateOrLoadPhotoMaterial("Assets/_Project/Art/Materials/Map/Ruins", "M_Ruins_Trail",
            "gravel-path", TestMapMaterials.HexColor("#D8CCBA"), 0.08f, 1.4f, 1f);
        // (x, z, 바닥 높이, 반지름): 방 모퉁이와 문 안쪽에 바람이 모은 모래
        float[][] drifts =
        {
            new[] { -12f, 20f, 0f, 1.8f }, new[] { 12.5f, 38f, 0f, 1.5f }, new[] { -22f, 42f, 0f, 2.4f }, new[] { 21f, 72f, 0f, 2.2f },
            new[] { -9f, 58f, 0f, 1.9f }, new[] { 16f, 47f, 0f, 1.6f }, new[] { -44f, 41f, 0f, 1.8f }, new[] { -25f, 73f, 0f, 1.7f },
            new[] { 44f, 63f, 4.5f, 1.6f }, new[] { -22f, 84f, 4.5f, 2.0f }, new[] { 21f, 100f, 4.5f, 2.3f }, new[] { 8f, 116f, 4.5f, 1.8f },
        };
        for (int i = 0; i < drifts.Length; i++)
        {
            float r = drifts[i][3];
            Mesh mound = RegionMeshKit.Cylinder(r, r * 0.25f, r * 0.28f, 18); // 낮고 둥근 더미 (밑면·윗면 닫힘)
            Vector3 pos = W(drifts[i][0], drifts[i][2] - 0.02f, drifts[i][1]);
            RegionMeshKit.Place("SandDrift" + i, root, mound, sand, pos, Quaternion.Euler(0f, i * 37f, 0f), RegionMeshKit.ColliderKind.None, false);
        }
        // 무너져 떨어진 큰 돌 (벽 곁 바닥에 누워 있다). 길을 막지 않게 벽 밑 한쪽에만.
        float[][] fallen =
        {
            new[] { -13.2f, 28f, 0f, 20f }, new[] { 22.8f, 60f, 0f, 70f }, new[] { -23f, 66f, 0f, 110f },
            new[] { 18f, 106f, 4.5f, 35f }, new[] { -20f, 103f, 4.5f, 80f },
        };
        for (int i = 0; i < fallen.Length; i++)
        {
            Mesh chunk = RuinPillarMeshes.ChippedBlock("RC_Fallen_" + i, new Vector3(1.7f, 0.9f, 1.1f), 0.05f, 0.5f, 0.25f, rng.Next());
            RegionMeshKit.Place("FallenChunk" + i, root, chunk, m.boulder, W(fallen[i][0], fallen[i][2] + 0.45f, fallen[i][1]),
                Quaternion.Euler(0f, fallen[i][3], 0f), RegionMeshKit.ColliderKind.Box);
        }
    }

    // ================================================================ 부품 도우미

    private static RuinsCompoundLayout.Door DoorByName(string doorName)
    {
        foreach (RuinsCompoundLayout.Door d in RuinsCompoundLayout.Doors)
        {
            if (d.name == doorName) { return d; }
        }
        throw new System.ArgumentException("문 이름이 없다: " + doorName);
    }

    // 문 이름으로 그 문의 틈(중심, 폭) 목록
    private static List<float[]> GapsFor(string doorName)
    {
        foreach (RuinsCompoundLayout.Door d in RuinsCompoundLayout.Doors)
        {
            if (d.name != doorName) { continue; }
            float center = d.alongX ? d.x : d.z;
            return new List<float[]> { new[] { center, d.width } };
        }
        return null;
    }

    /// <summary>
    /// 벽 한 줄 (월드가 아닌 단지 좌표 두 점 사이). gaps = 문 틈 (줄을 따라 잰 위치와 폭, 줄의 시작점이 0이 아니라 좌표 그대로가 아닌
    /// "줄 위의 x 또는 z 좌표" 값: 동서 줄이면 x, 남북 줄이면 z). baseY = 벽 밑 높이. ruin = 윗단 돌이 빠질 확률.
    /// </summary>
    private static void WallLine(string name, float x0, float z0, float x1, float z1, float height, float baseY, List<float[]> gaps, float ruin)
    {
        bool alongX = Mathf.Abs(z1 - z0) < 0.001f;
        float lo = alongX ? Mathf.Min(x0, x1) : Mathf.Min(z0, z1);
        float hi = alongX ? Mathf.Max(x0, x1) : Mathf.Max(z0, z1);
        // 틈을 뺀 구간들
        List<float[]> segments = new List<float[]> { new[] { lo, hi } };
        if (gaps != null)
        {
            foreach (float[] g in gaps)
            {
                float gl = g[0] - g[1] * 0.5f, gh = g[0] + g[1] * 0.5f;
                List<float[]> next = new List<float[]>();
                foreach (float[] s in segments)
                {
                    if (gh <= s[0] || gl >= s[1]) { next.Add(s); continue; }
                    if (gl > s[0]) { next.Add(new[] { s[0], gl }); }
                    if (gh < s[1]) { next.Add(new[] { gh, s[1] }); }
                }
                segments = next;
            }
        }
        int index = 0;
        foreach (float[] s in segments)
        {
            float length = s[1] - s[0];
            if (length < 0.3f) { continue; }
            float mid = (s[0] + s[1]) * 0.5f;
            Mesh mesh = FittedMasonry.Wall(name + "_" + index, length, height, WallThickness, rng.Next(), ruin);
            Vector3 pos = alongX ? W(mid, baseY, z0) : W(x0, baseY, mid);
            Quaternion rot = alongX ? Quaternion.identity : Quaternion.Euler(0f, 90f, 0f);
            // 벽 밑은 기초까지 이어 땅에 박는다 (밑에 틈이 보이지 않게)
            Vector3 foundMin = alongX ? W(s[0], baseY - FoundationDepth, z0 - WallThickness * 0.5f) : W(x0 - WallThickness * 0.5f, baseY - FoundationDepth, s[0]);
            Vector3 foundMax = alongX ? W(s[1], baseY + 0.05f, z0 + WallThickness * 0.5f) : W(x0 + WallThickness * 0.5f, baseY + 0.05f, s[1]);
            RegionMeshKit.Block(name + "_Foundation" + index, root, foundMin, foundMax, m.boulder, RegionMeshKit.ColliderKind.None, false);
            RegionMeshKit.Place(name + index, root, mesh, m.boulder, pos, rot, RegionMeshKit.ColliderKind.Box);
            index++;
        }
    }

    // 돌판 바닥 한 방 (윗면이 floorY). 밑에는 기초를 채운다.
    private static void Floor(string name, float x0, float z0, float x1, float z1, float floorY)
    {
        if (x1 - x0 < 0.5f || z1 - z0 < 0.5f) { return; }
        float sizeX = x1 - x0, sizeZ = z1 - z0;
        Mesh mesh = FittedMasonry.Floor(name, sizeX, sizeZ, rng.Next(), 2.6f);
        // 메시 윗면은 지역 y = 0.24. 윗면이 floorY가 되게 내려 놓는다.
        RegionMeshKit.Place(name, root, mesh, m.path, W((x0 + x1) * 0.5f, floorY - 0.24f, (z0 + z1) * 0.5f), Quaternion.identity, RegionMeshKit.ColliderKind.Box, false);
        RegionMeshKit.Block(name + "_Base", root, W(x0, floorY - 0.24f - FoundationDepth, z0), W(x1, floorY - 0.24f, z1), m.boulder, RegionMeshKit.ColliderKind.None, false);
    }

    // 높은 단(꽉 찬 덩어리): 땅속부터 윗면까지 한 덩어리 + 윗면에 돌판
    private static void SolidFloor(string name, float x0, float z0, float x1, float z1, float topY)
    {
        if (x1 - x0 < 0.5f || z1 - z0 < 0.5f) { return; }
        RegionMeshKit.Block(name + "_Mass", root, W(x0, -FoundationDepth, z0), W(x1, topY - 0.24f, z1), m.boulder);
        Floor(name, x0, z0, x1, z1, topY);
    }

    // 계단: 높은 쪽 끝(fromZ=낮은 쪽 시작)에서 한 칸씩. zStart에서 zEnd 방향으로 높이가 lowY → highY로 변한다.
    // 한 칸은 땅속까지 꽉 찬 상자 (얇은 판을 기울이지 않는다).
    private static void Stairs(string name, float x0, float x1, float zStart, float zEnd, float lowY, float highY)
    {
        int count = RuinsCompoundLayout.StairStepCount(highY - lowY);
        float dir = Mathf.Sign(zEnd - zStart);
        float depth = Mathf.Abs(zEnd - zStart) / count;
        float bottom = Mathf.Min(lowY, highY) - FoundationDepth;
        for (int i = 0; i < count; i++)
        {
            float topY = lowY + (highY - lowY) * (i + 1) / count;
            float za = zStart + dir * depth * i, zb = zStart + dir * depth * (i + 1);
            RegionMeshKit.Block(name + i, root, W(x0, bottom, Mathf.Min(za, zb)), W(x1, topY, Mathf.Max(za, zb)), m.path);
        }
    }

    // 기둥: 세로 홈 기둥 + 둥근 방석 + 네모 판 (높이 > 6이면 머리 장식까지, 아니면 부러진 윗면)
    private static void Column(string name, float x, float z, float baseY, float height, float bottomRadius, float topRadius, bool forceIntact = false)
    {
        bool intact = forceIntact || height > 4.5f; // 낮아도 들보를 받치는 문틀 기둥은 머리 장식까지 온전하다
        float capHeight = intact ? 0.9f : 0f;
        float shaft = height - capHeight + 0.3f; // 0.3m 땅에 박은 만큼 더 길게: 꼭대기가 baseY + height가 된다
        int seed = rng.Next();
        Mesh shaftMesh = intact
            ? RuinPillarMeshes.FlutedColumn("RC_Shaft_" + name, bottomRadius, topRadius, shaft, 0.03f, seed)
            : RuinPillarMeshes.FlutedColumn("RC_Broken_" + name, bottomRadius, topRadius, shaft, 0.03f, seed, 0.6f, (float)rng.NextDouble() * 6.28f);
        RegionMeshKit.Place(name, root, shaftMesh, m.boulder, W(x, baseY - 0.3f, z), Quaternion.identity, RegionMeshKit.ColliderKind.Box);
        if (!intact) { return; }
        float top = baseY - 0.3f + shaft;
        Mesh cushion = RuinPillarMeshes.Capital("RC_Cushion_" + name, topRadius, topRadius * 1.35f, 0.4f, 0.02f, seed + 1);
        RegionMeshKit.Place(name + "_Cushion", root, cushion, m.boulder, W(x, top, z), Quaternion.identity, RegionMeshKit.ColliderKind.None, false);
        Mesh abacus = RuinPillarMeshes.ChippedBlock("RC_Abacus_" + name, new Vector3(topRadius * 3.0f, 0.5f, topRadius * 3.0f), 0.02f, 0.5f, 0.2f, seed + 2);
        RegionMeshKit.Place(name + "_Abacus", root, abacus, m.boulder, W(x, top + 0.4f + 0.25f, z), Quaternion.identity, RegionMeshKit.ColliderKind.None, false);
    }

    // 들보: 두 기둥 머리 위에 걸치는 긴 돌
    private static void Lintel(string name, float x, float z, float length, float centerY)
    {
        Mesh mesh = RuinPillarMeshes.ChippedBlock("RC_Lintel_" + name, new Vector3(length, 1.0f, 1.8f), 0.03f, 1.0f, 0.4f, rng.Next());
        RegionMeshKit.Place(name, root, mesh, m.boulder, W(x, centerY, z), Quaternion.identity, RegionMeshKit.ColliderKind.Box);
    }

    // 거석 받침 돌: 큰 이 빠진 돌덩이 (땅·단에 반쯤 묻힘)
    private static void Megalith(string name, float x, float z, float sizeX, float sizeZ, float topY)
    {
        float sizeY = topY + 1.1f; // 땅속 0.5m부터 단 윗면 위 0.6m까지 (땅에서 솟은 큰 받침 돌)
        Mesh mesh = RuinPillarMeshes.ChippedBlock("RC_Mega_" + name, new Vector3(sizeX, sizeY, sizeZ), 0.06f, Mathf.Min(sizeX, sizeZ) * 0.3f, 0.5f, rng.Next());
        RegionMeshKit.Place(name, root, mesh, m.boulder, W(x, (topY + 0.6f - 0.5f) * 0.5f, z), Quaternion.Euler(0f, (float)(rng.NextDouble() - 0.5) * 6f, 0f), RegionMeshKit.ColliderKind.Box);
    }

    // 지붕: 방 둘레 벽 꼭대기에 걸치는 석판 줄 (안쪽에 가운데 들보와 기둥). 석판 사이는 빛이 드는 틈, 일부는 무너져 빠졌다.
    private static void Roof(string name, RuinsCompoundLayout.Room room, float wallTop, bool slits)
    {
        float width = room.x1 - room.x0, depth = room.z1 - room.z0;
        // 가운데 들보 한 줄(남북 방향) + 기둥 둘: 석판이 벽에서 들보까지 걸치도록 (한쪽 길이 = 폭의 절반)
        float cx = (room.x0 + room.x1) * 0.5f;
        bool wide = width > 20f;
        if (wide)
        {
            float beamY = wallTop - 1.0f; // 기둥 꼭대기 = 들보 밑면 (들보 두께 1m, 윗면 = 벽 꼭대기)
            Column(name + "_PostA", cx, room.z0 + depth * 0.3f, 0f, beamY, 0.8f, 0.7f);
            Column(name + "_PostB", cx, room.z0 + depth * 0.7f, 0f, beamY, 0.8f, 0.7f);
            Mesh beam = RuinPillarMeshes.ChippedBlock("RC_Beam_" + name, new Vector3(1.6f, 1.0f, depth - 1f), 0.03f, 1.2f, 0.4f, rng.Next());
            RegionMeshKit.Place(name + "_Beam", root, beam, m.boulder, W(cx, beamY + 0.5f, (room.z0 + room.z1) * 0.5f), Quaternion.identity, RegionMeshKit.ColliderKind.Box);
        }
        int count = Mathf.CeilToInt(depth / (RoofSlabLength + RoofSlitWidth));
        float step = depth / count;
        float y = wallTop + RoofSlabThickness * 0.5f;
        for (int i = 0; i < count; i++)
        {
            if (slits && rng.NextDouble() < RoofCollapseChance) { continue; } // 무너져 빠진 석판 = 큰 빛 구멍
            float zc = room.z0 + step * (i + 0.5f);
            if (wide)
            {
                float half = width * 0.5f + 0.4f;
                Slab(name + "_L" + i, room.x0 + half * 0.5f - 0.2f, zc, half, step - RoofSlitWidth, y - RoofSlabThickness * 0.5f);
                if (rng.NextDouble() > RoofCollapseChance) { Slab(name + "_R" + i, room.x1 - half * 0.5f + 0.2f, zc, half, step - RoofSlitWidth, y - RoofSlabThickness * 0.5f); }
            }
            else
            {
                Slab(name + "_S" + i, cx, zc, width + 0.8f, step - RoofSlitWidth, y - RoofSlabThickness * 0.5f);
            }
        }
    }

    // 지붕·천장 석판 한 장 (윗면 아랫면 닫힘, 아랫면이 baseY, 두께 RoofSlabThickness)
    private static void Slab(string name, float cx, float cz, float sizeX, float sizeZ, float baseY)
    {
        if (sizeX < 0.5f || sizeZ < 0.5f) { return; }
        Mesh mesh = RuinPillarMeshes.ChippedBlock("RC_Slab_" + name, new Vector3(sizeX, RoofSlabThickness, sizeZ), 0.03f, 0.8f, 0.25f, rng.Next());
        RegionMeshKit.Place(name, root, mesh, m.boulder, W(cx, baseY + RoofSlabThickness * 0.5f, cz), Quaternion.identity, RegionMeshKit.ColliderKind.Box);
    }

    // 문틀: 좌우 기둥 + 위 들보 (벽 틈 양옆, 문 높이 + 0.4)
    private static void DoorFrame(RuinsCompoundLayout.Door d, float baseY)
    {
        float half = d.width * 0.5f + 0.5f;
        float ax = d.alongX ? 1f : 0f, az = d.alongX ? 0f : 1f;
        Column("Frame_" + d.name + "_A", d.x - ax * half, d.z - az * half, baseY, d.height, 0.5f, 0.45f, true);
        Column("Frame_" + d.name + "_B", d.x + ax * half, d.z + az * half, baseY, d.height, 0.5f, 0.45f, true);
        Mesh lintel = RuinPillarMeshes.ChippedBlock("RC_DoorLintel_" + d.name, new Vector3(d.alongX ? d.width + 2.2f : 1.6f, 0.8f, d.alongX ? 1.6f : d.width + 2.2f), 0.03f, 0.6f, 0.2f, rng.Next());
        RegionMeshKit.Place("Lintel_" + d.name, root, lintel, m.boulder, W(d.x, baseY + d.height + 0.4f, d.z), Quaternion.identity, RegionMeshKit.ColliderKind.Box);
    }
}
