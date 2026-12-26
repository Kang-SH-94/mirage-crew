// =============================================================================
// ProceduralTextureLibrary.cs  (에디터 전용)
// 역할: 천 결, 점토 알갱이, 원정대 문장(해 + 물결) 같은 작은 무늬 텍스처를 코드로 그려 PNG로 저장한다.
// 붙이는 곳: 어디에도 붙이지 않는다. 캐릭터·맵 만들기 도구가 불러 쓴다.
//
// 왜 코드로 그리나:
//   아주 옅은 무늬라서 256px이면 충분하고(파일 하나에 수십 KB), 외부 에셋 라이선스를 따질 필요가 없다.
//   무늬는 회색조로 그리고, 색은 머티리얼 색으로 덧칠한다. 그래서 텍스처 하나를 여러 색 옷에 같이 쓴다.
//   눈 피로를 막기 위해(CLAUDE.md 11번) 무늬 대비를 일부러 낮게 잡았다.
// =============================================================================
using System.IO;
using UnityEditor;
using UnityEngine;

public static class ProceduralTextureLibrary
{
    public const string TextureFolder = "Assets/_Project/Art/Textures/Generated";

    /// <summary>천 결: 가로·세로로 아주 옅은 줄 + 작은 점.</summary>
    public static Texture2D GetFabric()
    {
        const int size = 256;
        System.Random random = new System.Random(101);
        Color[] pixels = new Color[size * size];
        for (int y = 0; y < size; y++)
        {
            for (int x = 0; x < size; x++)
            {
                float value = 0.92f;
                if (y % 3 == 0) value -= 0.02f + (float)random.NextDouble() * 0.015f;   // 가로 실
                if (x % 3 == 0) value += 0.015f;                                        // 세로 실
                value += ((float)random.NextDouble() - 0.5f) * 0.04f;                   // 잔 얼룩
                pixels[y * size + x] = new Color(value, value, value, 1f);
            }
        }
        return SaveTexture("T_Fabric", size, size, pixels, false);
    }

    /// <summary>점토·가죽 알갱이: 작은 점이 흩어진 무늬.</summary>
    public static Texture2D GetGrain()
    {
        const int size = 256;
        System.Random random = new System.Random(202);
        Color[] pixels = new Color[size * size];
        for (int i = 0; i < pixels.Length; i++)
        {
            float value = 0.92f + ((float)random.NextDouble() - 0.5f) * 0.05f;
            pixels[i] = new Color(value, value, value, 1f);
        }
        // 조금 큰 얼룩 몇 개
        for (int spot = 0; spot < 900; spot++)
        {
            int cx = random.Next(size);
            int cy = random.Next(size);
            int radius = random.Next(1, 3);
            float shade = random.NextDouble() < 0.5 ? -0.05f : 0.04f;
            for (int dy = -radius; dy <= radius; dy++)
            {
                for (int dx = -radius; dx <= radius; dx++)
                {
                    // % size: 가장자리를 넘으면 반대편으로 이어 그려서, 타일로 반복해도 이음매가 안 보이게 한다.
                    int px = (cx + dx + size) % size;
                    int py = (cy + dy + size) % size;
                    Color c = pixels[py * size + px];
                    float v = Mathf.Clamp01(c.r + shade);
                    pixels[py * size + px] = new Color(v, v, v, 1f);
                }
            }
        }
        return SaveTexture("T_Grain", size, size, pixels, false);
    }

