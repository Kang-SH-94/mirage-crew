// =============================================================================
// TestMapMaterials.cs  (에디터 전용)
// 역할: 테스트 맵에 쓰는 머티리얼(색)을 한곳에서 만든다. "신기루 파스텔" 저녁 색표.
// 붙이는 곳: 어디에도 붙이지 않는다. 맵 만들기 도구들이 불러 쓴다.
//
// 색 고르는 기준 (CLAUDE.md 11번):
//   - 채도를 낮춘 파스텔. 형광색, 아주 진한 빨강/파랑은 쓰지 않는다 (오래 보면 눈이 피로하다).
//   - 저녁이라 전체적으로 약간 어둡고 따뜻한 쪽(분홍, 살구)으로 기운다.
//   - 이미 만들어진 머티리얼은 다시 만들지 않는다. Inspector에서 손으로 바꾼 색이 그대로 남는다.
//     색표를 코드대로 되돌리고 싶으면 Art/Materials/Map 폴더의 머티리얼을 지우고 다시 만든다.
// =============================================================================
using UnityEngine;

public class TestMapMaterials
{
    private const string Folder = "Assets/_Project/Art/Materials/Map";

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

    public static TestMapMaterials CreateOrLoad()
    {
        Texture2D grain = ProceduralTextureLibrary.GetGrain();
        Texture2D fabric = ProceduralTextureLibrary.GetFabric();

        TestMapMaterials m = new TestMapMaterials
        {
            grass = Lit("M_Map_Grass", "#93AE84", 0.05f, grain),
            path = Lit("M_Map_Path", "#B79F8B", 0.05f, grain),
            cliffRock = Lit("M_Map_CliffRock", "#8F8799", 0.08f, grain),

            boulder = Lit("M_Map_Boulder", "#A29CAD", 0.1f, grain),
            boulderMoss = Lit("M_Map_BoulderMoss", "#8BA585", 0.05f, grain),
            bark = Lit("M_Map_Bark", "#8A6E66", 0.05f, grain),
            leavesSage = Lit("M_Map_LeavesSage", "#9DBB8E", 0.05f, null),
            leavesTeal = Lit("M_Map_LeavesTeal", "#86AFA2", 0.05f, null),
            leavesOlive = Lit("M_Map_LeavesOlive", "#AFB585", 0.05f, null),
            pineNeedles = Lit("M_Map_PineNeedles", "#7E9F8E", 0.05f, null),
            grassTuft = Lit("M_Map_GrassTuft", "#A3BC8C", 0f, null),

            plankLight = Lit("M_Map_PlankLight", "#B59A84", 0.08f, grain),
            plankDark = Lit("M_Map_PlankDark", "#9C8170", 0.08f, grain),
            rope = Lit("M_Map_Rope", "#CDB898", 0.05f, fabric),
            tentCanvas = Lit("M_Map_TentCanvas", "#D9A9A0", 0.05f, fabric),
            tentShadow = Lit("M_Map_TentShadow", "#5E5368", 0f, null),
            crateWood = Lit("M_Map_CrateWood", "#B08E76", 0.08f, grain),
            flagCloth = Lit("M_Map_FlagCloth", "#E3C08F", 0.05f, fabric),
            ember = Lit("M_Map_Ember", "#F2A27E", 0.2f, null),

            // 함정 덮개는 주변 풀·흙과 거의 같은 색. 아주 조금 칙칙해서 "자세히 보면" 알 수 있다.
            trapCover = Lit("M_Map_TrapCover", "#9AA584", 0.03f, grain),
            trapStick = Lit("M_Map_TrapStick", "#9B8576", 0.05f, null),
            trapSpikeWood = Lit("M_Map_TrapSpikeWood", "#B49C82", 0.08f, grain),
            // 낙엽은 풀색보다 조금 노르스름하게. 맨땅 덮개를 "숲 바닥"처럼 보이게 한다.
            trapLeafLitter = Lit("M_Map_TrapLeafLitter", "#B3A27F", 0.03f, null),
            // 줄은 밧줄보다 가늘고 조금 더 매끈해서, 노을빛을 받으면 살짝 반짝인다 (자세히 보면 보이는 단서).
            trapTripwire = Lit("M_Map_TrapTripwire", "#D9CDB8", 0.55f, null),
            trapDart = Lit("M_Map_TrapDart", "#8E7B6B", 0.1f, null),
            trapHole = Lit("M_Map_TrapHole", "#4E4656", 0f, null),
            treasure = Lit("M_Map_Treasure", "#E9C77B", 0.55f, null),
        };

        // 풀잎은 얇은 판이라 뒷면도 그려야 한다. URP Lit의 Render Face(렌더 면): 0 = 양면
        m.grassTuft.SetFloat("_Cull", 0f);

        // 모닥불 불씨는 스스로 빛나게 (Emission)
        m.ember.EnableKeyword("_EMISSION");
        m.ember.SetColor("_EmissionColor", HexColor("#F2A27E") * 1.6f);
        m.ember.globalIlluminationFlags = MaterialGlobalIlluminationFlags.None;

        return m;
    }

    private static Material Lit(string name, string hex, float smoothness, Texture2D baseMap)
    {
        return EditorAssetUtility.CreateOrLoadLitMaterial(Folder, name, HexColor(hex), smoothness, baseMap);
    }

    public static Color HexColor(string hex)
    {
        ColorUtility.TryParseHtmlString(hex, out Color color);
        return color;
    }
}
