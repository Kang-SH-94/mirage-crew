// =============================================================================
// HudSpriteBorders.cs
// 역할: 코드로 그리는 HUD·가방 창 그림(HudSprites)마다 "9칸 나누기 경계(픽셀)"를 정해 둔 표.
//       경계가 0이면 늘려 쓰지 않는 그림(아이콘), 0보다 크면 Sliced·Tiled로 늘려 쓰는 판·테두리 그림이다.
// 붙이는 곳: 어디에도 붙이지 않는다. 에디터 그림 만들기 도구(HudSprites)가 읽고, 자동 테스트가 지킨다.
//
// 왜 따로 뺐나 (2026-12-13 테스트 지적: "거래창이랑 인벤토리의 외각마감이 이상해"):
//   가방 창용 그림(큰 둥근 판, 바늘땀, 칸 그늘)의 경계를 그림을 그리는 코드 안에만 적어 두었더니,
//   "경계만 묻기"가 그 줄에 닿기 전에 끝나 경계 0으로 읽혔다. 그래서 64px 둥근 판이 창 크기만큼 통째로 늘어나
//   흐릿한 타원 덩어리가 되고, 바늘땀 그림은 48px 네모가 바둑판처럼 반복됐다.
//   경계를 이 표 한 곳에만 두고 테스트(HudSpriteBordersTests)가 "늘려 쓰는 그림은 경계가 0이 아니다"를 확인한다.
// =============================================================================
public static class HudSpriteBorders
{
    // 그림 이름 (HudSprites의 상수와 같은 글자)
    public const string Panel = "hud_panel";
    public const string PanelFrame = "hud_frame";
    public const string Bar = "hud_bar";
    public const string BagPanel = "bag_panel";
    public const string BagStitch = "bag_stitch";
    public const string BagSlotShade = "bag_slot_shade";

    // 그림 크기와 모서리 (픽셀). 경계 = 모서리 둥글기 (둥근 모서리가 늘어나지 않게)
    public const int PanelRadius = 11;
    public const int BarRadius = 8;
    public const int BagPanelRadius = 24;
    public const int StitchBorder = 16;

    /// <summary>9칸 나누기 경계 (네 변 모두 같은 픽셀 수). 늘려 쓰지 않는 그림은 0.</summary>
    public static int BorderPixels(string name)
    {
        switch (name)
        {
            case Panel:
            case PanelFrame:
            case BagSlotShade:
                return PanelRadius;
            case Bar:
                return BarRadius;
            case BagPanel:
                return BagPanelRadius;
            case BagStitch:
                return StitchBorder;
            default:
                return 0;
        }
    }
}
