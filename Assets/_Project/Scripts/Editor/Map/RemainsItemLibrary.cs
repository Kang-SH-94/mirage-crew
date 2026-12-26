// =============================================================================
// RemainsItemLibrary.cs  (에디터 전용)
// 역할: 죽은 모험가의 유품 한 곳에 놓일 "소지품 하나하나"의 모양을 만들고, 지역 분위기(RegionStyle)마다
//       어떤 소지품이 나올 수 있는지 목록(풀)을 돌려준다. 어떤 것을 몇 개, 어디에 놓을지는 FallenExplorerRemainsBuilder가 정한다.
// 붙이는 곳: 어디에도 붙이지 않는다. FallenExplorerRemainsBuilder가 불러 쓴다.
//
// 왜 만들었나 (2026-12-13 테스트 지적: "유품이 너무 다 똑같은 물건만 있어"):
//   모든 유품 자리가 배낭 + 모자 + 등불 + 널빤지로 똑같았다. 소지품을 낱개 부품으로 나누고, 지역 분위기에 맞는
//   목록에서 자리마다 다른 조합을 뽑게 했다 (던전 = 횃불 토막·열쇠 꾸러미, 동굴·광산 = 곡괭이·부서진 등불,
//   협곡 = 얼음도끼·지도통·밧줄 …).
//
// 그래픽 규칙 (CLAUDE.md 11번): 소품은 setting의 바로 아래 자식 묶음이고, 다 놓은 뒤 FallenExplorerRemainsBuilder.GroundParts가
//   실제 가장 낮은 점을 바닥에 맞춘다 (손으로 쓴 높이를 믿지 않으니 돌바닥에서도 묻히거나 뜨지 않는다). 유품은 줍는 물건이 아니라
//   장식이라 충돌체는 없다. 크기는 보물 배율(약 2.2배) 적용 전 숫자다.
//   실내(동굴·던전·광산·유적)에는 야외 모래·흙 재질을 쓰지 않는다 (RegionMaterialCheck).
// =============================================================================
using System.Collections.Generic;
using UnityEngine;

public enum RemainsItem
{
    Hat, Canteen, BedrollRolled, BedrollOpen, RopeCoil, MapTube, Journal, IceAxe, Pickaxe,
    Cloak, Boot, StaffPieces, TinCup, TorchStub, KeyRing, OilFlask, CrackedLantern, Trowel,
    BrokenPickaxe = 18, // 끝에 추가 (숫자 직접 적기: 12번 규칙)
}

public static class RemainsItemLibrary
{
    /// <summary>지역 분위기에 맞는 소지품 목록. 같은 분위기끼리도 자리마다 다른 몇 개를 뽑는다.</summary>
    public static RemainsItem[] PoolFor(RegionStyle style)
    {
        switch (style)
        {
            case RegionStyle.Cave:
                return new[] { RemainsItem.CrackedLantern, RemainsItem.Pickaxe, RemainsItem.BrokenPickaxe, RemainsItem.RopeCoil, RemainsItem.TorchStub,
                    RemainsItem.Canteen, RemainsItem.Cloak, RemainsItem.BedrollRolled, RemainsItem.Journal, RemainsItem.Boot, RemainsItem.TinCup };
            case RegionStyle.Dungeon:
                return new[] { RemainsItem.TorchStub, RemainsItem.MapTube, RemainsItem.Journal, RemainsItem.KeyRing, RemainsItem.OilFlask,
                    RemainsItem.RopeCoil, RemainsItem.CrackedLantern, RemainsItem.Cloak, RemainsItem.Boot, RemainsItem.TinCup };
            case RegionStyle.Ruins:
                return new[] { RemainsItem.Trowel, RemainsItem.Journal, RemainsItem.MapTube, RemainsItem.Hat, RemainsItem.Canteen,
                    RemainsItem.RopeCoil, RemainsItem.Cloak, RemainsItem.BedrollRolled, RemainsItem.Boot };
            case RegionStyle.Mine:
                return new[] { RemainsItem.Pickaxe, RemainsItem.BrokenPickaxe, RemainsItem.CrackedLantern, RemainsItem.RopeCoil, RemainsItem.Canteen, RemainsItem.Hat,
                    RemainsItem.Boot, RemainsItem.Journal, RemainsItem.TinCup, RemainsItem.TorchStub, RemainsItem.Cloak };
            case RegionStyle.SporeBog:
                return new[] { RemainsItem.Hat, RemainsItem.Boot, RemainsItem.Cloak, RemainsItem.Journal, RemainsItem.StaffPieces,
                    RemainsItem.Canteen, RemainsItem.RopeCoil, RemainsItem.TinCup, RemainsItem.OilFlask };
            default: // 협곡, 소금 평원, 고원, 산악: 마른 야외
                return new[] { RemainsItem.Hat, RemainsItem.Canteen, RemainsItem.BedrollRolled, RemainsItem.BedrollOpen, RemainsItem.RopeCoil,
                    RemainsItem.MapTube, RemainsItem.Journal, RemainsItem.IceAxe, RemainsItem.Cloak, RemainsItem.Boot,
                    RemainsItem.StaffPieces, RemainsItem.TinCup, RemainsItem.CrackedLantern, RemainsItem.BrokenPickaxe };
        }
    }

    /// <summary>모래 무더기를 둘 수 있는 마른 야외인지 (실내·늪에는 야외 모래 재질을 쓰지 않는다)</summary>
    public static bool AllowsSand(RegionStyle style)
    {
        return style == RegionStyle.Canyon || style == RegionStyle.SaltFlats || style == RegionStyle.Highland || style == RegionStyle.Alpine;
    }

    /// <summary>소지품 하나를 만들어 setting 아래에 둔다 (localPosition/yaw는 setting 기준, 대략의 자리 — 물리로 내려앉는다).</summary>
    public static void Build(RemainsItem item, Transform setting, Vector3 localPosition, float yaw, TestMapMaterials m)
    {
        Transform group = CreateGroup(item.ToString(), setting, localPosition, yaw);
        switch (item)
        {
            case RemainsItem.Hat: Hat(group, m); break;
            case RemainsItem.Canteen: Canteen(group, m); break;
            case RemainsItem.BedrollRolled: BedrollRolled(group, m); break;
            case RemainsItem.BedrollOpen: Sheet(group, FallenExplorerRemainsBuilder.FadedCloth(), 0.26f, 0.38f, 63); break;
            case RemainsItem.RopeCoil: RopeCoil(group, m); break;
            case RemainsItem.MapTube: MapTube(group, m); break;
            case RemainsItem.Journal: Journal(group, m); break;
            case RemainsItem.IceAxe: Axe(group, m, false); break;
            case RemainsItem.Pickaxe: Axe(group, m, true); break;
            case RemainsItem.BrokenPickaxe: BrokenPickaxe(group, m); break;
            case RemainsItem.Cloak: Cloak(group, m); break;
            case RemainsItem.Boot: Boot(group, m); break;
            case RemainsItem.StaffPieces: StaffPieces(group, m); break;
            case RemainsItem.TinCup: TinCup(group, m); break;
            case RemainsItem.TorchStub: TorchStub(group, m); break;
            case RemainsItem.KeyRing: KeyRing(group, m); break;
            case RemainsItem.OilFlask: OilFlask(group, m); break;
            case RemainsItem.CrackedLantern: CrackedLantern(group, m); break;
            default: Trowel(group, m); break;
        }
    }

