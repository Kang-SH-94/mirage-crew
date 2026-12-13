// =============================================================================
// TestMapMaterials.cs  (에디터 전용)
// 역할: 테스트 맵에 쓰는 머티리얼을 지역 분위기(RegionStyle)마다 한 벌씩 만든다.
//       A 황혼 협곡(Canyon), B 안개 고원(Highland), C 노을 산악(Alpine). 시안: art-mock/explore-*.png
//       D 어두운 동굴(Cave), E 지하 던전(Dungeon), F 숲속 유적(Ruins). 시안: art-mock/region-*.png
//       G 소금 사막(SaltFlats), H 포자 버섯 늪(SporeBog), I 버려진 노천 광산(Mine). 시안: art-mock/theme-*.png
// 붙이는 곳: 어디에도 붙이지 않는다. 맵 만들기 도구들이 불러 쓴다.
//
// 한 벌의 "칸"(grass, path, cliffRock ...)은 세 지역이 모두 같다. 맵은 C(노을 산악) 벌로 만들고,
// 게임 중 F6을 누르면 RegionLookSwitcher가 같은 칸의 다른 지역 머티리얼로 바꿔 끼운다 (AllSlots 순서 기준).
//
// 색 고르는 기준 (CLAUDE.md 11번):
//   - 땅·바위·나무·천은 사진 질감(CC0, Art/Textures/Regions)에 색을 곱해 지역 느낌을 낸다.
//   - 채도는 낮게. 형광색, 아주 진한 빨강/파랑은 쓰지 않는다 (오래 보면 눈이 피로하다).
//   - 이미 만들어진 머티리얼은 다시 만들지 않는다. 색을 코드대로 되돌리려면 Art/Materials/Map/<지역> 폴더를 지운다.
//     (예전 파스텔 머티리얼이 쓰이지 않도록 폴더를 지역별로 새로 나눴다)
// =============================================================================
using UnityEditor;
using UnityEngine;

/// <summary>
/// 지역 분위기 종류. 맵(지역)마다 배경이 달라진다.
/// 바깥 지역: Canyon(A 황혼 협곡), Highland(B 안개 고원), Alpine(C 노을 산악)
/// 어둡거나 막힌 지역: Cave(D 어두운 동굴), Dungeon(E 지하 던전), Ruins(F 숲속 유적)
/// 새 테마(2026-12): SaltFlats(G 소금 사막·신기루 호수), SporeBog(H 포자 버섯 늪), Mine(I 버려진 노천 광산)
/// 순서를 바꾸면 이미 저장된 씬의 번호가 어긋나므로, 새 지역은 항상 맨 뒤에 붙인다.
/// </summary>
public enum RegionStyle { Canyon, Highland, Alpine, Cave, Dungeon, Ruins, SaltFlats, SporeBog, Mine }

public class TestMapMaterials
{
    private const string RootFolder = "Assets/_Project/Art/Materials/Map";

    // 땅
    public Material grass;
    public Material path;
    public Material cliffRock;

    // 자연물
    public Material boulder;
    public Material boulderMoss;
    public Material bark;
    public Material leavesSage;
    public Material leavesTeal;
    public Material leavesOlive;
    public Material pineNeedles;
    public Material grassTuft;

    // 사람이 만든 것 (다리, 캠프)
    public Material plankLight;
    public Material plankDark;
    public Material rope;
    public Material tentCanvas;
    public Material tentShadow;
    public Material crateWood;
    public Material flagCloth;
    public Material ember;

    // 놀이 요소
    public Material trapCover;
    public Material trapStick;
    public Material trapSpikeWood;   // 깎은 나무 가시
    public Material trapLeafLitter;  // 덮개 위 마른 낙엽
    public Material trapTripwire;    // 통나무 함정의 가는 줄 (살짝 반짝이는 단서)
    public Material trapDart;        // 독침 대
    public Material trapHole;        // 바위 구멍 속 어둠
    public Material treasure;

    /// <summary>기본 지역(C 노을 산악) 머티리얼. 맵은 이 벌로 만든다.</summary>
    public static TestMapMaterials CreateOrLoad()
    {
        return CreateOrLoad(RegionStyle.Alpine);
    }

