// =============================================================================
// CampRouteMapTexture.cs  (에디터 전용)
// 역할: 야영지 지도 탁자에 깔고, 탁자를 눌렀을 때 화면에 펼치는 "원정 지도" 그림을 코드로 그린다.
//       양피지 바탕 위에 세 지역(붉은 협곡 / 지하 동굴·던전 / 숲속 유적)을 그 지역을 알아볼 수 있는 그림으로 그리고,
//       시작 캠프 → 중간 캠프 1 → 중간 캠프 2 → 탈출구를 잇는 먹선 길, 캠프 천막 표시, 탈출구 가위표를 넣는다.
//       예전 탁자 지도는 빈 종이에 선 세 개뿐이라 "지도 내용이 아무것도 없어 보였다" (테스트 지적).
// 붙이는 곳: 어디에도 붙이지 않는다. CampActivityBuilder(탁자)와 InventoryUiBuilder(지도 창)가 Get()을 부른다.
//
// 그림에는 글자를 넣지 않는다 (번역이 필요해서). 지역 이름·"지금 여기"는 지도 창(CampMapWindow)이 번역표 글자로 얹는다.
// 결과 그림은 Art/Textures/Generated에 저장한다 (git에 올리지 않는 폴더, CLAUDE.md 4번).
// =============================================================================
using System.IO;
using UnityEditor;
using UnityEngine;

public static class CampRouteMapTexture
{
    private const string TexturePath = "Assets/_Project/Art/Textures/Generated/T_CampRouteMap.png";
    private const int Width = 1024;
    private const int Height = 640;

    /// <summary>
    /// 지도 위 모이는 곳 자리 (0~1, 왼쪽 아래가 0). 순서: 시작 캠프, 중간 캠프 1, 중간 캠프 2, 탈출구.
    /// 지도 창의 "지금 여기" 표시도 이 값을 쓴다 (그림과 표시가 어긋나지 않게 한 곳에서 정한다).
    /// </summary>
    public static readonly Vector2[] WaypointPoints =
    {
        new Vector2(0.08f, 0.34f), new Vector2(0.37f, 0.64f), new Vector2(0.65f, 0.36f), new Vector2(0.92f, 0.62f),
    };

    /// <summary>지역 그림의 가운데 (지역 이름 글자를 얹는 자리). 0 협곡, 1 지하, 2 유적.</summary>
    public static readonly Vector2[] RegionLabelPoints =
    {
        new Vector2(0.2f, 0.93f), new Vector2(0.51f, 0.91f), new Vector2(0.82f, 0.08f),
    };

    private static readonly Color32 Paper = new Color32(214, 196, 158, 255);
    private static readonly Color32 PaperDark = new Color32(176, 152, 112, 255);
    private static readonly Color32 Ink = new Color32(52, 40, 32, 255);
    private static readonly Color32 CanyonInk = new Color32(150, 74, 46, 255);
    private static readonly Color32 CaveInk = new Color32(70, 62, 66, 255);
    private static readonly Color32 RuinsInk = new Color32(74, 98, 62, 255);
    private static readonly Color32 MarkRed = new Color32(140, 40, 32, 255);

    private static Color32[] pixels;
    private static Texture2D cached; // 한 번 맵을 만드는 동안 두 번(탁자, 지도 창) 그리지 않게

    public static Texture2D Get()
    {
        if (cached != null)
        {
            return cached;
        }
        Draw();
        Texture2D texture = new Texture2D(Width, Height, TextureFormat.RGBA32, false);
        texture.SetPixels32(pixels);
        texture.Apply();
        Directory.CreateDirectory(Path.GetDirectoryName(TexturePath));
        File.WriteAllBytes(TexturePath, texture.EncodeToPNG());
        Object.DestroyImmediate(texture);
        AssetDatabase.ImportAsset(TexturePath, ImportAssetOptions.ForceUpdate);
        TextureImporter importer = (TextureImporter)AssetImporter.GetAtPath(TexturePath);
        importer.textureType = TextureImporterType.Default;
        importer.mipmapEnabled = true;          // 탁자 위에서 멀리 볼 때 깜빡이지 않게
        importer.wrapMode = TextureWrapMode.Clamp;
        importer.maxTextureSize = 1024;         // CLAUDE.md 1번: 텍스처는 대부분 1024 이하
        importer.SaveAndReimport();
        cached = AssetDatabase.LoadAssetAtPath<Texture2D>(TexturePath);
        return cached;
    }

