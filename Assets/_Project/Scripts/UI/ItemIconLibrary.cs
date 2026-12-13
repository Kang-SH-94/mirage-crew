// =============================================================================
// ItemIconLibrary.cs
// 역할: 가방 창 등에서 쓰는 아이템 그림(64x64)을 코드로 그려서 돌려준다. 종류마다 한 번 그리고 계속 재사용한다.
// 붙이는 곳: 붙이지 않는다. InventoryWindow 같은 화면이 ItemIconLibrary.Get(종류)로 부른다.
//
// 왜 코드로 그리나: 무료 아이콘 팩을 새로 들이면 출처·라이선스(CREDITS.md)와 용량이 늘고, 게임 분위기(바랜 흙빛)와도 어긋난다.
//   64x64 한 장은 16KB 남짓이라 용량 걱정이 없고, 색은 아래 표에서 바로 고칠 수 있다.
// 눈 피로: 채도를 낮춘 흙빛·금빛만 쓴다. 번쩍이는 하이라이트는 넣지 않는다 (CLAUDE.md 11번).
// 성능: 처음 부를 때 종류마다 4096픽셀을 한 번 칠하고 끝이다. 이후는 저장해 둔 그림을 돌려준다.
// =============================================================================
using System.Collections.Generic;
using Unity.Scripting.LifecycleManagement;
using UnityEngine;

[AutoStaticsCleanup]
public static partial class ItemIconLibrary
{
    private const int Size = 64;

    private static readonly Dictionary<ItemKind, Sprite> cache = new Dictionary<ItemKind, Sprite>();

    // 팔레트: 낮은 채도의 바랜 색
    private static readonly Color Outline = new Color(0.10f, 0.08f, 0.07f, 1f);
    private static readonly Color Glass = new Color(0.62f, 0.50f, 0.30f, 1f);
    private static readonly Color Oil = new Color(0.86f, 0.62f, 0.26f, 1f);
    private static readonly Color Cork = new Color(0.55f, 0.40f, 0.28f, 1f);
    private static readonly Color Metal = new Color(0.46f, 0.50f, 0.46f, 1f);
    private static readonly Color Stone = new Color(0.52f, 0.50f, 0.46f, 1f);
    private static readonly Color StoneDark = new Color(0.34f, 0.32f, 0.30f, 1f);
    private static readonly Color Wood = new Color(0.55f, 0.38f, 0.24f, 1f);
    private static readonly Color WoodLight = new Color(0.78f, 0.62f, 0.42f, 1f);
    private static readonly Color Gold = new Color(0.80f, 0.64f, 0.28f, 1f);
    private static readonly Color GoldDark = new Color(0.58f, 0.44f, 0.18f, 1f);
    private static readonly Color Leather = new Color(0.50f, 0.34f, 0.24f, 1f);
    private static readonly Color Gem = new Color(0.34f, 0.62f, 0.60f, 1f);
    private static readonly Color GemLight = new Color(0.58f, 0.80f, 0.76f, 1f);
    private static readonly Color Cloth = new Color(0.88f, 0.84f, 0.74f, 1f);
    private static readonly Color Red = new Color(0.70f, 0.30f, 0.26f, 1f);

    /// <summary>아이템 그림. 모르는 종류는 빈 칸 그림(회색 네모).</summary>
    public static Sprite Get(ItemKind kind)
    {
        if (!cache.TryGetValue(kind, out Sprite sprite))
        {
            sprite = Build(kind);
            cache[kind] = sprite;
        }
        return sprite;
    }

    private static Sprite Build(ItemKind kind)
    {
        Color[] pixels = new Color[Size * Size]; // 처음엔 전부 투명
        switch (kind)
        {
            case ItemKind.LanternOil: DrawOilBottle(pixels); break;
            case ItemKind.OilCan: DrawOilCan(pixels); break;
            case ItemKind.Stone: DrawStone(pixels); break;
            case ItemKind.WoodPiece: DrawWood(pixels); break;
            case ItemKind.OldCoins: DrawCoins(pixels); break;
            case ItemKind.ExplorerPouch: DrawPouch(pixels); break;
            case ItemKind.RoughGem: DrawGem(pixels); break;
            case ItemKind.IdolFragment: DrawIdol(pixels); break;
            case ItemKind.Bandage: DrawBandage(pixels); break;
            case ItemKind.Flare: DrawFlare(pixels); break;
            case ItemKind.ForgedMarker: DrawMarker(pixels); break;
            case ItemKind.TruthPowder: DrawPowder(pixels); break;
            case ItemKind.PickpocketGloves: DrawGloves(pixels); break;
            case ItemKind.RelicMask: DrawRelicMask(pixels); break;
            case ItemKind.RelicStarDisc: DrawRelicDisc(pixels); break;
            default: Box(pixels, 32f, 32f, 20f, 20f, 4f, StoneDark); break;
        }
        Texture2D texture = new Texture2D(Size, Size, TextureFormat.RGBA32, false);
        texture.filterMode = FilterMode.Bilinear;
        texture.wrapMode = TextureWrapMode.Clamp;
        texture.SetPixels(pixels);
        texture.Apply(false, true); // 올린 뒤 CPU 쪽 사본은 버린다 (메모리 절약)
        return Sprite.Create(texture, new Rect(0f, 0f, Size, Size), new Vector2(0.5f, 0.5f), Size);
    }