    /// <summary>
    /// 모든 칸을 정해진 순서로 돌려준다. 세 지역이 같은 순서라서, 같은 번호끼리 바꿔 끼우면 지역 분위기가 바뀐다.
    /// 칸을 새로 만들면 여기에도 꼭 더한다 (빠지면 F6을 눌러도 그 물체 색이 안 바뀐다).
    /// </summary>
    public Material[] AllSlots()
    {
        return new[]
        {
            grass, path, cliffRock,
            boulder, boulderMoss, bark, leavesSage, leavesTeal, leavesOlive, pineNeedles, grassTuft,
            plankLight, plankDark, rope, tentCanvas, tentShadow, crateWood, flagCloth, ember,
            trapCover, trapStick, trapSpikeWood, trapLeafLitter, trapTripwire, trapDart, trapHole, treasure,
        };
    }

    public static TestMapMaterials CreateOrLoad(RegionStyle region)
    {
        string folder = RootFolder + "/" + region;
        RegionPalette c = RegionPalette.For(region);

        TestMapMaterials m = new TestMapMaterials
        {
            // 땅: UV가 4m에 1이라 tiling 1 = 4m마다 반복. 길은 조금 더 잘게.
            grass = Photo(folder, "M_Map_Grass", c.groundSet, c.groundTint, 0.05f, 1f, 1f),
            path = Photo(folder, "M_Map_Path", c.pathSet, c.pathTint, 0.08f, 1.4f, 1f),
            cliffRock = Photo(folder, "M_Map_CliffRock", c.cliffSet, c.cliffTint, 0.1f, 0.6f, 1.3f),

            boulder = Photo(folder, "M_Map_Boulder", c.boulderSet, c.boulderTint, 0.12f, 1f, 1.3f),
            boulderMoss = Photo(folder, "M_Map_BoulderMoss", c.mossRockSet, c.mossRockTint, 0.06f, 1f, 1.2f),
            bark = Photo(folder, "M_Map_Bark", "pine-bark", c.barkTint, 0.05f, 1.5f, 1.2f),
            leavesSage = Plain(folder, "M_Map_LeavesSage", c.leavesA, 0.05f),
            leavesTeal = Plain(folder, "M_Map_LeavesTeal", c.leavesB, 0.05f),
            leavesOlive = Plain(folder, "M_Map_LeavesOlive", c.leavesC, 0.05f),
            pineNeedles = Plain(folder, "M_Map_PineNeedles", c.pine, 0.05f),
            grassTuft = Plain(folder, "M_Map_GrassTuft", c.grassBlade, 0f),

            plankLight = Photo(folder, "M_Map_PlankLight", "weathered-wood", Hex("#D8CCC0"), 0.08f, 1f, 1f),
            plankDark = Photo(folder, "M_Map_PlankDark", "weathered-wood", Hex("#A89A8E"), 0.08f, 1f, 1f),
            rope = Photo(folder, "M_Map_Rope", "rope", Hex("#E2D4B8"), 0.05f, 2f, 1f),
            tentCanvas = Photo(folder, "M_Map_TentCanvas", "canvas", c.canvas, 0.05f, 2f, 1f),
            tentShadow = Plain(folder, "M_Map_TentShadow", c.deepShadow, 0f),
            crateWood = Photo(folder, "M_Map_CrateWood", "weathered-wood", Hex("#C2AE98"), 0.08f, 1f, 1f),
            flagCloth = Photo(folder, "M_Map_FlagCloth", "canvas", c.flag, 0.05f, 2f, 1f),
            ember = Plain(folder, "M_Map_Ember", Hex("#E08A5E"), 0.2f),

            // 함정 덮개는 주변 땅과 같은 사진, 색만 아주 조금 칙칙하게: "자세히 보면" 알 수 있는 단서.
            trapCover = Photo(folder, "M_Map_TrapCover", c.groundSet, c.groundTint * new Color(0.9f, 0.9f, 0.88f, 1f), 0.03f, 1f, 1f),
            trapStick = Photo(folder, "M_Map_TrapStick", "weathered-wood", Hex("#9C8A7A"), 0.05f, 1f, 1f),
            trapSpikeWood = Photo(folder, "M_Map_TrapSpikeWood", "weathered-wood", Hex("#C7B49C"), 0.08f, 1f, 1f),
            trapLeafLitter = Photo(folder, "M_Map_TrapLeafLitter", c.litterSet, c.litterTint, 0.03f, 1f, 1f),
            // 줄은 마른 흙색의 가는 끈. 밝고 매끈하던 예전 줄은 멀리서도 보였다 (테스트 지적).
            // 이름을 바꾼 이유: 같은 이름의 머티리얼이 이미 있으면 다시 만들지 않아 예전 밝은 색이 남는다.
            trapTripwire = Plain(folder, "M_Map_TrapTripwireDark", Hex("#5C4A3A"), 0.15f),
            trapDart = Plain(folder, "M_Map_TrapDart", Hex("#5E5046"), 0.1f),
            trapHole = Plain(folder, "M_Map_TrapHole", c.deepShadow, 0f),
            // 보물은 낡은 금빛: 사진 없이 금속처럼 (번쩍이지 않게 광택 중간)
            treasure = Plain(folder, "M_Map_Treasure", Hex("#C9A659"), 0.6f),
        };

        // 땅 잔무늬: 가까이서 땅이 밋밋하지 않게. 함정 덮개도 같은 무늬를 써서 땅과 이어져 보이게 한다.
        ApplyGroundDetail(m.grass, DetailScaleFor(region, 1f));
        ApplyGroundDetail(m.path, DetailScaleFor(region, 0.8f));
        ApplyGroundDetail(m.trapCover, DetailScaleFor(region, 1f));

        // 풀잎은 얇은 판이라 뒷면도 그려야 한다. URP Lit의 Render Face(렌더 면): 0 = 양면
        m.grassTuft.SetFloat("_Cull", 0f);
        // 잎·솔잎 덩어리도 양면: 나무 밑에서 올려다보거나 머리가 잎 속에 들어가도 잎이 사라지지 않게
        // (한쪽 면만 그리면 잎 안쪽에서는 하늘이 그대로 보였다 → 테스트 지적)
        m.leavesSage.SetFloat("_Cull", 0f);
        m.leavesTeal.SetFloat("_Cull", 0f);
        m.leavesOlive.SetFloat("_Cull", 0f);
        m.pineNeedles.SetFloat("_Cull", 0f);

        // 모닥불 불씨는 스스로 빛나게 (Emission)
        m.ember.EnableKeyword("_EMISSION");
        m.ember.SetColor("_EmissionColor", Hex("#E08A5E") * 1.6f);
        m.ember.globalIlluminationFlags = MaterialGlobalIlluminationFlags.None;

        // 보물은 금속 (Metallic). 사진 대신 색만 쓴다.
        m.treasure.SetFloat("_Metallic", 0.7f);

        return m;
    }

