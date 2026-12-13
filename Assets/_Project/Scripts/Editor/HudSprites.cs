// =============================================================================
// HudSprites.cs  (에디터 전용)
// 역할: 화면(HUD)에 쓰는 작은 그림들(둥근 틀, 하트, 금화, 깃발, 불꽃, 물방울, 돌, 나무, 보물)을
//       코드로 그려서 PNG 파일로 저장하고, 불러 준다. 그림 파일을 따로 받아 오지 않아도 되고, 저작권 걱정도 없다.
// 사용법: HudSprites.Get(HudSprites.Heart) 처럼 부른다. 파일이 없으면 이때 한 번 만든다.
//
// 용량: 그림은 64x64 이하라서 파일 하나가 1~3KB 정도다 (CLAUDE.md 1번 용량). 밉맵과 압축은 끈다 (작은 UI 그림은 압축하면 번진다).
// 눈 피로: 색은 채도를 낮춘 따뜻한 색만 쓴다 (CLAUDE.md 11번).
// =============================================================================
using System;
using System.IO;
using UnityEditor;
using UnityEngine;

public static class HudSprites
{
    // 그림 이름 (오타를 한곳에서만 고치도록 상수로 둔다)
    public const string Panel = HudSpriteBorders.Panel;        // 둥근 모서리 판 (흰색, Image.color로 물들인다)
    public const string PanelFrame = HudSpriteBorders.PanelFrame;   // 둥근 모서리 테두리 선
    public const string Bar = HudSpriteBorders.Bar;            // 양 끝이 둥근 막대
    public const string Heart = "hud_heart";
    public const string Coin = "hud_coin";
    public const string Flag = "hud_flag";
    public const string Flame = "hud_flame";
    public const string Drop = "hud_drop";
    public const string Stone = "hud_stone";
    public const string Wood = "hud_wood";
    public const string Gem = "hud_gem";
    public const string MouseLeft = "hud_mouse_left"; // 마우스 (왼쪽 버튼이 밝다) = "클릭"
    public const string ArcNear = "hud_arc_near";     // 돌 던지기 안내: 낮고 짧은 점선 호 + 떨어지는 점
    public const string ArcFar = "hud_arc_far";       // 멀리 던지기 안내: 높고 긴 점선 호 (짧은 던지기와 한눈에 다르게)
    public const string Ring = "hud_ring";            // 길게 누르기 고리 (Image Filled 원형으로 채운다)

    // 가방 창(배낭을 연 모습)에 쓰는 그림 (BagWindowBuilder)
    public const string BagPanel = HudSpriteBorders.BagPanel;       // 크게 둥근 판 (덮개·몸통·쪽지)
    public const string BagStitch = HudSpriteBorders.BagStitch;     // 바늘땀 점선 테두리 (Tiled로 늘려도 점선 간격이 그대로)
    public const string BagSlotShade = HudSpriteBorders.BagSlotShade; // 주머니 칸 안쪽 위가 어두운 그늘 (오목해 보이게)
    public const string BagWeave = "bag_weave";       // 천 올 무늬 (아주 옅게 깔아 천 질감을 낸다)
    public const string BagBuckle = "bag_buckle";     // 끈 버클
    public const string BagLantern = "bag_lantern";   // 손 칸의 랜턴 그림
    public const string BagFootShadow = "bag_foot_shadow"; // 대원 미리보기 발밑 그림자 (땅에 선 느낌)

    // 코드로 그리는 결과물이라 git에 올리지 않는 Textures/Generated 아래에 둔다 (.gitignore).
    // 예전 Art/UI/Hud는 .gitignore에 없어 Build 뒤 GitHub Desktop 변경 목록에 그림 파일이 떴다 (2026-12-13 테스트).
    private const string Folder = "Assets/_Project/Art/Textures/Generated/Hud";
    private const int IconSize = 64;
    private const int PanelSize = 32;
    private const int PanelRadius = HudSpriteBorders.PanelRadius;   // 판 모서리 둥글기 (픽셀)
    private const int Samples = 3;
    private const int BagPanelSize = 64;
    private const int BagPanelRadius = HudSpriteBorders.BagPanelRadius;
    private const int StitchSize = 48;    // 바늘땀 그림: 모서리 16 + 반복되는 가운데 16 + 모서리 16
    private const int StitchBorder = HudSpriteBorders.StitchBorder;
    private const int StitchRadius = 14;
    private const int WeaveSize = 16;     // 천 올 무늬 한 칸 크기