    // ---------------------------------------------------------------- 종류별 그림

    private static void DrawOilBottle(Color[] p)
    {
        Box(p, 32f, 24f, 15f, 17f, 7f, Outline);           // 몸통 테두리
        Box(p, 32f, 24f, 13f, 15f, 6f, Glass);             // 유리 몸통
        Box(p, 32f, 21f, 11f, 11f, 5f, Oil);               // 안의 기름
        Box(p, 32f, 46f, 6f, 8f, 2f, Outline);             // 목 테두리
        Box(p, 32f, 46f, 4.5f, 6.5f, 2f, Glass);           // 유리 목
        Box(p, 32f, 55f, 6.5f, 4f, 2f, Cork);              // 코르크 마개
        Ellipse(p, 25f, 30f, 2.2f, 6f, new Color(1f, 1f, 1f, 0.28f)); // 부드러운 빛 자국
    }

    private static void DrawOilCan(Color[] p)
    {
        Box(p, 30f, 28f, 19f, 20f, 4f, Outline);           // 통 테두리
        Box(p, 30f, 28f, 17.5f, 18.5f, 3f, Metal);         // 철통
        Box(p, 30f, 28f, 17.5f, 3f, 0f, StoneDark);        // 가운데 홈 띠
        Box(p, 30f, 22f, 9f, 5f, 1.5f, Oil);               // 기름 방울 표시판
        Box(p, 45f, 52f, 4f, 7f, 2f, Outline);            // 주둥이 테두리
        Box(p, 45f, 52f, 2.7f, 5.7f, 1.5f, Metal);         // 주둥이
        Box(p, 24f, 53f, 9f, 3.5f, 2f, Outline);           // 손잡이 테두리
        Box(p, 24f, 53f, 7.5f, 2f, 1f, Metal);             // 손잡이
    }

    private static void DrawStone(Color[] p)
    {
        Ellipse(p, 32f, 28f, 22f, 17f, Outline);
        Ellipse(p, 32f, 28f, 20.5f, 15.5f, Stone);
        Ellipse(p, 38f, 22f, 12f, 8f, StoneDark);          // 아래 그늘
        Ellipse(p, 25f, 34f, 8f, 5f, new Color(0.70f, 0.68f, 0.62f, 1f)); // 윗면
        Box(p, 36f, 30f, 1.2f, 7f, 0f, StoneDark);         // 금
    }

    private static void DrawWood(Color[] p)
    {
        Box(p, 28f, 32f, 22f, 12f, 5f, Outline);            // 통나무 테두리
        Box(p, 28f, 32f, 20.5f, 10.5f, 4f, Wood);           // 몸통 껍질
        Box(p, 28f, 36f, 18f, 1.2f, 0f, new Color(0.38f, 0.26f, 0.16f, 1f)); // 껍질 결
        Box(p, 26f, 27f, 16f, 1.2f, 0f, new Color(0.38f, 0.26f, 0.16f, 1f));
        Ellipse(p, 49f, 32f, 8f, 11.5f, Outline);           // 잘린 단면 테두리
        Ellipse(p, 49f, 32f, 6.8f, 10.2f, WoodLight);       // 단면
        Ellipse(p, 49f, 32f, 4f, 6.5f, Wood);               // 나이테
        Ellipse(p, 49f, 32f, 1.8f, 3f, WoodLight);
    }

    private static void DrawCoins(Color[] p)
    {
        for (int i = 0; i < 3; i++)
        {
            float y = 18f + i * 9f;
            Ellipse(p, 32f, y, 20f, 8.5f, Outline);
            Ellipse(p, 32f, y + 1.5f, 18.5f, 7f, GoldDark);  // 옆면
            Ellipse(p, 32f, y + 3f, 18.5f, 7f, Gold);        // 윗면
        }
        Ellipse(p, 32f, 41f, 9f, 3.4f, GoldDark);            // 맨 위 동전의 새김
        Ellipse(p, 32f, 41f, 5f, 1.8f, Gold);
    }