    // 땅 4m에 사진이 한 번 반복되니, 잔무늬는 한 칸을 12번 잘게 반복해 약 33cm마다 반복되게 한다.
    // 가까이서 알갱이·금이 보이고, 멀리서는 밉맵이 평균 회색으로 지워 줘서 반복 무늬가 안 보인다.
    private const float GroundDetailTiling = 12f;

    // 지역별 세기: 소금 평원과 던전 돌바닥은 원래 매끈한 바닥이라 잔무늬를 약하게 (눈 피로·분위기)
    private static float DetailScaleFor(RegionStyle region, float baseScale)
    {
        switch (region)
        {
            case RegionStyle.SaltFlats:
            case RegionStyle.Dungeon:
                return baseScale * 0.6f;
            default:
                return baseScale;
        }
    }

    /// <summary>
    /// 머티리얼에 땅 잔무늬(Detail Albedo)를 건다. 이미 만들어 둔 머티리얼에도 매번 걸어서(바뀐 값만 저장),
    /// 예전 맵으로 만든 머티리얼도 새 무늬가 반영된다.
    /// </summary>
    private static void ApplyGroundDetail(Material material, float scale)
    {
        if (material == null)
        {
            return;
        }
        Texture2D detail = ProceduralTextureLibrary.GetGroundDetail();
        bool changed = material.GetTexture("_DetailAlbedoMap") != detail
                       || !Mathf.Approximately(material.GetFloat("_DetailAlbedoMapScale"), scale);
        if (!changed)
        {
            return;
        }
        material.SetTexture("_DetailAlbedoMap", detail);
        material.SetTextureScale("_DetailAlbedoMap", new Vector2(GroundDetailTiling, GroundDetailTiling));
        material.SetFloat("_DetailAlbedoMapScale", scale);
        material.EnableKeyword("_DETAIL_MULX2"); // 디테일 맵을 쓰겠다고 셰이더에 알려야 반영된다
        EditorUtility.SetDirty(material);
        AssetDatabase.SaveAssetIfDirty(material);
    }