    // 큰 배낭(동전이 쏟아진 유품): 몸통 + 앞주머니 + 덧댄 조각 + 버클 둘 + 박음질 + 어깨끈 둘(하나는 끌려 나감) + 찢겨 떨어진 덮개
    public static void BuildPack(Transform setting, Vector3 localPosition, float yaw, TestMapMaterials m)
    {
        Transform group = CreateGroup("Pack", setting, localPosition, yaw);
        Mesh pack = ProceduralMeshLibrary.GetRoundedBox("RBox_RemainsPackB", new Vector3(0.26f, 0.11f, 0.32f), 0.035f, 3);
        Put(group, "RemainsPack", pack, Canvas(), new Vector3(0f, 0.05f, 0f), new Vector3(24f, 0f, 30f));
        Mesh pocket = ProceduralMeshLibrary.GetRoundedBox("RBox_RemainsPackPocketB", new Vector3(0.18f, 0.08f, 0.045f), 0.018f, 2);
        Put(group, "RemainsPocket", pocket, Leather(), new Vector3(0.02f, 0.04f, 0.17f), new Vector3(24f, 0f, 30f));
        Mesh patch = ProceduralMeshLibrary.GetRoundedBox("RBox_RemainsPackPatchB", new Vector3(0.08f, 0.012f, 0.06f), 0.004f, 1);
        Put(group, "RemainsPatch", patch, Cloth(), new Vector3(-0.04f, 0.095f, -0.04f), new Vector3(24f, 20f, 30f));
        Buckle(group, new Vector3(-0.02f, 0.06f, 0.2f), new Vector3(24f, 0f, 30f));
        Buckle(group, new Vector3(0.07f, 0.075f, 0.2f), new Vector3(24f, 0f, 30f));
        Stitches(group, new Vector3(-0.07f, 0.1f, 0.1f), new Vector3(1f, 0f, -0.2f), 7, 0.02f, new Vector3(24f, 0f, 30f));
        Gash(group, m, new Vector3(-0.05f, 0.108f, 0.06f), new Vector3(24f, 20f, 30f));
        Mesh strap = ProceduralMeshLibrary.GetRoundedBox("RBox_RemainsStrapB", new Vector3(0.022f, 0.008f, 0.3f), 0.003f, 1);
        Put(group, "RemainsStrap", strap, Leather(), new Vector3(-0.1f, 0.006f, -0.26f), new Vector3(0f, -18f, 0f));
        Put(group, "RemainsStrap", strap, Leather(), new Vector3(-0.2f, 0.006f, -0.5f), new Vector3(0f, 30f, 0f), Vector3.one * 0.6f);
        Mesh flap = ProceduralMeshLibrary.GetRoundedBox("RBox_RemainsFlapB", new Vector3(0.24f, 0.018f, 0.14f), 0.008f, 2);
        Put(group, "RemainsFlap", flap, Leather(), new Vector3(0.26f, 0.012f, 0.2f), new Vector3(0f, -50f, 6f));
        Put(group, "FlapBuckle", ProceduralMeshLibrary.GetRoundedBox("RBox_RemainsFlapTab", new Vector3(0.02f, 0.006f, 0.05f), 0.002f, 1), Metal(), new Vector3(0.22f, 0.024f, 0.26f), new Vector3(0f, -50f, 6f));
    }

    // 작은 어깨 가방(동전이 쏟아진 유품): 열린 덮개 + 버클 + 가장자리 박음질 + 끈과 쇠고리 + 덧댄 모서리
    public static void BuildSatchel(Transform setting, Vector3 localPosition, float yaw, TestMapMaterials m)
    {
        Transform group = CreateGroup("Satchel", setting, localPosition, yaw);
        Mesh body = ProceduralMeshLibrary.GetRoundedBox("RBox_RemainsSatchelB", new Vector3(0.2f, 0.09f, 0.14f), 0.03f, 3);
        Put(group, "RemainsSatchel", body, Leather(), new Vector3(0f, 0.045f, 0f), new Vector3(10f, 0f, 20f));
        Mesh flap = ProceduralMeshLibrary.GetRoundedBox("RBox_RemainsSatchelFlapB", new Vector3(0.19f, 0.014f, 0.1f), 0.006f, 2);
        Put(group, "RemainsFlap", flap, Canvas(), new Vector3(0.02f, 0.03f, 0.13f), new Vector3(-12f, 8f, 10f));
        Mesh strap = ProceduralMeshLibrary.GetRoundedBox("RBox_RemainsSatchelStrapB", new Vector3(0.02f, 0.008f, 0.42f), 0.003f, 1);
        Put(group, "RemainsStrap", strap, Leather(), new Vector3(-0.12f, 0.006f, -0.2f), new Vector3(0f, 25f, 0f));
        Gash(group, m, new Vector3(0.0f, 0.094f, -0.02f), new Vector3(10f, 15f, 20f));
        Buckle(group, new Vector3(0f, 0.05f, 0.1f), new Vector3(70f, 0f, 0f));
        Put(group, "StrapRing", ProceduralMeshLibrary.GetTorus("Torus_RemainsSatchelRing", 0.016f, 0.004f, 10, 4), Metal(), new Vector3(-0.1f, 0.03f, 0.0f), new Vector3(60f, 0f, 20f));
        Mesh corner = ProceduralMeshLibrary.GetRoundedBox("RBox_RemainsSatchelCorner", new Vector3(0.03f, 0.006f, 0.03f), 0.004f, 1);
        Put(group, "Corner", corner, Cloth(), new Vector3(0.08f, 0.09f, -0.05f), new Vector3(10f, 0f, 20f));
        Stitches(group, new Vector3(-0.07f, 0.092f, -0.06f), Vector3.forward, 7, 0.018f, new Vector3(10f, 90f, 20f));
    }

    // ------------------------------------------------------------ 소지품 모양
    // 2026-12-13 사용자: "물품의 퀄리티는 올려야 할 것 같아". 도형 하나가 아니라 끈·버클·박음질·테두리·이음쇠로 나눠 만든다.
    // 작은 부품은 같은 메시를 여러 번 쓰고(박음질 점, 못), 새 메시는 이름이 같으면 캐시를 공유한다.

    private static Material Leather() { return FallenExplorerRemainsBuilder.WornLeather(); }
    private static Material Canvas() { return FallenExplorerRemainsBuilder.WornCanvas(); }
    private static Material Metal() { return FallenExplorerRemainsBuilder.RustyMetal(); }
    private static Material Wood() { return FallenExplorerRemainsBuilder.OldWood(); }
    private static Material Cloth() { return FallenExplorerRemainsBuilder.FadedCloth(); }

    // 누운 원기둥의 위치를 "가운데" 기준으로 바꾼다. 원기둥 메시는 밑면이 기준점이라, 눕히면 한쪽 끝만 위치에 닿고
    // 나머지가 반대로 뻗어서 부품(마개, 테)이 떨어져 보였다. center에 몸통 가운데가 오도록 밑면 자리를 계산한다.
    private static Vector3 Mid(Vector3 center, float length, Vector3 euler)
    {
        return center - Quaternion.Euler(euler) * Vector3.up * (length * 0.5f);
    }