    private static void DrawPouch(Color[] p)
    {
        Ellipse(p, 32f, 24f, 22f, 19f, Outline);
        Ellipse(p, 32f, 24f, 20.5f, 17.5f, Leather);        // 주머니 배
        Ellipse(p, 24f, 28f, 7f, 8f, new Color(0.62f, 0.44f, 0.32f, 1f)); // 가죽 윤기(은은)
        Box(p, 32f, 41f, 9f, 5f, 2f, Outline);              // 묶은 목
        Box(p, 32f, 41f, 7.5f, 3.5f, 1.5f, Leather);
        Box(p, 32f, 38f, 10f, 1.6f, 0.8f, WoodLight);       // 묶는 끈
        Ellipse(p, 32f, 49f, 4.5f, 3f, Gold);               // 안에서 비치는 금화
    }

    private static void DrawGem(Color[] p)
    {
        // 마름모를 돌려 놓은 네모로 그린다 (각진 결정 기둥 느낌)
        RotatedBox(p, 32f, 30f, 17f, 22f, 0.0f, Outline);
        RotatedBox(p, 32f, 30f, 15.5f, 20.5f, 0.0f, Gem);
        RotatedBox(p, 24f, 34f, 5f, 13f, 0.35f, GemLight);   // 왼쪽 면
        RotatedBox(p, 41f, 24f, 5f, 10f, -0.35f, new Color(0.22f, 0.44f, 0.44f, 1f)); // 오른쪽 아래 그늘면
        Box(p, 32f, 8f, 18f, 3.5f, 1f, new Color(0.40f, 0.36f, 0.32f, 1f)); // 박혀 있던 바위 조각 (받침이 아니라 캐낸 흔적)
    }

    private static void DrawIdol(Color[] p)
    {
        Box(p, 32f, 30f, 17f, 23f, 5f, Outline);
        Box(p, 32f, 30f, 15.5f, 21.5f, 4f, Gold);           // 우상 머리판
        Box(p, 32f, 52f, 11f, 4f, 2f, GoldDark);            // 머리 장식 띠
        Box(p, 25f, 34f, 4f, 3f, 1f, Outline);              // 눈
        Box(p, 39f, 34f, 4f, 3f, 1f, Outline);
        Box(p, 32f, 25f, 2.5f, 5f, 1f, GoldDark);           // 코
        Box(p, 32f, 17f, 7f, 2f, 1f, Outline);              // 입
        RotatedBox(p, 46f, 14f, 9f, 6f, 0.5f, Outline);     // 깨진 모서리
    }

    // 작은 유물: 푸르게 녹슨 청동 가면. 갸름한 얼굴 판 + 눈구멍 + 이마의 뾰족한 관
    private static void DrawRelicMask(Color[] p)
    {
        Box(p, 32f, 28f, 14f, 21f, 7f, Outline);
        Box(p, 32f, 28f, 12.5f, 19.5f, 6f, Gem);            // 얼굴 판 (청록 녹)
        Box(p, 32f, 50f, 3f, 8f, 1f, Outline);              // 이마 관 (가운데)
        Box(p, 32f, 50f, 1.8f, 6.5f, 1f, Gold);
        Box(p, 24f, 46f, 2.5f, 6f, 1f, GoldDark);           // 관 (양옆)
        Box(p, 40f, 46f, 2.5f, 6f, 1f, GoldDark);
        Box(p, 26f, 32f, 4f, 2.5f, 1f, Outline);            // 눈구멍
        Box(p, 38f, 32f, 4f, 2.5f, 1f, Outline);
        Box(p, 32f, 15f, 2f, 5f, 1f, GoldDark);             // 긴 턱
        RotatedBox(p, 42f, 14f, 6f, 4f, 0.5f, Outline);     // 금 간 자국
    }