    private static Material Photo(string folder, string name, string textureSet, Color tint, float smoothness, float tiling, float normalStrength)
    {
        return EditorAssetUtility.CreateOrLoadPhotoMaterial(folder, name, textureSet, tint, smoothness, tiling, normalStrength);
    }

    private static Material Plain(string folder, string name, Color color, float smoothness)
    {
        return EditorAssetUtility.CreateOrLoadLitMaterial(folder, name, color, smoothness, null);
    }

    public static Color HexColor(string hex)
    {
        ColorUtility.TryParseHtmlString(hex, out Color color);
        return color;
    }

    private static Color Hex(string hex)
    {
        return HexColor(hex);
    }

    // ------------------------------------------------------------------ 지역별 색표

    /// <summary>
    /// 지역 하나의 사진 질감 이름과 색. 사진 색에 곱해지므로 흰색(#FFFFFF)에 가까울수록 사진 그대로다.
    /// </summary>
    private struct RegionPalette
    {
        public string groundSet, pathSet, cliffSet, boulderSet, mossRockSet, litterSet;
        public Color groundTint, pathTint, cliffTint, boulderTint, mossRockTint, litterTint, barkTint;
        public Color leavesA, leavesB, leavesC, pine, grassBlade, canvas, flag, deepShadow;