    // 한 지점이 그림 안쪽인지 알려 주는 함수 (x, y는 0~1, 왼쪽 아래가 0,0)
    private delegate Color ShapeFunction(float x, float y);

    /// <summary>그림을 불러온다. 파일이 없으면 만든다.</summary>
    public static Sprite Get(string name)
    {
        Vector4 border = BorderOf(name);
        if (border != Vector4.zero)
        {
            return GetSliced(name, border);
        }

        string path = Folder + "/" + name + ".png";
        Sprite sprite = AssetDatabase.LoadAssetAtPath<Sprite>(path);
        if (sprite != null)
        {
            return sprite;
        }

        WriteTexture(name, path);
        TextureImporter importer = (TextureImporter)AssetImporter.GetAtPath(path);
        importer.textureType = TextureImporterType.Sprite;
        importer.spriteImportMode = SpriteImportMode.Single;
        importer.mipmapEnabled = false;
        importer.textureCompression = TextureImporterCompression.Uncompressed;
        importer.filterMode = FilterMode.Bilinear;
        importer.alphaIsTransparency = true;
        if (name == BagWeave)
        {
            importer.wrapMode = TextureWrapMode.Repeat; // 테두리 없이 반복(Tiled)해서 깔기 때문
        }
        importer.SaveAndReimport();
        return AssetDatabase.LoadAssetAtPath<Sprite>(path);
    }

    // 9칸 나누기(Sliced) 그림: 판·테두리·막대.
    // 테스트 지적 (2026-12-13): "왼쪽 아래 정보창의 틀이랑 내용이 겹쳐져 있어", "체력과 골드도 똑같아".
    //   원인: 그림 가져오기 설정(TextureImporter.spriteBorder)으로 넣은 9칸 경계가 Unity 6.7에서 적용되지 않아
    //   (경계 0) 32px 둥근 테두리 그림이 판 크기만큼 통째로 늘어났다. 1.6px 선이 20px 넘는 흐린 띠가 되고,
    //   모서리 둥글기도 100px 넘게 커져 판 안쪽의 글자·아이콘·연료 막대를 덮었다. 막대도 양 끝이 뾰족한 렌즈 모양이 됐다.
    //   해결: 가져오기 설정에 기대지 않고 Sprite.Create에 경계를 직접 넣어 만든 스프라이트를 .asset으로 저장한다.
    //   경계가 스프라이트 자체에 들어 있으므로 가져오기 방식이 바뀌어도 깨지지 않는다. 불러올 때마다 경계를 확인하고,
    //   틀리면(예전에 만든 파일) 새로 만든다.
    private static Sprite GetSliced(string name, Vector4 border)
    {
        string texturePath = Folder + "/" + name + ".png";
        string spritePath = Folder + "/" + name + "_sliced.asset";
        Sprite existing = AssetDatabase.LoadAssetAtPath<Sprite>(spritePath);
        if (existing != null && existing.border == border && existing.texture != null)
        {
            return existing;
        }

        Texture2D texture = AssetDatabase.LoadAssetAtPath<Texture2D>(texturePath);
        // 예전(경계 0 버그) 때 아이콘처럼 가져온 그림이면 반복(Repeat) 설정이라 가장자리에 반대쪽 픽셀이 번진다.
        // 그런 파일은 지우고 아래에서 판 그림 설정으로 다시 만든다.
        TextureImporter oldImporter = texture != null ? AssetImporter.GetAtPath(texturePath) as TextureImporter : null;
        if (oldImporter != null && oldImporter.wrapMode != TextureWrapMode.Clamp)
        {
            AssetDatabase.DeleteAsset(texturePath);
            texture = null;
        }
        if (texture == null)
        {
            WriteTexture(name, texturePath);
            TextureImporter importer = (TextureImporter)AssetImporter.GetAtPath(texturePath);
            importer.textureType = TextureImporterType.Default;
            importer.mipmapEnabled = false;
            importer.textureCompression = TextureImporterCompression.Uncompressed;
            importer.filterMode = FilterMode.Bilinear;
            importer.wrapMode = TextureWrapMode.Clamp; // 반복(Repeat)이면 가장자리에 반대쪽 픽셀이 번져 얇은 선이 생긴다
            importer.npotScale = TextureImporterNPOTScale.None;
            importer.alphaIsTransparency = true;
            importer.SaveAndReimport();
            texture = AssetDatabase.LoadAssetAtPath<Texture2D>(texturePath);
        }

        // FullRect: 9칸 나누기는 네모 메시가 있어야 한다 (Tight 메시는 경계를 무시한다).
        Sprite sprite = Sprite.Create(texture, new Rect(0f, 0f, texture.width, texture.height), new Vector2(0.5f, 0.5f),
            100f, 0, SpriteMeshType.FullRect, border);
        sprite.name = name;
        if (existing != null)
        {
            AssetDatabase.DeleteAsset(spritePath);
        }
        AssetDatabase.CreateAsset(sprite, spritePath);
        Sprite saved = AssetDatabase.LoadAssetAtPath<Sprite>(spritePath);
        if (saved == null || saved.border != border)
        {
            Debug.LogError("[HudSprites] 9칸 나누기 경계가 들어가지 않았습니다: " + name + " (틀이 늘어나 내용과 겹칩니다)");
        }
        return saved;
    }