    // ---------------------------------------------------------------- 그리기

    private static void Draw()
    {
        pixels = new Color32[Width * Height];
        System.Random random = new System.Random(7);
        // 바탕: 양피지 색 + 낮은 얼룩 + 가장자리로 갈수록 바랜 테두리
        for (int y = 0; y < Height; y++)
        {
            for (int x = 0; x < Width; x++)
            {
                float u = (float)x / Width;
                float v = (float)y / Height;
                float stain = Mathf.PerlinNoise(u * 6f, v * 4f) * 0.6f + Mathf.PerlinNoise(u * 23f + 5f, v * 19f) * 0.4f;
                float edge = Mathf.Min(Mathf.Min(u, 1f - u), Mathf.Min(v, 1f - v));
                float burn = 1f - Mathf.SmoothStep(0f, 0.08f, edge);
                float t = Mathf.Clamp01(stain * 0.35f + burn * 0.7f);
                pixels[y * Width + x] = Color32.Lerp(Paper, PaperDark, t);
            }
        }
        // 테두리 이중선
        Frame(14, 3, Ink);
        Frame(24, 1, Ink);

        DrawCanyonRegion(random);
        DrawUndergroundRegion(random);
        DrawRuinsRegion(random);
        DrawRoute();
        DrawCompass(new Vector2(0.5f, 0.13f), 46f); // 아래 가운데 빈 곳 (지역 그림·글자와 겹치지 않게)
    }

    // 붉은 협곡: 위에서 본 납작한 바위산(메사) 윤곽 여러 개 + 등고선 + 벼랑 빗금
    private static void DrawCanyonRegion(System.Random random)
    {
        Vector2[] mesas = { new Vector2(0.12f, 0.62f), new Vector2(0.24f, 0.48f), new Vector2(0.2f, 0.8f), new Vector2(0.3f, 0.3f), new Vector2(0.06f, 0.14f) };
        for (int i = 0; i < mesas.Length; i++)
        {
            float r = 38f + (float)random.NextDouble() * 22f;
            Blob(mesas[i], r, i * 3, CanyonInk, 3f);
            Blob(mesas[i], r * 0.62f, i * 3 + 1, CanyonInk, 1.5f);
            // 벼랑 빗금: 바깥 윤곽 아래쪽에 짧은 선
            for (int k = 0; k < 9; k++)
            {
                float a = Mathf.PI * (1.1f + k * 0.09f);
                Vector2 c = Px(mesas[i]);
                Vector2 p = c + new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * r * BlobRadius(a, i * 3);
                Line(p, p + new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * 10f, 1.4f, CanyonInk);
            }
        }
    }