        public static RegionPalette For(RegionStyle region)
        {
            switch (region)
            {
                case RegionStyle.Cave:
                    // D 어두운 동굴: 젖은 검은 바위 벽, 자갈 바닥. 풀은 천장 틈 빛이 닿는 곳에만 (이끼빛).
                    // 함정 덮개 위 "풀" 칸은 동굴에선 마른 뿌리·지푸라기 색으로 둔다 (동굴에 초록 풀이 나면 어색하다).
                    return new RegionPalette
                    {
                        groundSet = "cave-floor", groundTint = Hex("#B8B0A8"),
                        pathSet = "cave-floor", pathTint = Hex("#CCC4BA"),
                        cliffSet = "cave-rock-wall", cliffTint = Hex("#A8A6AC"),
                        boulderSet = "dark-wet-rock", boulderTint = Hex("#B0A8A4"),
                        mossRockSet = "dark-wet-rock", mossRockTint = Hex("#9AA096"),
                        litterSet = "cave-floor", litterTint = Hex("#A8A098"),
                        barkTint = Hex("#9C9088"),
                        leavesA = Hex("#4A5640"), leavesB = Hex("#3E4C44"), leavesC = Hex("#545A40"),
                        pine = Hex("#2A3428"), grassBlade = Hex("#7A6E58"),
                        canvas = Hex("#B8A68C"), flag = Hex("#8E3E2E"), deepShadow = Hex("#0E0E12"),
                    };
                case RegionStyle.Dungeon:
                    // E 지하 던전: 오래된 붉은 갈색 벽돌, 둥근 돌 바닥. 바닥 "풀" 칸은 흩어진 지푸라기 색.
                    return new RegionPalette
                    {
                        groundSet = "dungeon-floor", groundTint = Hex("#C4BAB0"),
                        pathSet = "dungeon-floor", pathTint = Hex("#D0C6BA"),
                        cliffSet = "dungeon-brick", cliffTint = Hex("#C8B8AC"),
                        boulderSet = "dungeon-brick", boulderTint = Hex("#B4A498"),
                        mossRockSet = "dark-wet-rock", mossRockTint = Hex("#A49C94"),
                        litterSet = "dungeon-floor", litterTint = Hex("#B0A69A"),
                        barkTint = Hex("#A89482"),
                        leavesA = Hex("#4A5640"), leavesB = Hex("#3E4C44"), leavesC = Hex("#545A40"),
                        pine = Hex("#2A3428"), grassBlade = Hex("#A08C5E"),
                        canvas = Hex("#B8A68C"), flag = Hex("#7E3A2C"), deepShadow = Hex("#100C0C"),
                    };
                case RegionStyle.Ruins:
                    // F 숲속 유적: 이끼 낀 돌벽과 깔린 돌, 밝은 사암 기둥. 둘레는 노을 산악과 같은 숲.
                    return new RegionPalette
                    {
                        groundSet = "forest-ground", groundTint = Hex("#D0CCB4"),
                        pathSet = "ruin-mossy-floor", pathTint = Hex("#CCC8B8"),
                        cliffSet = "ruin-mossy-wall", cliffTint = Hex("#C4C0B0"),
                        boulderSet = "ruin-sandstone-block", boulderTint = Hex("#D4C8B4"),
                        mossRockSet = "mossy-rock", mossRockTint = Hex("#D0CCBC"),
                        litterSet = "pine-needle-floor", litterTint = Hex("#E0D0BC"),
                        barkTint = Hex("#C8BCB4"),
                        leavesA = Hex("#4E5A3A"), leavesB = Hex("#3E5046"), leavesC = Hex("#66643E"),
                        pine = Hex("#2E3E30"), grassBlade = Hex("#7A7A48"),
                        canvas = Hex("#C8B494"), flag = Hex("#8E3E2E"), deepShadow = Hex("#24202A"),
                    };
                case RegionStyle.SaltFlats:
                    // G 소금 사막: 말라붙은 소금 호수. 소금은 새하얗게 두면 눈이 부시다 → 따뜻한 회백색으로 누른다 (CLAUDE.md 11번).
                    // 바위섬은 어두운 갈색 바위, 나무 대신 바랜 덤불. 길은 수레가 다져 조금 어두운 소금.
                    return new RegionPalette
                    {
                        groundSet = "salt-crust", groundTint = Hex("#F0ECE8"),
                        pathSet = "salt-crust", pathTint = Hex("#E2DAD0"),
                        cliffSet = "granite", cliffTint = Hex("#8C7E78"),
                        boulderSet = "granite", boulderTint = Hex("#9A8E88"),
                        mossRockSet = "orange-boulder", mossRockTint = Hex("#A89488"),
                        litterSet = "salt-crust", litterTint = Hex("#DAD2C8"),
                        barkTint = Hex("#B8ACA4"), // 볕에 하얗게 바랜 나무
                        leavesA = Hex("#7A7E66"), leavesB = Hex("#6C7468"), leavesC = Hex("#868066"),
                        pine = Hex("#4A5040"), grassBlade = Hex("#A89C78"),
                        canvas = Hex("#D8C8B0"), flag = Hex("#8E4A3E"), deepShadow = Hex("#2A2428"),
                    };
                case RegionStyle.SporeBog:
                    // H 포자 버섯 늪: 젖은 이끼, 진흙, 어두운 물. 채도 낮은 녹회색. 버섯 색은 WideSporeBogRegionBuilder가 따로 만든다.
                    return new RegionPalette
                    {
                        groundSet = "moss", groundTint = Hex("#A8B094"),
                        pathSet = "wet-soil", pathTint = Hex("#B8ACA0"),
                        cliffSet = "mossy-rock", cliffTint = Hex("#A8AC9C"),
                        boulderSet = "mossy-rock", boulderTint = Hex("#B0B4A8"),
                        mossRockSet = "mossy-rock", mossRockTint = Hex("#A8AE9E"),
                        litterSet = "forest-ground", litterTint = Hex("#B4AC98"),
                        barkTint = Hex("#8C8478"), // 물을 먹은 어두운 나무
                        leavesA = Hex("#4A5438"), leavesB = Hex("#3C4A40"), leavesC = Hex("#565638"),
                        pine = Hex("#2A3428"), grassBlade = Hex("#6A6A44"),
                        canvas = Hex("#A8A08C"), flag = Hex("#7A4E5E"), deepShadow = Hex("#1A1C1E"),
                    };
                case RegionStyle.Mine:
                    // I 버려진 노천 광산: 황토빛 채석 벽, 자갈 운반로, 먼지. 녹슨 철(레일)은 WideMineRegionBuilder가 따로 만든다.
                    return new RegionPalette
                    {
                        groundSet = "dry-dirt-rocks", groundTint = Hex("#B4AEA8"), // 흙 질감이 주황이 강해서 회색 쪽으로 눌렀다 (푸른 저녁 빛과 맞게)
                        pathSet = "gravel-path", pathTint = Hex("#C8BAA8"),
                        cliffSet = "granite", cliffTint = Hex("#C0A898"),
                        boulderSet = "granite", boulderTint = Hex("#BCA898"),
                        mossRockSet = "damp-rocky-ground", mossRockTint = Hex("#B0A498"),
                        litterSet = "dry-dirt-rocks", litterTint = Hex("#C0AC98"),
                        barkTint = Hex("#B4A498"),
                        leavesA = Hex("#5E6040"), leavesB = Hex("#545A40"), leavesC = Hex("#6E6442"),
                        pine = Hex("#3A4632"), grassBlade = Hex("#9A8A5C"),
                        canvas = Hex("#C8B496"), flag = Hex("#8E4434"), deepShadow = Hex("#221C1C"),
                    };
                case RegionStyle.Canyon:
                    // A 황혼 협곡: 붉은 사암 지층, 마른 풀, 바랜 흙. 나무는 메마른 올리브.
                    return new RegionPalette
                    {
                        groundSet = "dry-grass", groundTint = Hex("#D9BFA2"),
                        pathSet = "dry-dirt-rocks", pathTint = Hex("#E6CDB4"),
                        cliffSet = "red-sandstone-cliff", cliffTint = Hex("#E8C8B4"),
                        boulderSet = "orange-boulder", boulderTint = Hex("#D9B29C"),
                        mossRockSet = "orange-boulder", mossRockTint = Hex("#BFA090"),
                        litterSet = "red-cracked-ground", litterTint = Hex("#E0C8B0"),
                        barkTint = Hex("#C8B8AC"), // 햇볕에 바랜 회갈색
                        leavesA = Hex("#6E6A42"), leavesB = Hex("#5E5E3E"), leavesC = Hex("#7E6E44"),
                        pine = Hex("#3E4A32"), grassBlade = Hex("#A68E5A"),
                        canvas = Hex("#D8C0A0"), flag = Hex("#9E4A34"), deepShadow = Hex("#2E2220"),
                    };
                case RegionStyle.Highland:
                    // B 안개 고원: 이끼 덮인 어두운 바위, 젖은 흙, 차갑고 짙은 초록.
                    return new RegionPalette
                    {
                        groundSet = "moss", groundTint = Hex("#B8C0A8"),
                        pathSet = "wet-soil", pathTint = Hex("#D0C8BC"),
                        cliffSet = "lichen-rock", cliffTint = Hex("#B4B8BC"),
                        boulderSet = "lichen-rock", boulderTint = Hex("#C0C4C4"),
                        mossRockSet = "mossy-rock", mossRockTint = Hex("#C8CCC0"),
                        litterSet = "damp-rocky-ground", litterTint = Hex("#C4C0B4"),
                        barkTint = Hex("#A8A49C"),
                        leavesA = Hex("#3A4A34"), leavesB = Hex("#2E423C"), leavesC = Hex("#46503A"),
                        pine = Hex("#26342A"), grassBlade = Hex("#5C6E48"),
                        canvas = Hex("#A8AC9C"), flag = Hex("#8A6A2E"), deepShadow = Hex("#1C2024"),
                    };
                default:
                    // C 노을 산악: 회색 화강암에 이끼, 솔잎 바닥, 자갈길. 따뜻한 해와 푸른 그림자.
                    return new RegionPalette
                    {
                        groundSet = "forest-ground", groundTint = Hex("#D4D0B8"),
                        pathSet = "gravel-path", pathTint = Hex("#E0D4C4"),
                        cliffSet = "granite", cliffTint = Hex("#B4B0B4"), // 주황빛 화강암을 회색 쪽으로
                        boulderSet = "granite", boulderTint = Hex("#BEB8B8"),
                        mossRockSet = "mossy-rock", mossRockTint = Hex("#D0CCBC"),
                        litterSet = "pine-needle-floor", litterTint = Hex("#E0D0BC"),
                        barkTint = Hex("#C8BCB4"),
                        leavesA = Hex("#4E5A3A"), leavesB = Hex("#3E5046"), leavesC = Hex("#66643E"),
                        pine = Hex("#2E3E30"), grassBlade = Hex("#7A7A48"),
                        canvas = Hex("#C8B494"), flag = Hex("#8E3E2E"), deepShadow = Hex("#24202A"),
                    };
            }
        }
    }
}