    // 그림을 그려 PNG로 저장하고 가져온다.
    private static void WriteTexture(string name, string path)
    {
        EditorAssetUtility.EnsureFolder(Folder);
        Texture2D texture = Draw(name, out _);
        File.WriteAllBytes(path, texture.EncodeToPNG());
        UnityEngine.Object.DestroyImmediate(texture);
        AssetDatabase.ImportAsset(path);
    }

    /// <summary>9칸 나누기 경계 (왼쪽, 아래, 오른쪽, 위, 픽셀). 늘려 쓰지 않는 아이콘은 0.</summary>
    public static Vector4 BorderOf(string name)
    {
        Draw(name, out Vector4 border, measureOnly: true);
        return border;
    }

    private static Texture2D Draw(string name, out Vector4 border, bool measureOnly = false)
    {
        // 경계는 HudSpriteBorders 표 한 곳에서만 정한다 (예전에 가방 그림 경계를 아래 그리기 줄에 적어 두어
        // "경계만 묻기"가 0을 받았다 → 가방·거래 창 테두리가 흐린 타원이 됐다. 자동 테스트 HudSpriteBordersTests)
        int pixels = HudSpriteBorders.BorderPixels(name);
        border = new Vector4(pixels, pixels, pixels, pixels);
        if (measureOnly)
        {
            return null; // 경계만 알고 싶을 때는 그리지 않는다 (불러올 때마다 부르므로 가볍게)
        }
        switch (name)
        {
            case Panel:
                return Render(PanelSize, PanelSize, (x, y) => RoundedRect(x, y, PanelSize, PanelRadius, 0f, Color.white));
            case PanelFrame:
                return Render(PanelSize, PanelSize, (x, y) => RoundedRect(x, y, PanelSize, PanelRadius, 1.6f, Color.white));
            case Bar:
                return Render(16, 16, (x, y) => RoundedRect(x, y, 16, 8, 0f, Color.white));
            case Heart:
                return Render(IconSize, IconSize, (x, y) => HeartShape(x, y));
            case Coin:
                return Render(IconSize, IconSize, (x, y) => CoinShape(x, y));
            case Flag:
                return Render(IconSize, IconSize, (x, y) => FlagShape(x, y));
            case Flame:
                return Render(IconSize, IconSize, (x, y) => FlameShape(x, y));
            case Drop:
                return Render(IconSize, IconSize, (x, y) => DropShape(x, y));
            case Stone:
                return Render(IconSize, IconSize, (x, y) => StoneShape(x, y));
            case Wood:
                return Render(IconSize, IconSize, (x, y) => WoodShape(x, y));
            case Gem:
                return Render(IconSize, IconSize, (x, y) => GemShape(x, y));
            case BagPanel:
                return Render(BagPanelSize, BagPanelSize, (x, y) => RoundedRect(x, y, BagPanelSize, BagPanelRadius, 0f, Color.white));
            case BagStitch:
                return Render(StitchSize, StitchSize, (x, y) => StitchShape(x, y));
            case BagSlotShade:
                return Render(PanelSize, PanelSize, (x, y) => SlotShadeShape(x, y));
            case BagWeave:
                return Render(WeaveSize, WeaveSize, (x, y) => WeaveShape(x, y));
            case BagBuckle:
                return Render(IconSize, IconSize, (x, y) => BuckleShape(x, y));
            case BagLantern:
                return Render(IconSize, IconSize, (x, y) => LanternShape(x, y));
            case BagFootShadow:
                return Render(IconSize, IconSize / 2, (x, y) => FootShadowShape(x, y));
            case MouseLeft:
                return Render(IconSize, IconSize, (x, y) => MouseShape(x, y));
            case Ring:
                return Render(IconSize, IconSize, (x, y) => RingShape(x, y));
            case ArcNear:
                return Render(IconSize, IconSize, (x, y) => ArcShape(x, y, 0.28f));
            case ArcFar:
                return Render(IconSize, IconSize, (x, y) => ArcShape(x, y, 0.72f));
        }
        throw new ArgumentException("[HudSprites] 알 수 없는 그림 이름: " + name);
    }