    // 찢어진 자리: 어두운 속이 보이는 틈과 너덜한 가장자리 (유품이라 가방이 멀쩡하지 않다)
    private static void Gash(Transform g, TestMapMaterials m, Vector3 position, Vector3 euler)
    {
        Put(g, "Gash", ProceduralMeshLibrary.GetRoundedBox("RBox_RemainsGash", new Vector3(0.07f, 0.004f, 0.026f), 0.001f, 1), m.trapHole, position, euler);
        Mesh frill = ProceduralMeshLibrary.GetRoundedBox("RBox_RemainsFrill", new Vector3(0.03f, 0.004f, 0.006f), 0.001f, 1);
        Quaternion q = Quaternion.Euler(euler);
        Put(g, "Frill", frill, Canvas(), position + q * new Vector3(-0.03f, 0.003f, 0.02f), euler + new Vector3(0f, 25f, 0f));
        Put(g, "Frill", frill, Canvas(), position + q * new Vector3(0.025f, 0.003f, -0.02f), euler + new Vector3(0f, -30f, 0f));
        Put(g, "Frill", frill, Canvas(), position + q * new Vector3(0.0f, 0.003f, 0.024f), euler + new Vector3(0f, 8f, 0f));
    }

    // 박음질: 가죽·천 솔기를 따라 작은 점을 count개 찍는다 (start에서 dir 방향, 간격 spacing). 점 메시는 모두 같은 것.
    private static void Stitches(Transform g, Vector3 start, Vector3 dir, int count, float spacing, Vector3 euler)
    {
        Mesh dot = ProceduralMeshLibrary.GetRoundedBox("RBox_RemainsStitch", new Vector3(0.01f, 0.004f, 0.004f), 0.0012f, 1);
        for (int i = 0; i < count; i++)
        {
            Put(g, "Stitch", dot, Cloth(), start + dir.normalized * (spacing * i), euler);
        }
    }

    // 버클: 테두리 고리 + 가로 살대. 쇠가 녹슬었다.
    private static void Buckle(Transform g, Vector3 position, Vector3 euler)
    {
        Put(g, "BuckleRing", ProceduralMeshLibrary.GetTorus("Torus_RemainsBuckleRing", 0.016f, 0.003f, 10, 4), Metal(), position, euler);
        Put(g, "BuckleBar", ProceduralMeshLibrary.GetRoundedBox("RBox_RemainsBuckleBar", new Vector3(0.032f, 0.005f, 0.005f), 0.0015f, 1), Metal(), position, euler);
    }

    private static void Hat(Transform g, TestMapMaterials m)
    {
        // 챙은 가장자리가 해져 두툼하고, 머리통은 찌그러져 위가 눌렸으며, 띠 매듭이 있다
        Put(g, "Brim", NatureMeshLibrary.GetTaperedCylinder("Taper_RemainsHatBrim", 0.14f, 0.135f, 0.012f, 14), Leather(), Vector3.zero, Vector3.zero);
        Put(g, "BrimEdge", ProceduralMeshLibrary.GetTorus("Torus_RemainsHatEdge", 0.137f, 0.006f, 16, 4), Leather(), new Vector3(0f, 0.006f, 0f), new Vector3(90f, 0f, 0f));
        Put(g, "Crown", NatureMeshLibrary.GetTaperedCylinder("Taper_RemainsHatCrown", 0.068f, 0.055f, 0.07f, 12), Leather(), new Vector3(0f, 0.01f, 0f), new Vector3(0f, 0f, 4f));
        Put(g, "CrownTop", NatureMeshLibrary.GetTaperedCylinder("Taper_RemainsHatTop", 0.052f, 0.04f, 0.012f, 12), Leather(), new Vector3(0.004f, 0.078f, 0f), Vector3.zero);
        Put(g, "Band", ProceduralMeshLibrary.GetTorus("Torus_RemainsHatBand", 0.066f, 0.006f, 14, 4), Cloth(), new Vector3(0f, 0.03f, 0f), new Vector3(90f, 0f, 0f));
        Put(g, "BandKnot", ProceduralMeshLibrary.GetRoundedBox("RBox_RemainsHatKnot", new Vector3(0.02f, 0.014f, 0.012f), 0.004f, 2), Cloth(), new Vector3(0.066f, 0.03f, 0f), Vector3.zero);
    }

    private static void Canteen(Transform g, TestMapMaterials m)
    {
        // 실제 군용 물통(2026-12-13 사용자: "물병은 물병처럼 안 보여"): 납작하고 둥근 몸통 + 천 덮개 + 테두리 박음질 + 가장자리 목 + 쇠사슬 달린 마개 + 가죽 끈.
        // 눕혀 놓으면 둥근 방석처럼 보이므로 살짝 기울이고, 목과 마개를 가장자리로 확 내밀어 "물통"으로 읽히게 한다.
        Vector3 tilt = new Vector3(6f, 0f, 4f);
        Put(g, "Body", NatureMeshLibrary.GetTaperedCylinder("Taper_RemainsCanteenDisc", 0.07f, 0.068f, 0.034f, 18), Canvas(), Mid(new Vector3(0f, 0.022f, 0f), 0.034f, tilt), tilt);
        Mesh rim = ProceduralMeshLibrary.GetTorus("Torus_RemainsCanteenDiscRim", 0.068f, 0.005f, 18, 4);
        Put(g, "Rim", rim, Metal(), new Vector3(0f, 0.04f, 0f), new Vector3(90f + tilt.x, 0f, tilt.z));
        Put(g, "Rim", rim, Metal(), new Vector3(0f, 0.004f, 0f), new Vector3(90f + tilt.x, 0f, tilt.z));
        // 가운데 덧댄 가죽 원판: 위에서 보면 납작한 물통 몸통임을 알려 준다 (그릇처럼 보이지 않게)
        Put(g, "Panel", NatureMeshLibrary.GetTaperedCylinder("Taper_RemainsCanteenPanel", 0.044f, 0.042f, 0.006f, 14), Leather(), Mid(new Vector3(0f, 0.04f, 0f), 0.006f, tilt), tilt);
        Mesh dot = ProceduralMeshLibrary.GetRoundedBox("RBox_RemainsStitch", new Vector3(0.01f, 0.004f, 0.004f), 0.0012f, 1);
        for (int i = 0; i < 14; i++)
        {
            float a = i * Mathf.PI * 2f / 14f;
            Put(g, "Stitch", dot, Cloth(), new Vector3(Mathf.Cos(a) * 0.056f, 0.043f, Mathf.Sin(a) * 0.056f), new Vector3(0f, -a * Mathf.Rad2Deg + 90f, 0f));
        }
        // 목과 마개: 가장자리(+x)에서 밖으로 튀어나온다
        Put(g, "Neck", NatureMeshLibrary.GetTaperedCylinder("Taper_RemainsCanteenNeckV", 0.022f, 0.018f, 0.03f, 10), Metal(), Mid(new Vector3(0.088f, 0.022f, 0f), 0.03f, new Vector3(0f, 0f, -90f)), new Vector3(0f, 0f, -90f));
        Put(g, "Cap", NatureMeshLibrary.GetTaperedCylinder("Taper_RemainsCanteenCapV", 0.026f, 0.02f, 0.024f, 10), Metal(), Mid(new Vector3(0.115f, 0.022f, 0f), 0.024f, new Vector3(0f, 0f, -90f)), new Vector3(0f, 0f, -90f));
        // 마개 쇠사슬: 마개에서 몸통 위로 늘어진 작은 고리 셋
        Mesh link = ProceduralMeshLibrary.GetTorus("Torus_RemainsCanteenLink", 0.008f, 0.0018f, 8, 4);
        Put(g, "Chain", link, Metal(), new Vector3(0.1f, 0.046f, 0.016f), new Vector3(0f, 20f, 0f));
        Put(g, "Chain", link, Metal(), new Vector3(0.088f, 0.048f, 0.026f), new Vector3(90f, 20f, 0f));
        Put(g, "Chain", link, Metal(), new Vector3(0.076f, 0.046f, 0.034f), new Vector3(0f, 20f, 0f));
        // 가죽 끈: 몸통 옆으로 길게 끌려 나갔고, 끝에 버클
        Put(g, "Strap", ProceduralMeshLibrary.GetRoundedBox("RBox_RemainsCanteenStrapV", new Vector3(0.2f, 0.006f, 0.02f), 0.002f, 1), Leather(), new Vector3(-0.17f, 0.006f, 0.03f), new Vector3(0f, 14f, 0f));
        Buckle(g, new Vector3(-0.07f, 0.034f, 0.02f), new Vector3(90f, 14f, 0f));
    }