    // 지하 동굴·던전: 굴 입구 아치 + 구불구불한 굴 길 + 벽돌 방 네모 칸
    private static void DrawUndergroundRegion(System.Random random)
    {
        Vector2 cave = Px(new Vector2(0.44f, 0.4f));
        // 아치 입구 (반원 + 양쪽 기둥)
        Arc(cave, 34f, 0f, Mathf.PI, 4f, CaveInk);
        Line(cave + new Vector2(-34f, 0f), cave + new Vector2(-34f, -26f), 4f, CaveInk);
        Line(cave + new Vector2(34f, 0f), cave + new Vector2(34f, -26f), 4f, CaveInk);
        FillDisc(cave + new Vector2(0f, -6f), 20f, CaveInk, 0.55f);
        // 굴 길: 두 겹 구불구불한 선
        for (int side = -1; side <= 1; side += 2)
        {
            Vector2 previous = Vector2.zero;
            for (int k = 0; k <= 40; k++)
            {
                float t = k / 40f;
                Vector2 p = Px(new Vector2(Mathf.Lerp(0.44f, 0.6f, t), 0.44f + t * 0.1f + 0.03f * Mathf.Sin(t * 9f))) + new Vector2(0f, side * 9f);
                if (k > 0)
                {
                    Line(previous, p, 2f, CaveInk);
                }
                previous = p;
            }
        }
        // 던전 방: 벽돌 무늬 네모 칸 셋
        Vector2[] rooms = { new Vector2(0.55f, 0.78f), new Vector2(0.47f, 0.72f), new Vector2(0.58f, 0.62f) };
        for (int i = 0; i < rooms.Length; i++)
        {
            Vector2 c = Px(rooms[i]);
            float w = 34f + i * 6f;
            float h = 26f;
            Rect(c, w, h, 3f, CaveInk);
            for (int row = -1; row <= 1; row++)
            {
                Line(c + new Vector2(-w, row * h * 0.5f), c + new Vector2(w, row * h * 0.5f), 1f, CaveInk);
                for (int col = -2; col <= 2; col++)
                {
                    float x = col * w * 0.4f + (row % 2 == 0 ? 0f : w * 0.2f);
                    Line(c + new Vector2(x, row * h * 0.5f), c + new Vector2(x, row * h * 0.5f + h * 0.5f), 1f, CaveInk);
                }
            }
        }
    }

    // 숲속 유적: 나무 무리(둥근 수관) + 돌기둥 줄
    private static void DrawRuinsRegion(System.Random random)
    {
        for (int i = 0; i < 26; i++)
        {
            Vector2 p = new Vector2(0.7f + (float)random.NextDouble() * 0.26f, 0.15f + (float)random.NextDouble() * 0.29f); // 아래 띠(0.15 밑)는 지역 이름 자리
            float r = 9f + (float)random.NextDouble() * 7f;
            Circle(Px(p), r, 2f, RuinsInk);
            Line(Px(p) + new Vector2(0f, -r), Px(p) + new Vector2(0f, -r - 7f), 2f, RuinsInk);
        }
        // 돌기둥: 작은 네모 두 줄 (유적 마당)
        for (int i = 0; i < 5; i++)
        {
            Vector2 a = Px(new Vector2(0.76f + i * 0.035f, 0.78f));
            Vector2 b = Px(new Vector2(0.76f + i * 0.035f, 0.68f));
            Rect(a, 7f, 7f, 2.5f, Ink);
            Rect(b, 7f, 7f, 2.5f, Ink);
        }
        Rect(Px(new Vector2(0.83f, 0.73f)), 70f, 48f, 1.5f, Ink); // 유적 담
    }

    // 길: 모이는 곳을 잇는 먹선 점선. 캠프는 천막 세모, 탈출구는 붉은 가위표.
    private static void DrawRoute()
    {
        for (int i = 0; i < WaypointPoints.Length - 1; i++)
        {
            Vector2 a = Px(WaypointPoints[i]);
            Vector2 b = Px(WaypointPoints[i + 1]);
            Vector2 bend = (a + b) * 0.5f + new Vector2(0f, (i % 2 == 0 ? -1f : 1f) * 50f);
            Vector2 previous = a;
            for (int k = 1; k <= 60; k++)
            {
                float t = k / 60f;
                Vector2 p = Vector2.Lerp(Vector2.Lerp(a, bend, t), Vector2.Lerp(bend, b, t), t); // 굽은 길 (2차 베지어)
                if (k % 4 != 0)
                {
                    Line(previous, p, 3.2f, Ink); // 네 칸마다 한 칸 비워 점선
                }
                previous = p;
            }
        }
        for (int i = 0; i < WaypointPoints.Length - 1; i++)
        {
            Tent(Px(WaypointPoints[i]), i == 0 ? 26f : 22f);
        }
        Vector2 exit = Px(WaypointPoints[WaypointPoints.Length - 1]);
        Line(exit + new Vector2(-18f, -18f), exit + new Vector2(18f, 18f), 6f, MarkRed);
        Line(exit + new Vector2(-18f, 18f), exit + new Vector2(18f, -18f), 6f, MarkRed);
    }