    // 모든 픽셀을 돌며 shape가 알려 주는 색을 칠한다. 한 픽셀을 3x3 점으로 나눠 평균을 내서 가장자리를 매끄럽게 한다.
    private static Texture2D Render(int width, int height, ShapeFunction shape)
    {
        Texture2D texture = new Texture2D(width, height, TextureFormat.RGBA32, false);
        Color[] pixels = new Color[width * height];
        for (int py = 0; py < height; py++)
        {
            for (int px = 0; px < width; px++)
            {
                float r = 0f, g = 0f, b = 0f, a = 0f;
                for (int sy = 0; sy < Samples; sy++)
                {
                    for (int sx = 0; sx < Samples; sx++)
                    {
                        Color c = shape((px + (sx + 0.5f) / Samples) / width, (py + (sy + 0.5f) / Samples) / height);
                        // 투명한 점의 색이 섞이지 않게 투명도를 곱해서 더한다
                        r += c.r * c.a; g += c.g * c.a; b += c.b * c.a; a += c.a;
                    }
                }
                int count = Samples * Samples;
                pixels[py * width + px] = a > 0f ? new Color(r / a, g / a, b / a, a / count) : Color.clear;
            }
        }
        texture.SetPixels(pixels);
        texture.Apply();
        return texture;
    }

    // ------------------------------------------------------------ 둥근 판 / 막대

    // 둥근 네모. outline이 0이면 속을 채우고, 0보다 크면 그 두께의 테두리 선만 그린다. size와 radius는 픽셀 단위.
    // "부호 있는 거리"(sdf)를 쓴다: 바깥이면 양수, 안쪽이면 음수, 경계면 0. 네 변과 네 모서리를 한 식으로 처리할 수 있다.
    private static Color RoundedRect(float x, float y, int size, float radius, float outline, Color color)
    {
        float half = size * 0.5f;
        float qx = Mathf.Abs(x * size - half) - (half - radius);
        float qy = Mathf.Abs(y * size - half) - (half - radius);
        float outsidePart = Mathf.Sqrt(Mathf.Max(qx, 0f) * Mathf.Max(qx, 0f) + Mathf.Max(qy, 0f) * Mathf.Max(qy, 0f));
        float sdf = outsidePart + Mathf.Min(Mathf.Max(qx, qy), 0f) - radius;
        bool inside = sdf <= 0f && (outline <= 0f || sdf >= -outline);
        return inside ? color : Color.clear;
    }

    // ------------------------------------------------------------ 아이콘들 (바랜 따뜻한 색)

    private static readonly Color HeartColor = new Color(0.82f, 0.45f, 0.40f);
    private static readonly Color HeartShade = new Color(0.68f, 0.34f, 0.32f);
    private static readonly Color GoldColor = new Color(0.90f, 0.76f, 0.44f);
    private static readonly Color GoldShade = new Color(0.72f, 0.56f, 0.28f);
    private static readonly Color FlameColor = new Color(0.94f, 0.68f, 0.38f);
    private static readonly Color FlameCore = new Color(0.98f, 0.88f, 0.62f);
    private static readonly Color OilColor = new Color(0.86f, 0.70f, 0.40f);
    private static readonly Color StoneColor = new Color(0.66f, 0.64f, 0.62f);
    private static readonly Color StoneShade = new Color(0.50f, 0.48f, 0.48f);
    private static readonly Color WoodColor = new Color(0.62f, 0.44f, 0.30f);
    private static readonly Color WoodRing = new Color(0.80f, 0.62f, 0.44f);
    private static readonly Color GemColor = new Color(0.58f, 0.76f, 0.78f);
    private static readonly Color GemShade = new Color(0.40f, 0.58f, 0.62f);
    private static readonly Color FlagColor = new Color(0.86f, 0.58f, 0.44f);
    private static readonly Color PoleColor = new Color(0.82f, 0.76f, 0.66f);