    /// <summary>
    /// 부드러운 동그라미: 가운데는 진하고 가장자리로 갈수록 투명해진다. 흙먼지 파티클에 쓴다.
    /// 64px이면 충분하다 (먼지는 흐릿해서 크게 그려도 티가 안 난다).
    /// </summary>
    public static Texture2D GetSoftDot()
    {
        const int size = 64;
        Color[] pixels = new Color[size * size];
        float center = (size - 1) * 0.5f;
        for (int y = 0; y < size; y++)
        {
            for (int x = 0; x < size; x++)
            {
                float distance = Vector2.Distance(new Vector2(x, y), new Vector2(center, center)) / center; // 0=가운데, 1=가장자리
                float alpha = Mathf.Clamp01(1f - distance);
                alpha *= alpha; // 제곱: 가장자리가 더 빨리 흐려져 경계선이 안 보인다
                pixels[y * size + x] = new Color(1f, 1f, 1f, alpha);
            }
        }
        return SaveTexture("T_SoftDot", size, size, pixels, true);
    }

    /// <summary>원정대 문장: 반쪽 해 + 물결 한 줄. 배낭 덮개에 붙인다. 바탕은 투명.</summary>
    public static Texture2D GetCrewEmblem()
    {
        const int width = 128;
        const int height = 96;
        Color ink = new Color(0.95f, 0.90f, 0.80f, 1f);
        Color clear = new Color(0f, 0f, 0f, 0f);
        Color[] pixels = new Color[width * height];

        Vector2 sunCenter = new Vector2(64f, 46f);
        const float sunRadius = 24f;
        for (int y = 0; y < height; y++)
        {
            for (int x = 0; x < width; x++)
            {
                bool isSun = y >= sunCenter.y && Vector2.Distance(new Vector2(x, y), sunCenter) <= sunRadius;
                // 물결: 사인 곡선에서 세로로 3px 안쪽이면 칠한다.
                float waveY = 34f + Mathf.Sin((x - 14f) / 100f * Mathf.PI * 3f) * 5f;
                bool isWave = x >= 14 && x <= 114 && Mathf.Abs(y - waveY) <= 3f;
                pixels[y * width + x] = (isSun || isWave) ? ink : clear;
            }
        }
        return SaveTexture("T_CrewEmblem", width, height, pixels, true);
    }