    private static void BedrollRolled(Transform g, TestMapMaterials m)
    {
        // 말린 담요: 겹친 끝이 보이는 두 겹 + 가죽 끈 둘 + 풀린 끈 자락
        Put(g, "Roll", NatureMeshLibrary.GetTaperedCylinder("Taper_RemainsBedroll", 0.05f, 0.05f, 0.3f, 10), Cloth(), Mid(new Vector3(0f, 0.05f, 0f), 0.3f, new Vector3(0f, 0f, 90f)), new Vector3(0f, 0f, 90f));
        Put(g, "RollCore", NatureMeshLibrary.GetTaperedCylinder("Taper_RemainsBedrollCore", 0.034f, 0.034f, 0.31f, 8), Canvas(), Mid(new Vector3(0f, 0.05f, 0f), 0.31f, new Vector3(0f, 0f, 90f)), new Vector3(0f, 0f, 90f));
        Mesh band = ProceduralMeshLibrary.GetTorus("Torus_RemainsRollBand", 0.054f, 0.006f, 12, 4);
        Put(g, "Band", band, Leather(), new Vector3(-0.07f, 0.05f, 0f), new Vector3(0f, 90f, 0f));
        Put(g, "Band", band, Leather(), new Vector3(0.07f, 0.05f, 0f), new Vector3(0f, 90f, 0f));
        Buckle(g, new Vector3(0.07f, 0.1f, 0f), new Vector3(0f, 90f, 0f));
        Put(g, "StrapTail", ProceduralMeshLibrary.GetRoundedBox("RBox_RemainsRollTail", new Vector3(0.012f, 0.004f, 0.1f), 0.002f, 1), Leather(), new Vector3(0.1f, 0.008f, 0.07f), new Vector3(0f, 30f, 0f));
    }

    private static void RopeCoil(Transform g, TestMapMaterials m)
    {
        // 꼬인 밧줄 타래: 줄이 한 겹씩 엇갈려 쌓이고, 감은 자리를 묶은 줄과 풀린 끝(올이 풀린 끝 매듭)이 있다
        Mesh ring = ProceduralMeshLibrary.GetTorus("Torus_RemainsRopeV", 0.07f, 0.013f, 18, 6);
        for (int i = 0; i < 4; i++)
        {
            Put(g, "Rope", ring, m.rope, new Vector3(0f, 0.014f + i * 0.018f, 0f), new Vector3(90f, i * 37f, 0f), Vector3.one * (1f - i * 0.07f));
        }
        Put(g, "Tie", ProceduralMeshLibrary.GetTorus("Torus_RemainsRopeTie", 0.012f, 0.004f, 8, 4), Leather(), new Vector3(0.07f, 0.04f, 0f), new Vector3(0f, 90f, 0f), new Vector3(1f, 1f, 3f));
        Put(g, "RopeTail", NatureMeshLibrary.GetTaperedCylinder("Taper_RemainsRopeTail", 0.011f, 0.011f, 0.22f, 6), m.rope, Mid(new Vector3(0.06f, 0.012f, 0.05f), 0.22f, new Vector3(0f, 0f, 90f)), new Vector3(0f, 0f, 90f));
        Put(g, "RopeEnd", NatureMeshLibrary.GetLumpySphere("Lumpy_RemainsRopeEnd", 1, 0.012f, 3), m.rope, new Vector3(0.28f, 0.012f, 0.05f), Vector3.zero);
    }

    private static void MapTube(Transform g, TestMapMaterials m)
    {
        // 가죽 지도통: 몸통 + 쇠 테 둘 + 뚜껑 + 어깨끈 고리 + 반쯤 빠져나온 지도 두루마리
        Put(g, "Tube", NatureMeshLibrary.GetTaperedCylinder("Taper_RemainsMapTube", 0.028f, 0.028f, 0.34f, 10), Leather(), Mid(new Vector3(0f, 0.03f, 0f), 0.34f, new Vector3(0f, 0f, 90f)), new Vector3(0f, 0f, 90f));
        Mesh hoop = ProceduralMeshLibrary.GetTorus("Torus_RemainsMapHoop", 0.03f, 0.004f, 12, 4);
        Put(g, "Hoop", hoop, Metal(), new Vector3(-0.1f, 0.03f, 0f), new Vector3(0f, 90f, 0f));
        Put(g, "Hoop", hoop, Metal(), new Vector3(0.1f, 0.03f, 0f), new Vector3(0f, 90f, 0f));
        Put(g, "Cap", NatureMeshLibrary.GetTaperedCylinder("Taper_RemainsMapTubeCap", 0.032f, 0.032f, 0.03f, 10), Metal(), Mid(new Vector3(0.17f, 0.03f, 0f), 0.03f, new Vector3(0f, 0f, 90f)), new Vector3(0f, 0f, 90f));
        Put(g, "StrapLoop", ProceduralMeshLibrary.GetTorus("Torus_RemainsMapLoop", 0.014f, 0.003f, 8, 4), Leather(), new Vector3(-0.05f, 0.062f, 0f), new Vector3(0f, 0f, 0f));
        Put(g, "Scroll", NatureMeshLibrary.GetTaperedCylinder("Taper_RemainsScroll", 0.02f, 0.02f, 0.14f, 8), Canvas(), Mid(new Vector3(-0.2f, 0.02f, 0.05f), 0.14f, new Vector3(0f, 20f, 90f)), new Vector3(0f, 20f, 90f));
        Put(g, "ScrollRoll", ProceduralMeshLibrary.GetTorus("Torus_RemainsScrollRoll", 0.019f, 0.004f, 10, 4), Cloth(), new Vector3(-0.2f, 0.02f, 0.05f), new Vector3(0f, 20f, 0f));
    }