    private static readonly Color MouseBody = new Color(0.30f, 0.25f, 0.21f);
    private static readonly Color MouseLine = new Color(0.93f, 0.88f, 0.78f);
    private static readonly Color MouseButton = new Color(0.95f, 0.82f, 0.50f);

    // 마우스: 세로로 긴 둥근 몸 + 위쪽 가운데 가르는 선 + 왼쪽 버튼만 밝은 색 ("왼쪽을 누른다")
    private static Color MouseShape(float x, float y)
    {
        float u = (x - 0.5f) / 0.30f;
        float v = (y - 0.48f) / 0.42f;
        float d = u * u + v * v;
        if (d > 1f) return Color.clear;
        if (d > 0.78f) return MouseLine;                               // 테두리
        bool upper = y > 0.55f;
        if (upper && Mathf.Abs(x - 0.5f) < 0.025f) return MouseLine;     // 버튼 가르는 선
        if (upper && y < 0.57f) return MouseLine;                       // 버튼 아래 가로선
        if (upper && x < 0.5f) return MouseButton;                      // 왼쪽 버튼
        return MouseBody;
    }

    // 던지는 호: 왼쪽 아래에서 떠올라 오른쪽에 떨어지는 점선 포물선. peak가 높을수록 멀리 던지는 모양이다.
    // 점은 호를 따라 일정 간격으로 찍고, 떨어지는 끝점은 더 크게 찍어 "어디에 떨어지나"가 읽히게 한다.
    private static Color ArcShape(float x, float y, float peak)
    {
        const int Samples = 40;
        const float StartX = 0.06f, EndX = 0.94f, BaseY = 0.18f;
        float best = 1f;
        float radius = 0.045f;
        for (int i = 0; i <= Samples; i++)
        {
            float t = i / (float)Samples;
            bool isEnd = i == Samples;
            if (!isEnd && i % 4 != 0)
            {
                continue; // 네 칸마다 한 점: 점선
            }
            float px = Mathf.Lerp(StartX, EndX, t);
            float py = BaseY + 4f * peak * t * (1f - t) * 0.8f;
            float d = Vector2.Distance(new Vector2(x, y), new Vector2(px, py)) / (isEnd ? 1.5f : 1f);
            if (d < best) best = d;
        }
        return best < radius ? new Color(0.96f, 0.92f, 0.84f, 1f) : Color.clear;
    }

    // 고리: 가운데가 빈 원. Image Filled(원형)로 진행만큼만 보이게 한다
    private static Color RingShape(float x, float y)
    {
        float d = Vector2.Distance(new Vector2(x, y), new Vector2(0.5f, 0.5f));
        return d < 0.48f && d > 0.40f ? Color.white : Color.clear;
    }

    private static Color HeartShape(float x, float y)
    {
        // 하트 곡선 (x²+y²-1)³ - x²y³ < 0 이 하트 안쪽. 그림 칸 0~1을 -1.3~1.3 범위로 늘려서 쓴다.
        float u = (x - 0.5f) * 2.7f;
        float v = (y - 0.45f) * 2.7f;
        float a = u * u + v * v - 1f;
        bool inside = a * a * a - u * u * v * v * v < 0f;
        if (!inside)
        {
            return Color.clear;
        }
        // 오른쪽 아래를 살짝 어둡게 해서 입체감을 준다
        return (u - v) > 0.9f ? HeartShade : HeartColor;
    }

    private static Color CoinShape(float x, float y)
    {
        float d = Vector2.Distance(new Vector2(x, y), new Vector2(0.5f, 0.5f));
        if (d > 0.44f) return Color.clear;
        if (d > 0.35f) return GoldShade;               // 바깥 테두리
        // 가운데 "동전 무늬": 세로 막대 하나
        if (Mathf.Abs(x - 0.5f) < 0.05f && Mathf.Abs(y - 0.5f) < 0.2f) return GoldShade;
        return GoldColor;
    }