    /// <summary>
    /// 땅 잔무늬(디테일 맵): 회색 0.5가 "변화 없음"이고 그보다 어둡거나 밝은 점·금·알갱이가 흩어진 무늬.
    /// URP Lit의 Detail Albedo(디테일 색)에 넣으면 땅 사진 위에 곱해져서(x2), 가까이서 볼 때 땅이 밋밋하지 않고 자글자글해진다.
    /// 왜 디테일 맵인가: 땅 사진(4m마다 반복)에 더 큰 사진을 넣으면 용량이 늘지만, 256px 무늬 하나를 아주 잘게 반복해 쓰면
    /// 추가 용량이 수십 KB뿐이고, 멀리서는 밉맵이 평균(회색 0.5)으로 지워 줘서 번쩍임·반복 무늬가 안 보인다.
    /// 가장자리가 이어지게(타일) 모든 점을 반대편으로 감싸서 그린다.
    /// </summary>
    public static Texture2D GetGroundDetail()
    {
        // 이미 그려 둔 파일이 있으면 그대로 쓴다 (맵 하나 만들 때 머티리얼마다 불려서, 매번 다시 그려 가져오면 느리다).
        // 무늬를 바꾸고 싶으면 파일 이름의 번호(V1)를 올린다.
        Texture2D existing = AssetDatabase.LoadAssetAtPath<Texture2D>(TextureFolder + "/T_GroundDetailV1.png");
        if (existing != null)
        {
            return existing;
        }
        const int size = 256;
        System.Random random = new System.Random(303);
        float[] values = new float[size * size];
        for (int i = 0; i < values.Length; i++)
        {
            values[i] = 0.5f + ((float)random.NextDouble() - 0.5f) * 0.10f; // 잔 알갱이
        }
        // 작은 자갈: 어두운 그늘 + 한쪽(위)이 살짝 밝은 모양. 대비는 낮게 (눈 피로 규칙)
        for (int pebble = 0; pebble < 260; pebble++)
        {
            int cx = random.Next(size);
            int cy = random.Next(size);
            int radius = random.Next(2, 5);
            float shade = -0.10f - (float)random.NextDouble() * 0.06f;
            for (int dy = -radius; dy <= radius; dy++)
            {
                for (int dx = -radius; dx <= radius; dx++)
                {
                    float distance = Mathf.Sqrt(dx * dx + dy * dy);
                    if (distance > radius)
                    {
                        continue;
                    }
                    float falloff = 1f - distance / radius;
                    float lit = dy > 0 ? 0.05f : -0.02f; // 위쪽이 살짝 밝다
                    values[Wrap(cy + dy, size) * size + Wrap(cx + dx, size)] += (shade + lit) * falloff;
                }
            }
        }
        // 가는 금: 짧고 구불구불한 어두운 선
        for (int crack = 0; crack < 38; crack++)
        {
            float x = random.Next(size);
            float y = random.Next(size);
            float angle = (float)random.NextDouble() * Mathf.PI * 2f;
            int length = random.Next(10, 26);
            for (int step = 0; step < length; step++)
            {
                values[Wrap(Mathf.RoundToInt(y), size) * size + Wrap(Mathf.RoundToInt(x), size)] -= 0.09f;
                angle += ((float)random.NextDouble() - 0.5f) * 0.7f;
                x += Mathf.Cos(angle);
                y += Mathf.Sin(angle);
            }
        }
        // 마른 풀 알갱이: 밝은 짧은 획
        for (int blade = 0; blade < 160; blade++)
        {
            int x = random.Next(size);
            int y = random.Next(size);
            int length = random.Next(3, 7);
            for (int step = 0; step < length; step++)
            {
                values[Wrap(y + step, size) * size + Wrap(x + (step / 3), size)] += 0.07f;
            }
        }
        Color[] pixels = new Color[size * size];
        for (int i = 0; i < pixels.Length; i++)
        {
            float v = Mathf.Clamp(values[i], 0.25f, 0.75f);
            pixels[i] = new Color(v, v, v, 1f);
        }
        return SaveTexture("T_GroundDetailV1", size, size, pixels, false);
    }

    // 가장자리를 넘어가면 반대편으로 돌아온다 (타일이 이어지게)
    private static int Wrap(int value, int size)
    {
        return ((value % size) + size) % size;
    }

    // PNG로 저장하고, 유니티 가져오기 설정(크기 제한, 반복, 투명)을 맞춘다.
    private static Texture2D SaveTexture(string name, int width, int height, Color[] pixels, bool hasAlpha)
    {
        EditorAssetUtility.EnsureFolder(TextureFolder);
        string assetPath = TextureFolder + "/" + name + ".png";

        Texture2D texture = new Texture2D(width, height, TextureFormat.RGBA32, false);
        texture.SetPixels(pixels);
        texture.Apply();
        byte[] png = texture.EncodeToPNG();
        Object.DestroyImmediate(texture);

        // Application.dataPath = 프로젝트의 Assets 폴더 실제 경로. "Assets"를 빼고 이어 붙인다.
        string fullPath = Path.Combine(Application.dataPath, assetPath.Substring("Assets/".Length));
        File.WriteAllBytes(fullPath, png);
        AssetDatabase.ImportAsset(assetPath, ImportAssetOptions.ForceUpdate);

        TextureImporter importer = (TextureImporter)AssetImporter.GetAtPath(assetPath);
        importer.maxTextureSize = 256;                 // CLAUDE.md 용량 규칙: 작은 무늬는 256이면 충분
        importer.wrapMode = hasAlpha ? TextureWrapMode.Clamp : TextureWrapMode.Repeat;
        importer.alphaIsTransparency = hasAlpha;
        importer.textureCompression = TextureImporterCompression.Compressed;
        importer.mipmapEnabled = true;
        importer.SaveAndReimport();

        return AssetDatabase.LoadAssetAtPath<Texture2D>(assetPath);
    }
}