    private static void Journal(Transform g, TestMapMaterials m)
    {
        // 가죽 일지: 두꺼운 표지 + 책등 띠 셋 + 종이 단면(결) + 여닫이 끈과 쇠 걸쇠 + 모서리 덧댄 쇠 + 박음질
        Put(g, "Cover", ProceduralMeshLibrary.GetRoundedBox("RBox_RemainsJournal", new Vector3(0.1f, 0.026f, 0.14f), 0.008f, 2), Leather(), new Vector3(0f, 0.014f, 0f), Vector3.zero);
        Put(g, "Pages", ProceduralMeshLibrary.GetRoundedBox("RBox_RemainsJournalPages", new Vector3(0.088f, 0.018f, 0.128f), 0.004f, 1), Canvas(), new Vector3(0.004f, 0.016f, 0f), Vector3.zero);
        Mesh rib = ProceduralMeshLibrary.GetRoundedBox("RBox_RemainsJournalRib", new Vector3(0.012f, 0.03f, 0.016f), 0.003f, 1);
        for (int i = 0; i < 3; i++)
        {
            Put(g, "SpineRib", rib, Leather(), new Vector3(-0.05f, 0.014f, -0.045f + i * 0.045f), Vector3.zero);
        }
        Put(g, "Strap", ProceduralMeshLibrary.GetRoundedBox("RBox_RemainsJournalStrap", new Vector3(0.12f, 0.004f, 0.012f), 0.002f, 1), Leather(), new Vector3(0f, 0.029f, 0.03f), new Vector3(0f, 8f, 0f));
        Put(g, "Clasp", ProceduralMeshLibrary.GetRoundedBox("RBox_RemainsJournalClasp", new Vector3(0.016f, 0.008f, 0.018f), 0.003f, 1), Metal(), new Vector3(0.055f, 0.031f, 0.034f), new Vector3(0f, 8f, 0f));
        Mesh corner = ProceduralMeshLibrary.GetRoundedBox("RBox_RemainsJournalCorner", new Vector3(0.018f, 0.005f, 0.018f), 0.003f, 1);
        Put(g, "Corner", corner, Metal(), new Vector3(0.042f, 0.029f, 0.064f), Vector3.zero);
        Put(g, "Corner", corner, Metal(), new Vector3(0.042f, 0.029f, -0.064f), Vector3.zero);
        Stitches(g, new Vector3(0.036f, 0.028f, -0.05f), Vector3.forward, 7, 0.016f, new Vector3(0f, 90f, 0f));
    }

    // 얼음도끼와 곡괭이. 실제 물건을 따른다 (2026-12-13 사용자: "곡괭이같이 생긴 건 뾰족한 부분이 반대야"):
    //  - 곡괭이: 머리가 자루와 직각으로 가운데 구멍(눈)에서 양쪽으로 뻗고, 가운데가 두껍고 끝으로 갈수록 가늘어져 뾰족하다
    //    (밑이 굵은 쪽이 가운데, 뾰족한 쪽이 바깥). 한쪽 뾰족이가 조금 더 길다. 자루 약 90cm, 머리 전체 약 35cm.
    //  - 얼음도끼: 자루 약 60cm, 머리 한쪽은 뾰족한 피크, 반대쪽은 납작한 아즈(괭이 날), 자루 끝에는 뾰족한 스파이크가 있다.
    // 원기둥 메시는 밑이 굵고 위가 가늘다. 그래서 굵은 밑을 머리 가운데에 두고 위(뾰족한 쪽)가 바깥으로 향하게 눕힌다.
    private static void Axe(Transform g, TestMapMaterials m, bool pick)
    {
        float length = pick ? 0.4f : 0.3f;
        Put(g, "Handle", NatureMeshLibrary.GetTaperedCylinder(pick ? "Taper_RemainsPickHandle" : "Taper_RemainsAxeHandle", 0.016f, 0.012f, length, 7), Wood(), Mid(new Vector3(0f, 0.016f, 0f), length, new Vector3(0f, 0f, 90f)), new Vector3(0f, 0f, 90f));
        float hx = length * 0.5f - 0.02f;
        Material metal = Metal();
        if (pick)
        {
            PickHead(g, hx, metal);
        }
        else
        {
            // 피크(뾰족) 한쪽, 아즈(납작한 날) 반대쪽, 자루 끝 스파이크
            Put(g, "Pick", NatureMeshLibrary.GetTaperedCylinder("Taper_RemainsIcePick", 0.02f, 0.003f, 0.1f, 6), metal, new Vector3(hx, 0.016f, 0f), new Vector3(90f, 0f, 0f));
            Put(g, "Adze", ProceduralMeshLibrary.GetRoundedBox("RBox_RemainsIceAdze", new Vector3(0.03f, 0.006f, 0.07f), 0.002f, 1), metal, new Vector3(hx, 0.016f, -0.04f), Vector3.zero);
            Put(g, "Spike", NatureMeshLibrary.GetTaperedCylinder("Taper_RemainsIceSpike", 0.012f, 0.002f, 0.04f, 6), metal, new Vector3(-length * 0.5f, 0.016f, 0f), new Vector3(0f, 0f, 90f));
        }
        // 머리를 자루에 물린 쇠 고리와 쐐기, 손잡이 쪽 가죽 감개
        Put(g, "Collar", ProceduralMeshLibrary.GetTorus("Torus_RemainsAxeCollar", 0.02f, 0.005f, 10, 4), metal, new Vector3(hx, 0.016f, 0f), new Vector3(0f, 90f, 0f));
        Put(g, "Wedge", ProceduralMeshLibrary.GetRoundedBox("RBox_RemainsAxeWedge", new Vector3(0.008f, 0.014f, 0.01f), 0.002f, 1), Wood(), new Vector3(hx + 0.012f, 0.03f, 0f), Vector3.zero);
        Mesh wrap = ProceduralMeshLibrary.GetTorus("Torus_RemainsAxeWrap", 0.017f, 0.004f, 10, 4);
        for (int i = 0; i < 3; i++)
        {
            Put(g, "Wrap", wrap, Leather(), new Vector3(-length * 0.5f + 0.05f + i * 0.012f, 0.016f, 0f), new Vector3(0f, 90f, 0f));
        }
    }

    // 곡괭이 머리: 가운데 눈에서 양쪽으로 뻗는 뾰족이 둘 (사용자: "곡괭이는 머리가 너무 작아" → 멀리서도 읽히게 크게, 실제보다 조금 과장)
    private static void PickHead(Transform g, float hx, Material metal)
    {
        Put(g, "HeadA", NatureMeshLibrary.GetTaperedCylinder("Taper_RemainsPickSpikeA2", 0.03f, 0.004f, 0.15f, 6), metal, new Vector3(hx, 0.016f, 0f), new Vector3(90f, 0f, 0f));
        Put(g, "HeadB", NatureMeshLibrary.GetTaperedCylinder("Taper_RemainsPickSpikeB2", 0.03f, 0.004f, 0.12f, 6), metal, new Vector3(hx, 0.016f, 0f), new Vector3(-90f, 0f, 0f));
        Put(g, "HeadEye", NatureMeshLibrary.GetTaperedCylinder("Taper_RemainsPickEye", 0.034f, 0.03f, 0.05f, 8), metal, Mid(new Vector3(hx, 0.016f, 0f), 0.05f, new Vector3(0f, 0f, 90f)), new Vector3(0f, 0f, 90f));
    }