    private static void Tent(Vector2 c, float size)
    {
        Vector2 top = c + new Vector2(0f, size);
        Vector2 left = c + new Vector2(-size, -size * 0.6f);
        Vector2 right = c + new Vector2(size, -size * 0.6f);
        FillTriangle(top, left, right, Paper);
        Line(top, left, 4f, Ink);
        Line(top, right, 4f, Ink);
        Line(left, right, 4f, Ink);
        Line(top, c + new Vector2(0f, -size * 0.6f), 2f, Ink); // 천막 문
        Line(top, top + new Vector2(0f, size * 0.7f), 2f, Ink); // 깃대
        FillTriangle(top + new Vector2(0f, size * 0.7f), top + new Vector2(0f, size * 0.4f), top + new Vector2(size * 0.5f, size * 0.55f), MarkRed);
    }

    private static void DrawCompass(Vector2 uv, float r)
    {
        Vector2 c = Px(uv);
        Circle(c, r, 2f, Ink);
        Circle(c, r * 0.2f, 1.5f, Ink);
        FillTriangle(c + new Vector2(0f, r * 0.95f), c + new Vector2(-r * 0.18f, 0f), c + new Vector2(r * 0.18f, 0f), Ink); // 북쪽 바늘
        FillTriangle(c + new Vector2(0f, -r * 0.95f), c + new Vector2(-r * 0.18f, 0f), c + new Vector2(r * 0.18f, 0f), PaperDark);
        Line(c + new Vector2(-r, 0f), c + new Vector2(r, 0f), 1.5f, Ink);
    }

    // ---------------------------------------------------------------- 그리기 도구 (픽셀)

    private static Vector2 Px(Vector2 uv)
    {
        return new Vector2(uv.x * Width, uv.y * Height);
    }

    private static void Plot(int x, int y, Color32 color, float alpha)
    {
        if (x < 0 || y < 0 || x >= Width || y >= Height)
        {
            return;
        }
        int index = y * Width + x;
        pixels[index] = Color32.Lerp(pixels[index], color, alpha);
    }

    // 굵은 선: 선분과의 거리로 칠한다 (가장자리는 부드럽게)
    private static void Line(Vector2 a, Vector2 b, float thickness, Color32 color)
    {
        float half = thickness * 0.5f;
        int minX = Mathf.FloorToInt(Mathf.Min(a.x, b.x) - half - 1f);
        int maxX = Mathf.CeilToInt(Mathf.Max(a.x, b.x) + half + 1f);
        int minY = Mathf.FloorToInt(Mathf.Min(a.y, b.y) - half - 1f);
        int maxY = Mathf.CeilToInt(Mathf.Max(a.y, b.y) + half + 1f);
        Vector2 ab = b - a;
        float lengthSq = Mathf.Max(ab.sqrMagnitude, 0.0001f);
        for (int y = minY; y <= maxY; y++)
        {
            for (int x = minX; x <= maxX; x++)
            {
                Vector2 p = new Vector2(x, y);
                float t = Mathf.Clamp01(Vector2.Dot(p - a, ab) / lengthSq);
                float distance = Vector2.Distance(p, a + ab * t);
                float alpha = Mathf.Clamp01(half + 0.5f - distance);
                if (alpha > 0f)
                {
                    Plot(x, y, color, alpha * 0.9f);
                }
            }
        }
    }

    private static void Circle(Vector2 c, float r, float thickness, Color32 color)
    {
        Arc(c, r, 0f, Mathf.PI * 2f, thickness, color);
    }

