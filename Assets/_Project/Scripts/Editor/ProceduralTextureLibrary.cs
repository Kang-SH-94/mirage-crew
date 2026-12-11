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