    private static Color FlagShape(float x, float y)
    {
        // 깃대: 왼쪽 세로 막대
        if (x > 0.26f && x < 0.34f && y > 0.10f && y < 0.90f) return PoleColor;
        // 깃발: 깃대 위쪽에서 오른쪽으로 뻗는 삼각형
        if (x >= 0.34f && x < 0.86f && y > 0.50f && y < 0.88f)
        {
            float t = (x - 0.34f) / 0.52f;            // 0(깃대)~1(끝)
            float top = 0.88f - 0.19f * t;
            float bottom = 0.50f + 0.19f * t;
            if (y < top && y > bottom) return FlagColor;
        }
        // 땅에 박힌 받침 (공중에 떠 보이지 않게)
        if (x > 0.16f && x < 0.44f && y > 0.06f && y < 0.14f) return StoneShade;
        return Color.clear;
    }

    private static Color FlameShape(float x, float y)
    {
        // 물방울을 뒤집은 모양 (아래는 둥글고 위는 뾰족)
        float u = (x - 0.5f) * 2f;
        float v = (y - 0.12f) * 1.25f;
        if (v < 0f || v > 1f) return Color.clear;
        float width = Mathf.Sin(Mathf.Pow(v, 0.75f) * Mathf.PI) * 0.62f * (1f - 0.25f * v);
        if (Mathf.Abs(u) > width) return Color.clear;
        // 안쪽 밝은 심지
        float coreWidth = Mathf.Sin(Mathf.Pow(Mathf.Clamp01((v - 0.05f) / 0.55f), 0.75f) * Mathf.PI) * 0.26f;
        return v < 0.6f && Mathf.Abs(u) < coreWidth ? FlameCore : FlameColor;
    }

    private static Color DropShape(float x, float y)
    {
        // 기름 한 방울: 아래는 원, 위는 뾰족
        Vector2 p = new Vector2(x, y);
        float circle = Vector2.Distance(p, new Vector2(0.5f, 0.36f));
        bool inCircle = circle < 0.26f;
        bool inTip = y >= 0.36f && y < 0.84f && Mathf.Abs(x - 0.5f) < 0.26f * (1f - (y - 0.36f) / 0.48f);
        if (!inCircle && !inTip) return Color.clear;
        // 왼쪽 위에 작은 반짝임
        if (Vector2.Distance(p, new Vector2(0.42f, 0.40f)) < 0.05f) return FlameCore;
        return OilColor;
    }

    private static Color StoneShape(float x, float y)
    {
        // 납작한 둥근 돌 + 오른쪽 아래 그늘
        float u = (x - 0.5f) / 0.36f;
        float v = (y - 0.40f) / 0.27f;
        if (u * u + v * v > 1f) return Color.clear;
        return (u * 0.6f - v) > 0.55f ? StoneShade : StoneColor;
    }

    private static Color WoodShape(float x, float y)
    {
        // 통나무 한 토막을 비스듬히 본 모습: 몸통(네모)과 잘린 단면(타원)
        float u = (x - 0.62f) / 0.17f;
        float v = (y - 0.50f) / 0.30f;
        bool face = u * u + v * v <= 1f;
        if (face)
        {
            float ring = u * u + v * v;
            return ring > 0.35f && ring < 0.55f ? WoodColor : WoodRing;  // 나이테
        }
        if (x > 0.18f && x <= 0.62f && y > 0.20f && y < 0.80f) return WoodColor;
        return Color.clear;
    }

    private static Color GemShape(float x, float y)
    {
        // 마름모꼴 보석: 위쪽 절반은 밝게, 아래쪽 절반은 어둡게
        float u = Mathf.Abs(x - 0.5f) / 0.34f;
        float v = Mathf.Abs(y - 0.5f) / 0.40f;
        if (u + v > 1f) return Color.clear;
        return y > 0.5f ? GemColor : GemShade;
    }

    // ------------------------------------------------------------ 가방 창 그림

    private static readonly Color BrassColor = new Color(0.72f, 0.60f, 0.42f);
    private static readonly Color LanternFrame = new Color(0.42f, 0.32f, 0.25f);
    private static readonly Color LanternGlass = new Color(0.95f, 0.85f, 0.63f, 0.85f);

