// =============================================================================
// RegionTextureImporter.cs  (에디터 전용)
// 역할: Art/Textures/Regions 폴더의 사진 질감(CC0)을 들여올 때 설정을 자동으로 맞춘다.
//       albedo.jpg = 색, normal.jpg = 울퉁불퉁함(노멀맵), ao.jpg = 틈새 그늘(색이 아닌 데이터).
// 붙이는 곳: 어디에도 붙이지 않는다. 유니티가 텍스처를 들여올 때 스스로 부른다 (AssetPostprocessor).
//
// 왜 이렇게 하나:
//   - 노멀맵을 일반 그림으로 들여오면 빛이 엉뚱하게 비친다. 이름(normal)을 보고 노멀맵으로 표시한다.
//   - ao는 색이 아니라 "얼마나 그늘졌는지" 숫자라서 sRGB(색 보정)를 끈다.
//   - 이 폴더의 .meta 파일은 git에 올리지 않는다(.gitignore). 각 PC에서 처음 들여올 때 이 설정이 적용되고,
//     머티리얼도 Build Test Map이 각 PC에서 새로 만들기 때문에 서로 어긋날 일이 없다.
//   - 최대 크기 1024 (CLAUDE.md 1번 용량 규칙), 고품질 압축(BC7)으로 설치 용량을 줄인다.
// =============================================================================
using UnityEditor;
using UnityEngine;

public class RegionTextureImporter : AssetPostprocessor
{
    private const string RegionFolder = "Assets/_Project/Art/Textures/Regions/";

    private void OnPreprocessTexture()
    {
        if (!assetPath.StartsWith(RegionFolder))
        {
            return;
        }

        TextureImporter importer = (TextureImporter)assetImporter;
        string fileName = System.IO.Path.GetFileNameWithoutExtension(assetPath);

        importer.maxTextureSize = 1024;
        importer.mipmapEnabled = true;
        importer.wrapMode = TextureWrapMode.Repeat; // 땅·바위에 반복해서 깔린다
        importer.anisoLevel = 4;                    // 비스듬히 보는 땅이 흐려지지 않게 (비용은 아주 작다)
        importer.textureCompression = TextureImporterCompression.CompressedHQ;

        if (fileName == "normal")
        {
            importer.textureType = TextureImporterType.NormalMap;
        }
        else if (fileName == "ao")
        {
            importer.textureType = TextureImporterType.Default;
            importer.sRGBTexture = false;
            importer.maxTextureSize = 512; // 그늘은 흐릿해도 티가 안 나서 작게
        }
        else
        {
            importer.textureType = TextureImporterType.Default;
            importer.sRGBTexture = true;
        }
    }
}