    // 부러진 곡괭이: 머리에 자루 그루터기만 남고, 부러진 자루 윗동강은 조금 떨어져 있다 (유품이라 멀쩡하지 않다)
    private static void BrokenPickaxe(Transform g, TestMapMaterials m)
    {
        float hx = 0.18f;
        PickHead(g, hx, Metal());
        Put(g, "Stub", NatureMeshLibrary.GetTaperedCylinder("Taper_RemainsPickStub", 0.016f, 0.014f, 0.12f, 7), Wood(), Mid(new Vector3(hx - 0.07f, 0.016f, 0f), 0.12f, new Vector3(0f, 0f, 90f)), new Vector3(0f, 0f, 90f));
        Put(g, "StubSplinter", NatureMeshLibrary.GetTaperedCylinder("Taper_RemainsPickSplinter", 0.012f, 0.001f, 0.04f, 5), Wood(), Mid(new Vector3(hx - 0.14f, 0.018f, 0.004f), 0.04f, new Vector3(0f, 15f, 90f)), new Vector3(0f, 15f, 90f));
        Put(g, "Handle", NatureMeshLibrary.GetTaperedCylinder("Taper_RemainsPickBrokenHandle", 0.014f, 0.012f, 0.24f, 7), Wood(), Mid(new Vector3(-0.12f, 0.014f, 0.16f), 0.24f, new Vector3(0f, 28f, 90f)), new Vector3(0f, 28f, 90f));
        Put(g, "HandleSplinter", NatureMeshLibrary.GetTaperedCylinder("Taper_RemainsPickSplinter", 0.012f, 0.001f, 0.04f, 5), Wood(), Mid(new Vector3(-0.015f, 0.016f, 0.115f), 0.04f, new Vector3(0f, 28f, -90f)), new Vector3(0f, 28f, -90f));
    }

    // 찢어진 망토: 큰 천 둘이 겹쳐 구겨져 있고, 어깨 고정 끈과 쇠 걸쇠가 남아 있다
    private static void Cloak(Transform g, TestMapMaterials m)
    {
        Sheet(g, Cloth(), 0.4f, 0.5f, 81);
        CampPropBuilder.BuildClothSheet(g, "Cloak2", new Vector3(0.05f, 0.012f, -0.04f), Quaternion.Euler(0f, 55f, 0f), 0.3f, 0.34f, 0f, Canvas(), 82);
        Put(g, "Clasp", ProceduralMeshLibrary.GetTorus("Torus_RemainsCloakClasp", 0.018f, 0.004f, 10, 4), Metal(), new Vector3(-0.12f, 0.022f, 0.16f), new Vector3(75f, 0f, 0f));
        Put(g, "Cord", ProceduralMeshLibrary.GetRoundedBox("RBox_RemainsCloakCord", new Vector3(0.01f, 0.006f, 0.16f), 0.002f, 1), Leather(), new Vector3(-0.1f, 0.016f, 0.08f), new Vector3(0f, 20f, 0f));
    }

    private static void Boot(Transform g, TestMapMaterials m)
    {
        // 가죽 장화: 발등 + 밑창 + 굽 + 목 + 접힌 가장자리 + 끈 구멍 쇠고리 + 풀린 끈
        Put(g, "Foot", ProceduralMeshLibrary.GetRoundedBox("RBox_RemainsBootFoot", new Vector3(0.075f, 0.055f, 0.17f), 0.02f, 3), Leather(), new Vector3(0f, 0.03f, 0f), new Vector3(0f, 0f, 74f));
        Put(g, "Sole", ProceduralMeshLibrary.GetRoundedBox("RBox_RemainsBootSole", new Vector3(0.082f, 0.014f, 0.18f), 0.005f, 1), Wood(), new Vector3(-0.02f, 0.03f, 0f), new Vector3(0f, 0f, 74f));
        Put(g, "Shaft", NatureMeshLibrary.GetTaperedCylinder("Taper_RemainsBootShaft", 0.04f, 0.045f, 0.12f, 10), Leather(), Mid(new Vector3(0.04f, 0.035f, 0.09f), 0.12f, new Vector3(0f, 0f, 80f)), new Vector3(0f, 0f, 80f), new Vector3(1f, 1f, 0.8f));
        Put(g, "Cuff", ProceduralMeshLibrary.GetTorus("Torus_RemainsBootCuff", 0.044f, 0.007f, 12, 4), Leather(), new Vector3(0.04f, 0.035f, 0.15f), new Vector3(0f, 80f, 0f));
        Mesh eyelet = ProceduralMeshLibrary.GetTorus("Torus_RemainsBootEyelet", 0.007f, 0.002f, 8, 4);
        for (int i = 0; i < 3; i++)
        {
            Put(g, "Eyelet", eyelet, Metal(), new Vector3(0.06f, 0.05f - i * 0.002f, 0.03f + i * 0.035f), new Vector3(0f, 80f, 0f));
        }
        Put(g, "Lace", ProceduralMeshLibrary.GetRoundedBox("RBox_RemainsBootLace", new Vector3(0.008f, 0.003f, 0.16f), 0.001f, 1), Cloth(), new Vector3(0.06f, 0.012f, 0.12f), new Vector3(0f, 40f, 0f));
    }

    private static void StaffPieces(Transform g, TestMapMaterials m)
    {
        // 부러진 지팡이 두 동강: 쇠 석돌(발끝 쇠붙이)과 가죽 감개, 거칠게 부러진 끝
        Put(g, "StaffA", NatureMeshLibrary.GetTaperedCylinder("Taper_RemainsStaffA", 0.018f, 0.014f, 0.34f, 7), Wood(), Mid(new Vector3(0f, 0.018f, 0f), 0.34f, new Vector3(0f, 0f, 86f)), new Vector3(0f, 0f, 86f));
        Put(g, "Ferrule", NatureMeshLibrary.GetTaperedCylinder("Taper_RemainsFerrule", 0.02f, 0.012f, 0.04f, 7), Metal(), Mid(new Vector3(-0.17f, 0.018f, 0f), 0.04f, new Vector3(0f, 0f, 90f)), new Vector3(0f, 0f, 90f));
        Put(g, "Grip", ProceduralMeshLibrary.GetTorus("Torus_RemainsStaffGrip", 0.019f, 0.004f, 10, 4), Leather(), new Vector3(0.1f, 0.018f, 0f), new Vector3(0f, 90f, 0f));
        Put(g, "StaffB", NatureMeshLibrary.GetTaperedCylinder("Taper_RemainsStaffB", 0.016f, 0.012f, 0.22f, 7), Wood(), Mid(new Vector3(-0.1f, 0.016f, 0.2f), 0.22f, new Vector3(0f, 25f, 80f)), new Vector3(0f, 25f, 80f));
        Put(g, "Splinter", NatureMeshLibrary.GetTaperedCylinder("Taper_RemainsSplinter", 0.008f, 0.001f, 0.05f, 5), Wood(), Mid(new Vector3(0.16f, 0.022f, 0.01f), 0.05f, new Vector3(0f, 20f, 85f)), new Vector3(0f, 20f, 85f));
    }