    // 바늘땀: 둥근 네모 테두리 선을 점선으로. 4픽셀 그리고 4픽셀 비운다.
    // 가운데 16픽셀(Tiled로 반복되는 부분) 안에 점선 두 번이 딱 들어가서, 창 크기와 상관없이 땀 간격이 같다.
    private static Color StitchShape(float x, float y)
    {
        Color line = RoundedRect(x, y, StitchSize, StitchRadius, 2.2f, Color.white);
        if (line.a <= 0f)
        {
            return Color.clear;
        }
        float px = x * StitchSize;
        float py = y * StitchSize;
        bool onHorizontalEdge = px > StitchBorder && px < StitchSize - StitchBorder;
        bool onVerticalEdge = py > StitchBorder && py < StitchSize - StitchBorder;
        if (onHorizontalEdge)
        {
            return ((int)(px / 4f)) % 2 == 0 ? Color.white : Color.clear;
        }
        if (onVerticalEdge)
        {
            return ((int)(py / 4f)) % 2 == 0 ? Color.white : Color.clear;
        }
        return Color.white; // 모서리 곡선은 이어진 선 (짧아서 점선이 어색하다)
    }

    // 칸 안쪽 그늘: 위쪽이 진하고 아래로 갈수록 옅어진다 (천 주머니가 오목하게 들어간 느낌)
    private static Color SlotShadeShape(float x, float y)
    {
        Color inside = RoundedRect(x, y, PanelSize, PanelRadius, 0f, Color.black);
        if (inside.a <= 0f)
        {
            return Color.clear;
        }
        float shade = Mathf.Clamp01((y - 0.45f) / 0.55f); // y는 아래가 0, 위가 1
        return new Color(0f, 0f, 0f, shade * 0.55f);
    }

    // 천 올 무늬: 가로·세로 올이 번갈아 겹치는 평직. 흰색 위에 투명도만 바꿔 두고, 쓸 때 Image.color로 아주 옅게 깐다.
    private static Color WeaveShape(float x, float y)
    {
        int px = (int)(x * WeaveSize);
        int py = (int)(y * WeaveSize);
        bool warp = (px % 4) < 2;   // 세로 올
        bool weft = (py % 4) < 2;   // 가로 올
        bool over = ((px / 4) + (py / 4)) % 2 == 0;
        float alpha = (warp && over) || (weft && !over) ? 1f : 0.35f;
        return new Color(1f, 1f, 1f, alpha);
    }

    private static Color BuckleShape(float x, float y)
    {
        // 둥근 네모 고리 + 가운데 세로 핀
        Color ring = RoundedRect(x, y, IconSize, 12f, 7f, BrassColor);
        if (ring.a > 0f) return ring;
        if (Mathf.Abs(x - 0.5f) < 0.045f && y > 0.12f && y < 0.95f) return BrassColor;
        return Color.clear;
    }

    private static Color LanternShape(float x, float y)
    {
        // 고리 손잡이 (위쪽 반원 선)
        float handle = Vector2.Distance(new Vector2(x, y), new Vector2(0.5f, 0.82f));
        if (y > 0.82f && handle > 0.10f && handle < 0.15f) return LanternFrame;
        // 뚜껑과 받침
        if (y > 0.72f && y <= 0.82f && Mathf.Abs(x - 0.5f) < 0.22f) return LanternFrame;
        if (y > 0.10f && y <= 0.20f && Mathf.Abs(x - 0.5f) < 0.24f) return LanternFrame;
        // 유리통 + 세로 살 두 개 + 가운데 불꽃
        if (y > 0.20f && y <= 0.72f && Mathf.Abs(x - 0.5f) < 0.19f)
        {
            if (Mathf.Abs(Mathf.Abs(x - 0.5f) - 0.09f) < 0.025f) return LanternFrame;
            float fu = (x - 0.5f) / 0.06f;
            float fv = (y - 0.42f) / 0.11f;
            if (fu * fu + fv * fv < 1f) return FlameColor;
            return LanternGlass;
        }
        return Color.clear;
    }

    // 발밑 그림자: 가운데가 진하고 가장자리로 갈수록 부드럽게 사라지는 납작한 타원
    private static Color FootShadowShape(float x, float y)
    {
        float u = (x - 0.5f) / 0.5f;
        float v = (y - 0.5f) / 0.5f;
        float d = Mathf.Sqrt(u * u + v * v);
        if (d >= 1f) return Color.clear;
        return new Color(0f, 0f, 0f, (1f - d * d) * 0.6f);
    }
}