    private static void Arc(Vector2 c, float r, float from, float to, float thickness, Color32 color)
    {
        int steps = Mathf.Max(12, Mathf.CeilToInt(r * (to - from) / 4f));
        Vector2 previous = c + new Vector2(Mathf.Cos(from), Mathf.Sin(from)) * r;
        for (int i = 1; i <= steps; i++)
        {
            float a = Mathf.Lerp(from, to, (float)i / steps);
            Vector2 p = c + new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * r;
            Line(previous, p, thickness, color);
            previous = p;
        }
    }

    // 울퉁불퉁한 닫힌 윤곽 (바위산 윤곽)
    private static float BlobRadius(float angle, int seed)
    {
        return 1f + 0.18f * Mathf.Sin(angle * 3f + seed) + 0.1f * Mathf.Sin(angle * 7f + seed * 2.3f);
    }

    private static void Blob(Vector2 uv, float r, int seed, Color32 color, float thickness)
    {
        Vector2 c = Px(uv);
        Vector2 previous = c + new Vector2(r * BlobRadius(0f, seed), 0f);
        for (int i = 1; i <= 48; i++)
        {
            float a = Mathf.PI * 2f * i / 48f;
            Vector2 p = c + new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * r * BlobRadius(a, seed);
            Line(previous, p, thickness, color);
            previous = p;
        }
    }

    private static void Rect(Vector2 c, float halfWidth, float halfHeight, float thickness, Color32 color)
    {
        Vector2 a = c + new Vector2(-halfWidth, -halfHeight);
        Vector2 b = c + new Vector2(halfWidth, -halfHeight);
        Vector2 d = c + new Vector2(-halfWidth, halfHeight);
        Vector2 e = c + new Vector2(halfWidth, halfHeight);
        Line(a, b, thickness, color);
        Line(b, e, thickness, color);
        Line(e, d, thickness, color);
        Line(d, a, thickness, color);
    }

    private static void Frame(int inset, int thickness, Color32 color)
    {
        Rect(new Vector2(Width * 0.5f, Height * 0.5f), Width * 0.5f - inset, Height * 0.5f - inset, thickness, color);
    }

    private static void FillDisc(Vector2 c, float r, Color32 color, float alpha)
    {
        for (int y = Mathf.FloorToInt(c.y - r); y <= Mathf.CeilToInt(c.y + r); y++)
        {
            for (int x = Mathf.FloorToInt(c.x - r); x <= Mathf.CeilToInt(c.x + r); x++)
            {
                float d = Vector2.Distance(new Vector2(x, y), c);
                if (d <= r)
                {
                    Plot(x, y, color, alpha * Mathf.Clamp01(r - d));
                }
            }
        }
    }

    private static void FillTriangle(Vector2 a, Vector2 b, Vector2 c, Color32 color)
    {
        int minX = Mathf.FloorToInt(Mathf.Min(a.x, Mathf.Min(b.x, c.x)));
        int maxX = Mathf.CeilToInt(Mathf.Max(a.x, Mathf.Max(b.x, c.x)));
        int minY = Mathf.FloorToInt(Mathf.Min(a.y, Mathf.Min(b.y, c.y)));
        int maxY = Mathf.CeilToInt(Mathf.Max(a.y, Mathf.Max(b.y, c.y)));
        for (int y = minY; y <= maxY; y++)
        {
            for (int x = minX; x <= maxX; x++)
            {
                Vector2 p = new Vector2(x, y);
                float d1 = Cross(b - a, p - a);
                float d2 = Cross(c - b, p - b);
                float d3 = Cross(a - c, p - c);
                bool hasNegative = d1 < 0f || d2 < 0f || d3 < 0f;
                bool hasPositive = d1 > 0f || d2 > 0f || d3 > 0f;
                if (!(hasNegative && hasPositive))
                {
                    Plot(x, y, color, 1f);
                }
            }
        }
    }

    private static float Cross(Vector2 a, Vector2 b)
    {
        return a.x * b.y - a.y * b.x;
    }
}