    private static void TinCup(Transform g, TestMapMaterials m)
    {
        // 양철 컵: 아가리 테두리 + 찌그러진 몸통 + 손잡이 + 리벳
        Put(g, "Cup", NatureMeshLibrary.GetTaperedCylinder("Taper_RemainsCupV", 0.03f, 0.034f, 0.05f, 10), Metal(), Mid(new Vector3(0f, 0.03f, 0f), 0.05f, new Vector3(0f, 0f, 88f)), new Vector3(0f, 0f, 88f));
        Put(g, "Rim", ProceduralMeshLibrary.GetTorus("Torus_RemainsCupRim", 0.034f, 0.003f, 12, 4), Metal(), new Vector3(0.025f, 0.03f, 0f), new Vector3(0f, 90f, 0f));
        Put(g, "Handle", ProceduralMeshLibrary.GetTorus("Torus_RemainsCupHandle", 0.016f, 0.003f, 10, 4), Metal(), new Vector3(0f, 0.052f, 0f), new Vector3(0f, 0f, 0f));
        Put(g, "Rivet", NatureMeshLibrary.GetLumpySphere("Lumpy_RemainsRivet", 1, 0.004f, 3), Metal(), new Vector3(0f, 0.04f, 0.016f), Vector3.zero);
    }

    // 타다 만 횃불 토막: 나무 자루 + 천 감개 + 까맣게 그을린 머리 + 그을음 띠
    private static void TorchStub(Transform g, TestMapMaterials m)
    {
        Put(g, "Shaft", NatureMeshLibrary.GetTaperedCylinder("Taper_RemainsTorch", 0.022f, 0.02f, 0.28f, 8), Wood(), Mid(new Vector3(0f, 0.022f, 0f), 0.28f, new Vector3(0f, 0f, 90f)), new Vector3(0f, 0f, 90f));
        Put(g, "Wrap", NatureMeshLibrary.GetTaperedCylinder("Taper_RemainsTorchWrap", 0.03f, 0.028f, 0.05f, 8), Cloth(), Mid(new Vector3(0.1f, 0.026f, 0f), 0.05f, new Vector3(0f, 0f, 90f)), new Vector3(0f, 0f, 90f));
        Put(g, "Char", NatureMeshLibrary.GetTaperedCylinder("Taper_RemainsTorchChar", 0.03f, 0.026f, 0.07f, 8), m.trapHole, Mid(new Vector3(0.14f, 0.026f, 0f), 0.07f, new Vector3(0f, 0f, 90f)), new Vector3(0f, 0f, 90f));
        Put(g, "Ember", NatureMeshLibrary.GetLumpySphere("Lumpy_RemainsTorchEnd", 1, 0.02f, 4), m.trapHole, new Vector3(0.21f, 0.026f, 0f), new Vector3(0f, 0f, 0f));
        Put(g, "Band", ProceduralMeshLibrary.GetTorus("Torus_RemainsTorchBand", 0.027f, 0.003f, 10, 4), Metal(), new Vector3(0.08f, 0.026f, 0f), new Vector3(0f, 90f, 0f));
    }

    private static void KeyRing(Transform g, TestMapMaterials m)
    {
        // 열쇠 꾸러미: 큰 고리 + 열쇠 셋 (머리 고리, 몸, 이빨 홈)
        Put(g, "Ring", ProceduralMeshLibrary.GetTorus("Torus_RemainsKeyRing", 0.03f, 0.005f, 14, 4), Metal(), new Vector3(0f, 0.008f, 0f), new Vector3(90f, 0f, 0f));
        Mesh key = ProceduralMeshLibrary.GetRoundedBox("RBox_RemainsKey", new Vector3(0.012f, 0.006f, 0.07f), 0.002f, 1);
        Mesh head = ProceduralMeshLibrary.GetTorus("Torus_RemainsKeyHead", 0.011f, 0.003f, 8, 4);
        Mesh teeth = ProceduralMeshLibrary.GetRoundedBox("RBox_RemainsKeyTeeth", new Vector3(0.012f, 0.006f, 0.012f), 0.001f, 1);
        Vector3[] pos = { new Vector3(0f, 0.006f, 0.065f), new Vector3(0.04f, 0.006f, 0.04f), new Vector3(-0.04f, 0.006f, 0.05f) };
        float[] yaw = { 10f, 40f, -30f };
        for (int i = 0; i < 3; i++)
        {
            Put(g, "Key", key, Metal(), pos[i], new Vector3(0f, yaw[i], 0f));
            Quaternion q = Quaternion.Euler(0f, yaw[i], 0f);
            Put(g, "KeyHead", head, Metal(), pos[i] + q * new Vector3(0f, 0f, -0.04f), new Vector3(90f, yaw[i], 0f));
            Put(g, "KeyTeeth", teeth, Metal(), pos[i] + q * new Vector3(0.01f, 0f, 0.03f), new Vector3(0f, yaw[i], 0f));
        }
    }

    private static void OilFlask(Transform g, TestMapMaterials m)
    {
        // 기름병: 가죽 입힌 몸통 + 목 + 코르크 마개 + 쇠 띠 + 말라붙은 기름 자국(어두운 얼룩 판)
        Put(g, "Body", NatureMeshLibrary.GetTaperedCylinder("Taper_RemainsFlask", 0.036f, 0.03f, 0.07f, 10), Leather(), Mid(new Vector3(0f, 0.036f, 0f), 0.07f, new Vector3(0f, 0f, 84f)), new Vector3(0f, 0f, 84f));
        Put(g, "Neck", NatureMeshLibrary.GetTaperedCylinder("Taper_RemainsFlaskNeck", 0.014f, 0.012f, 0.04f, 8), Metal(), Mid(new Vector3(0.05f, 0.037f, 0f), 0.04f, new Vector3(0f, 0f, 84f)), new Vector3(0f, 0f, 84f));
        Put(g, "Cork", NatureMeshLibrary.GetTaperedCylinder("Taper_RemainsFlaskCork", 0.012f, 0.01f, 0.018f, 8), Wood(), Mid(new Vector3(0.09f, 0.04f, 0f), 0.018f, new Vector3(0f, 0f, 84f)), new Vector3(0f, 0f, 84f));
        Put(g, "Band", ProceduralMeshLibrary.GetTorus("Torus_RemainsFlaskBand", 0.034f, 0.003f, 12, 4), Metal(), new Vector3(0.02f, 0.036f, 0f), new Vector3(0f, 90f, 0f));
        Put(g, "Stain", NatureMeshLibrary.GetLumpySphere("Lumpy_RemainsOilStain", 1, 0.1f, 5), m.trapHole, new Vector3(0.08f, 0.0f, 0.03f), new Vector3(0f, 0f, 0f), new Vector3(0.05f, 0.004f, 0.035f));
    }