    // 작은 유물: 속이 뚫린 별자리 천문 고리 (금 테두리 + 가운데 구멍 + 눈금 점)
    private static void DrawRelicDisc(Color[] p)
    {
        Ellipse(p, 32f, 32f, 24f, 24f, Outline);
        Ellipse(p, 32f, 32f, 22.5f, 22.5f, Gold);
        Ellipse(p, 32f, 32f, 14f, 14f, Outline);
        Ellipse(p, 32f, 32f, 12.5f, 12.5f, new Color(0f, 0f, 0f, 0f)); // 가운데 뚫린 곳
        Box(p, 32f, 50f, 1.5f, 3f, 0f, GoldDark);           // 눈금 (위, 아래, 양옆)
        Box(p, 32f, 14f, 1.5f, 3f, 0f, GoldDark);
        Box(p, 14f, 32f, 3f, 1.5f, 0f, GoldDark);
        Box(p, 50f, 32f, 3f, 1.5f, 0f, GoldDark);
        Box(p, 32f, 32f, 1.2f, 20f, 0f, GoldDark);          // 가로지르는 가는 막대
    }

    private static void DrawBandage(Color[] p)
    {
        Box(p, 32f, 30f, 22f, 14f, 6f, Outline);
        Box(p, 32f, 30f, 20.5f, 12.5f, 5f, Cloth);          // 말아 둔 붕대
        Box(p, 32f, 30f, 3.2f, 9f, 0f, Red);                // 붉은 십자 (세로)
        Box(p, 32f, 30f, 9f, 3.2f, 0f, Red);                //            (가로)
        Box(p, 14f, 30f, 1.2f, 12f, 0f, new Color(0.72f, 0.68f, 0.58f, 1f)); // 감긴 줄 자국
        Box(p, 50f, 30f, 1.2f, 12f, 0f, new Color(0.72f, 0.68f, 0.58f, 1f));
    }

    private static void DrawFlare(Color[] p)
    {
        RotatedBox(p, 30f, 26f, 7f, 20f, -0.35f, Outline);   // 신호탄 통 (비스듬히)
        RotatedBox(p, 30f, 26f, 5.6f, 18.6f, -0.35f, Red);
        RotatedBox(p, 30f, 30f, 5.8f, 2.6f, -0.35f, Cloth);  // 띠
        Ellipse(p, 42f, 50f, 7.5f, 9.5f, Outline);           // 타오르는 불꽃
        Ellipse(p, 42f, 50f, 6f, 8f, Oil);
        Ellipse(p, 42f, 48f, 3f, 4.5f, new Color(0.95f, 0.88f, 0.60f, 1f));
    }

    private static void DrawMarker(Color[] p)
    {
        Box(p, 32f, 24f, 3.5f, 22f, 1.5f, Outline);          // 말뚝
        Box(p, 32f, 24f, 2.3f, 20.6f, 1f, Wood);
        Box(p, 29f, 44f, 18f, 8f, 2f, Outline);              // 화살 팻말 몸
        Box(p, 29f, 44f, 16.6f, 6.6f, 1.5f, Cloth);
        RotatedBox(p, 48f, 44f, 7f, 7f, 0.785f, Outline);    // 화살머리
        RotatedBox(p, 48f, 44f, 5.6f, 5.6f, 0.785f, Cloth);
        Box(p, 29f, 44f, 12f, 1.6f, 0.5f, Outline);          // 팻말의 줄
        Box(p, 37f, 22f, 2.2f, 7f, 1f, Red);                 // 말뚝에 묶은 천
    }

    private static void DrawPowder(Color[] p)
    {
        Ellipse(p, 32f, 24f, 20f, 18f, Outline);             // 작은 병
        Ellipse(p, 32f, 24f, 18.4f, 16.4f, Glass);
        Ellipse(p, 32f, 20f, 15f, 11f, new Color(0.78f, 0.80f, 0.86f, 1f)); // 안의 가루 (희끄무레)
        Box(p, 32f, 43f, 6f, 5f, 2f, Outline);               // 목
        Box(p, 32f, 43f, 4.6f, 3.6f, 1.5f, Glass);
        Box(p, 32f, 52f, 6.5f, 4f, 2f, Cork);                // 마개
        Ellipse(p, 32f, 24f, 5f, 5f, new Color(0.34f, 0.62f, 0.60f, 1f)); // 가운데 눈 문양 (진실)
        Ellipse(p, 32f, 24f, 2f, 2f, Outline);
    }

