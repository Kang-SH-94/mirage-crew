// =============================================================================
// AmbientShadeParts.cs  (에디터 전용)
// 역할: 여러 칸(서브메시)으로 나눈 굴 메시를 칸마다 따로 그리는 조각으로 나누고,
//       조각마다 "받는 주변광 비율"(AmbientShade)을 붙인다. 모든 조각은 같은 바위 재질을 쓴다.
// 붙이는 곳: 어디에도 붙이지 않는다. PassageMouthBuilder, PassageMouthDeepBend가 부른다.
//
// 왜: 주변광 비율은 그리는 물체(Renderer) 하나에 하나만 줄 수 있다. 굴 입구에서 안쪽으로 점점 어두워지려면
//   깊이별로 물체가 따로 있어야 한다. 충돌체는 원래 한 덩어리 메시 그대로 둔다 (걷는 느낌은 같다).
// CLAUDE.md 11번: 어둠은 검은 판이나 어둡게 칠한 재질이 아니라 빛(그림자, 주변광 가림, 안개)으로 만든다.
// =============================================================================
using UnityEngine;

public static class AmbientShadeParts
{
    /// <summary>
    /// body 아래에 칸마다 조각을 만든다. fractions[i] = i번 칸이 받는 주변광 비율 (1이면 AmbientShade를 붙이지 않는다).
    /// body에는 그리는 부품(MeshRenderer)을 두지 않는다.
    /// </summary>
    public static void Build(Transform body, Mesh mesh, Material material, float[] fractions)
    {
        for (int i = 0; i < mesh.subMeshCount && i < fractions.Length; i++)
        {
            int[] triangles = mesh.GetTriangles(i);
            if (triangles.Length == 0)
            {
                continue; // 이 굴에는 없는 칸 (예: 떠나는 굴의 끝 칸)
            }
            // 점 목록은 원본을 그대로 복사하고 삼각형만 이 칸 것만 남긴다 (점 수천 개라 용량 부담이 작다)
            Mesh part = Object.Instantiate(mesh);
            part.name = mesh.name + "_Ambient" + i;
            part.subMeshCount = 1;
            part.SetTriangles(triangles, 0);
            part.RecalculateBounds();
            part = EditorAssetUtility.SaveOrLoadMesh(ProceduralMeshLibrary.MeshFolder, part);

            GameObject piece = new GameObject("Ambient" + Mathf.RoundToInt(fractions[i] * 100f));
            piece.transform.SetParent(body, false);
            piece.AddComponent<MeshFilter>().sharedMesh = part;
            piece.AddComponent<MeshRenderer>().sharedMaterial = material;
            if (fractions[i] < 0.999f)
            {
                piece.AddComponent<AmbientShade>().SetFraction(fractions[i]);
            }
        }
    }
}