    // 금 간 등불 (사용자: "랜턴이 랜턴처럼 안 보여, 깨진 걸로 표현해도 돼"): 옆으로 쓰러진 모습.
    // 넓은 바닥판 + 유리가 빠진 살대 우리(하나는 휘고 하나는 빠졌다) + 뚜껑 원뿔 + 떨어져 구부러진 손잡이 고리 + 바닥에 흩어진 유리 조각.
    private static void CrackedLantern(Transform g, TestMapMaterials m)
    {
        float axisY = 0.05f;
        Vector3 along = new Vector3(0f, 0f, 90f);
        Put(g, "BaseFlare", NatureMeshLibrary.GetTaperedCylinder("Taper_RemainsLanternFlare", 0.052f, 0.04f, 0.02f, 12), Metal(), Mid(new Vector3(-0.07f, axisY, 0f), 0.02f, along), along);
        Put(g, "BasePlate", NatureMeshLibrary.GetTaperedCylinder("Taper_RemainsLanternPlate2", 0.056f, 0.056f, 0.01f, 12), Metal(), Mid(new Vector3(-0.088f, axisY, 0f), 0.01f, along), along);
        Put(g, "Cap", NatureMeshLibrary.GetTaperedCylinder("Taper_RemainsLanternCap", 0.048f, 0.014f, 0.05f, 12), Metal(), Mid(new Vector3(0.09f, axisY, 0f), 0.05f, new Vector3(0f, 0f, -90f)), new Vector3(0f, 0f, -90f));
        Put(g, "CapRing", ProceduralMeshLibrary.GetTorus("Torus_RemainsLanternCapRing", 0.05f, 0.004f, 12, 4), Metal(), new Vector3(0.066f, axisY, 0f), new Vector3(0f, 90f, 0f));
        // 살대: 바닥판과 뚜껑을 잇는 네 개 중 하나는 빠지고 하나는 휘었다
        Mesh bar = NatureMeshLibrary.GetTaperedCylinder("Taper_RemainsLanternBar2", 0.004f, 0.004f, 0.16f, 5);
        for (int i = 0; i < 3; i++)
        {
            float a = i * Mathf.PI * 0.5f;
            Vector3 center = new Vector3(0f, axisY + 0.04f * Mathf.Cos(a), 0.04f * Mathf.Sin(a));
            Vector3 euler = along;
            if (i == 2) { euler = new Vector3(0f, 10f, 90f); center.z += 0.01f; } // 휜 살대
            Put(g, "Bar", bar, Metal(), Mid(center, 0.16f, euler), euler);
        }
        // 안쪽 남은 유리 테두리: 깨져서 톱니 모양인 짧은 유리 통
        Put(g, "GlassStump", NatureMeshLibrary.GetTaperedCylinder("Taper_RemainsLanternGlass", 0.036f, 0.034f, 0.035f, 12), Canvas(), Mid(new Vector3(-0.06f, axisY, 0f), 0.035f, along), along, new Vector3(1f, 1f, 1f));
        // 유리 조각: 바닥에 흩어졌다
        Mesh shard = ProceduralMeshLibrary.GetRoundedBox("RBox_RemainsGlassShard", new Vector3(0.026f, 0.003f, 0.016f), 0.001f, 1);
        Put(g, "Shard", shard, Canvas(), new Vector3(0.0f, 0.004f, 0.09f), new Vector3(0f, 25f, 6f));
        Put(g, "Shard", shard, Canvas(), new Vector3(0.05f, 0.004f, -0.09f), new Vector3(0f, -40f, 0f));
        Put(g, "Shard", shard, Canvas(), new Vector3(-0.04f, 0.004f, 0.13f), new Vector3(0f, 70f, -5f));
        // 떨어져 구부러진 손잡이 고리
        Put(g, "Ring", ProceduralMeshLibrary.GetTorus("Torus_RemainsLanternRing", 0.03f, 0.004f, 12, 4), Metal(), new Vector3(0.17f, 0.012f, 0.07f), new Vector3(75f, 25f, 20f));
    }

    // 작은 모종삽(유적 발굴 도구): 나무 손잡이 + 쇠 이음관 + 가운데 능선이 있는 날
    private static void Trowel(Transform g, TestMapMaterials m)
    {
        Put(g, "Handle", NatureMeshLibrary.GetTaperedCylinder("Taper_RemainsTrowelHandle", 0.014f, 0.012f, 0.1f, 8), Wood(), Mid(new Vector3(0f, 0.014f, 0f), 0.1f, new Vector3(0f, 0f, 90f)), new Vector3(0f, 0f, 90f));
        Put(g, "Ferrule", NatureMeshLibrary.GetTaperedCylinder("Taper_RemainsTrowelFerrule", 0.016f, 0.012f, 0.025f, 8), Metal(), Mid(new Vector3(0.1f, 0.014f, 0f), 0.025f, new Vector3(0f, 0f, 90f)), new Vector3(0f, 0f, 90f));
        // 모종삽 날: 손잡이 쪽이 넓고 끝이 뾰족한 잎 모양 (납작한 사각 판이 아니다)
        Put(g, "Blade", NatureMeshLibrary.GetTaperedCylinder("Taper_RemainsTrowelBlade", 0.028f, 0.004f, 0.12f, 6), Metal(), Mid(new Vector3(0.18f, 0.008f, 0f), 0.12f, new Vector3(0f, 0f, -90f)), new Vector3(0f, 0f, -90f), new Vector3(0.18f, 1f, 1f));
        Put(g, "Ridge", ProceduralMeshLibrary.GetRoundedBox("RBox_RemainsTrowelRidge", new Vector3(0.1f, 0.006f, 0.008f), 0.002f, 1), Metal(), new Vector3(0.18f, 0.013f, 0f), Vector3.zero);
    }

    // ------------------------------------------------------------ 도움 함수

    private static Transform CreateGroup(string name, Transform setting, Vector3 localPosition, float yaw)
    {
        // 높이는 나중에 GroundParts가 모양에서 계산해 맞춘다
        return FallenExplorerRemainsBuilder.NewGroup("Remains" + name, setting, localPosition, new Vector3(0f, yaw, 0f));
    }

    private static void Sheet(Transform g, Material cloth, float width, float depth, int seed)
    {
        CampPropBuilder.BuildClothSheet(g, "Cloth", new Vector3(0f, 0.008f, 0f), Quaternion.identity, width, depth, 0f, cloth, seed);
    }

    private static GameObject Put(Transform parent, string name, Mesh mesh, Material material, Vector3 localPosition, Vector3 localEuler, Vector3? scale = null)
    {
        return NatureDecorator.CreateMeshObject(name, parent, mesh, material, localPosition, Quaternion.Euler(localEuler), scale ?? Vector3.one, local: true);
    }

    /// <summary>풀에서 count개를 서로 다르게 뽑는다 (rng가 같으면 같은 결과: 맵 씨앗으로 재현).</summary>
    public static List<RemainsItem> Pick(RegionStyle style, int count, System.Random rng)
    {
        List<RemainsItem> pool = new List<RemainsItem>(PoolFor(style));
        List<RemainsItem> picked = new List<RemainsItem>(count);
        for (int i = 0; i < count && pool.Count > 0; i++)
        {
            int index = rng.Next(pool.Count);
            picked.Add(pool[index]);
            pool.RemoveAt(index);
        }
        return picked;
    }
}