    // 소매치기 장갑: 손가락 끝을 자른 낡은 가죽 장갑 (손바닥이 보이게 세운 모양)
    private static void DrawGloves(Color[] p)
    {
        Color fingerTip = new Color(0.82f, 0.68f, 0.56f, 1f); // 잘린 손가락 끝으로 보이는 맨살
        Box(p, 31f, 26f, 15f, 14f, 6f, Outline);              // 손바닥 테두리
        Box(p, 31f, 26f, 13.5f, 12.5f, 5f, Leather);          // 손바닥
        for (int i = 0; i < 4; i++)                           // 손가락 넷
        {
            float x = 21f + i * 6.6f;
            float top = i == 1 || i == 2 ? 47f : 44f;         // 가운데 두 손가락이 조금 더 길다
            Box(p, x, top - 6f, 3.4f, 8f, 3f, Outline);
            Box(p, x, top - 6f, 2.2f, 7f, 2f, Leather);
            Box(p, x, top + 0.5f, 2.2f, 1.6f, 1f, fingerTip);
        }
        Box(p, 46f, 28f, 7f, 3.6f, 3f, Outline);              // 엄지
        Box(p, 46f, 28f, 6f, 2.4f, 2f, Leather);
        Box(p, 31f, 11f, 15f, 4f, 1.5f, Outline);             // 손목 띠
        Box(p, 31f, 11f, 14f, 3f, 1f, StoneDark);
        Box(p, 25f, 24f, 1f, 6f, 0f, new Color(0.36f, 0.24f, 0.17f, 1f)); // 덧댄 솔기
        Box(p, 36f, 22f, 4f, 3f, 1f, new Color(0.40f, 0.28f, 0.20f, 1f)); // 덧댄 가죽 조각
    }

    // ---------------------------------------------------------------- 그리기 도구 (아주 단순한 도형 채우기)

    // 둥근 네모. 중심 (cx, cy), 반폭 hw, 반높이 hh, 모서리 둥글기 radius. y는 위로 갈수록 커진다.
    private static void Box(Color[] pixels, float cx, float cy, float hw, float hh, float radius, Color color)
    {
        float r = Mathf.Min(radius, Mathf.Min(hw, hh));
        for (int y = 0; y < Size; y++)
        {
            for (int x = 0; x < Size; x++)
            {
                float dx = Mathf.Abs(x + 0.5f - cx) - (hw - r);
                float dy = Mathf.Abs(y + 0.5f - cy) - (hh - r);
                float outside = new Vector2(Mathf.Max(dx, 0f), Mathf.Max(dy, 0f)).magnitude + Mathf.Min(Mathf.Max(dx, dy), 0f) - r;
                Blend(pixels, x, y, color, outside);
            }
        }
    }

    // 타원. 중심 (cx, cy), 가로 반지름 rx, 세로 반지름 ry.
    private static void Ellipse(Color[] pixels, float cx, float cy, float rx, float ry, Color color)
    {
        for (int y = 0; y < Size; y++)
        {
            for (int x = 0; x < Size; x++)
            {
                float nx = (x + 0.5f - cx) / rx;
                float ny = (y + 0.5f - cy) / ry;
                float distance = (Mathf.Sqrt(nx * nx + ny * ny) - 1f) * Mathf.Min(rx, ry); // 대략적인 가장자리 거리 (픽셀)
                Blend(pixels, x, y, color, distance);
            }
        }
    }

    // 돌려 놓은 네모 (angle은 라디안). 결정·깨진 조각용.
    private static void RotatedBox(Color[] pixels, float cx, float cy, float hw, float hh, float angle, Color color)
    {
        float cos = Mathf.Cos(angle);
        float sin = Mathf.Sin(angle);
        for (int y = 0; y < Size; y++)
        {
            for (int x = 0; x < Size; x++)
            {
                float px = x + 0.5f - cx;
                float py = y + 0.5f - cy;
                float lx = px * cos + py * sin;
                float ly = -px * sin + py * cos;
                float dx = Mathf.Abs(lx) - hw;
                float dy = Mathf.Abs(ly) - hh;
                float distance = new Vector2(Mathf.Max(dx, 0f), Mathf.Max(dy, 0f)).magnitude + Mathf.Min(Mathf.Max(dx, dy), 0f);
                Blend(pixels, x, y, color, distance);
            }
        }
    }

    // 가장자리 거리(음수 = 안쪽)에 따라 1픽셀 폭으로 부드럽게 섞는다 (계단 없이 매끈하게)
    private static void Blend(Color[] pixels, int x, int y, Color color, float distance)
    {
        float coverage = Mathf.Clamp01(0.5f - distance) * color.a;
        if (coverage <= 0f)
        {
            return;
        }
        int index = y * Size + x;
        Color below = pixels[index];
        float outAlpha = coverage + below.a * (1f - coverage);
        Color mixed = (color * coverage + below * below.a * (1f - coverage)) / Mathf.Max(outAlpha, 0.0001f);
        mixed.a = outAlpha;
        pixels[index] = mixed;
    }
}
