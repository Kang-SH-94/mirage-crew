// =============================================================================
// CampPropBuilder.cs  (에디터 전용)
// 역할: 캠프 소품 두 가지를 "단순 도형이 아닌" 모양으로 만든다.
//       - 나무 상자: 널빤지 틈, 모서리 덧댄 각목, 쇠 띠, 뚜껑 테
//       - 천 깃발(배너): 처지고 바람에 물결치며, 끝이 해진 천. 앞뒤 양면.
// 붙이는 곳: 어디에도 붙이지 않는다. CampBuilder, ExpeditionMapBuilder가 부른다.
//
// 왜 만들었나: 캠프의 상자는 정육면체, 깃발은 납작한 빨간 상자라 "대충 놓은 도형"으로 보였다 (테스트 지적).
// CLAUDE.md 11번: 소품은 단순 도형을 그대로 쓰지 않는다 (처진 천, 해진 가장자리, 모서리 철띠, 널빤지 틈).
// =============================================================================
using System.Collections.Generic;
using UnityEngine;

public static class CampPropBuilder
{
    /// <summary>
    /// 나무 상자 하나. bottomCenter = 바닥 가운데(월드). 충돌체는 상자 하나로 (상자는 안 뚫림).
    /// </summary>
    public static GameObject BuildCrate(Transform parent, Vector3 bottomCenter, float size, float yaw, TestMapMaterials materials)
    {
        GameObject crate = new GameObject("Crate");
        crate.transform.SetParent(parent, false);
        crate.transform.SetPositionAndRotation(bottomCenter - Vector3.up * 0.01f, Quaternion.Euler(0f, yaw, 0f)); // 땅에 1cm 묻는다
        Transform t = crate.transform;
        float half = size * 0.5f;
        Material iron = EditorAssetUtility.CreateOrLoadLitMaterial("Assets/_Project/Art/Materials/Map/RegionProps", "M_Prop_BlackIron",
            TestMapMaterials.HexColor("#3B3633"), 0.35f, null);
        Material seam = materials.tentShadow; // 널빤지 사이 틈의 어둠 (지역마다 가장 어두운 색)

        // 몸통: 조금 작게 만들고 그 위에 모서리 각목·띠를 덧댄다
        Part(t, "Body", RegionMeshKit.Box(Vector3.one * (size - 0.03f)), materials.crateWood, new Vector3(0f, half, 0f), Quaternion.identity);

        // 널빤지 틈: 네 옆면에 가로줄 두 개 (상자를 널빤지 세 장으로 짠 것처럼)
        Mesh gapX = RegionMeshKit.Box(new Vector3(size - 0.05f, 0.012f, 0.006f));
        for (int row = 1; row <= 2; row++)
        {
            float y = size * row / 3f;
            for (int side = 0; side < 4; side++)
            {
                Quaternion turn = Quaternion.Euler(0f, side * 90f, 0f);
                Part(t, "PlankGap", gapX, seam, turn * new Vector3(0f, 0f, half - 0.012f) + Vector3.up * y, turn);
            }
        }

        // 모서리 각목: 네 세로 모서리에 덧댄 짙은 나무 (상자 틀)
        Mesh post = RegionMeshKit.Box(new Vector3(0.06f, size, 0.06f));
        for (int c = 0; c < 4; c++)
        {
            float sx = (c & 1) == 0 ? -1f : 1f;
            float sz = (c & 2) == 0 ? -1f : 1f;
            Part(t, "CornerPost", post, materials.plankDark, new Vector3(sx * (half - 0.025f), half, sz * (half - 0.025f)), Quaternion.identity);
        }

        // 쇠 띠: 위·아래 두 줄을 네 면에 둘러 박는다
        Mesh band = RegionMeshKit.Box(new Vector3(size + 0.004f, 0.045f, 0.008f));
        float[] bandHeights = { 0.09f * size + 0.02f, size - 0.07f };
        for (int b = 0; b < bandHeights.Length; b++)
        {
            for (int side = 0; side < 4; side++)
            {
                Quaternion turn = Quaternion.Euler(0f, side * 90f, 0f);
                Part(t, "IronBand", band, iron, turn * new Vector3(0f, 0f, half + 0.003f) + Vector3.up * bandHeights[b], turn);
            }
        }

        // 뚜껑: 몸통보다 살짝 넓은 판 + 가운데 틈 한 줄 (두 장을 붙인 뚜껑)
        Part(t, "Lid", RegionMeshKit.Box(new Vector3(size + 0.02f, 0.035f, size + 0.02f)), materials.crateWood, new Vector3(0f, size - 0.005f, 0f), Quaternion.identity);
        Part(t, "LidGap", RegionMeshKit.Box(new Vector3(size, 0.004f, 0.01f)), seam, new Vector3(0f, size + 0.014f, 0f), Quaternion.identity);

        BoxCollider body = crate.AddComponent<BoxCollider>();
        body.center = new Vector3(0f, half, 0f);
        body.size = Vector3.one * size;
        return crate;
    }

    /// <summary>
    /// 깃대에 매단 천 깃발. attach = 깃대 쪽 윗모서리(로컬), 천은 +X 쪽으로 뻗는다.
    /// 바람에 물결치고, 끝으로 갈수록 처지며, 아래 끝과 바깥 끝이 해져 있다. 양면이라 뒤에서 봐도 비지 않는다.
    /// </summary>
    public static GameObject BuildBanner(Transform parent, string name, Vector3 attach, float width, float height, Material cloth, int seed)
    {
        Mesh mesh = GetBannerMesh("Banner_" + Mathf.RoundToInt(width * 100f) + "x" + Mathf.RoundToInt(height * 100f) + "_" + seed, width, height, seed);
        GameObject banner = new GameObject(name);
        banner.transform.SetParent(parent, false);
        banner.transform.localPosition = attach;
        banner.AddComponent<MeshFilter>().sharedMesh = mesh;
        MeshRenderer renderer = banner.AddComponent<MeshRenderer>();
        renderer.sharedMaterial = cloth;
        return banner; // 천은 뚫림 (충돌체 없음)
    }

    private static Mesh GetBannerMesh(string name, float width, float height, int seed)
    {
        const int columns = 10;
        const int rows = 6;
        System.Random random = new System.Random(seed);
        // 아래 끝 해짐: 칸마다 조금씩 다른 길이
        float[] fray = new float[columns + 1];
        for (int x = 0; x <= columns; x++)
        {
            fray[x] = (float)random.NextDouble() * 0.07f * height + (x == columns ? 0.12f * height : 0f);
        }

        // 앞면 점
        Vector3[,] grid = new Vector3[columns + 1, rows + 1];
        for (int x = 0; x <= columns; x++)
        {
            float u = x / (float)columns;
            for (int y = 0; y <= rows; y++)
            {
                float v = y / (float)rows; // 0 = 위, 1 = 아래
                float px = u * width * (1f - 0.04f * v);                         // 아래쪽이 깃대 쪽으로 살짝 모인다
                float py = -v * height - 0.12f * height * u * u;                 // 끝으로 갈수록 처진다
                if (y == rows)
                {
                    py += fray[x];                                               // 해진 아래 끝 (짧게 뜯긴 곳)
                }
                float pz = Mathf.Sin(u * Mathf.PI * 1.6f + v * 0.6f) * 0.07f * u; // 바람 물결. 깃대 쪽은 고정
                grid[x, y] = new Vector3(px, py, pz);
            }
        }

        List<Vector3> vertices = new List<Vector3>();
        List<Vector2> uvs = new List<Vector2>();
        List<int> front = new List<int>();
        List<int> back = new List<int>();
        // 앞면과 뒷면은 점을 따로 둔다 (같은 점을 쓰면 법선이 0이 되어 이상하게 빛난다 — CLAUDE.md 11번)
        for (int side = 0; side < 2; side++)
        {
            int start = vertices.Count;
            for (int x = 0; x <= columns; x++)
            {
                for (int y = 0; y <= rows; y++)
                {
                    vertices.Add(grid[x, y]);
                    uvs.Add(new Vector2(x / (float)columns * width, 1f - y / (float)rows * height));
                }
            }
            for (int x = 0; x < columns; x++)
            {
                for (int y = 0; y < rows; y++)
                {
                    int a = start + x * (rows + 1) + y;
                    int b = a + rows + 1;
                    if (side == 0)
                    {
                        front.Add(a); front.Add(b); front.Add(a + 1);
                        front.Add(b); front.Add(b + 1); front.Add(a + 1);
                    }
                    else
                    {
                        back.Add(a); back.Add(a + 1); back.Add(b);
                        back.Add(b); back.Add(a + 1); back.Add(b + 1);
                    }
                }
            }
        }

        Mesh mesh = new Mesh();
        mesh.name = name;
        mesh.SetVertices(vertices);
        mesh.SetUVs(0, uvs);
        List<int> all = new List<int>(front);
        all.AddRange(back);
        mesh.SetTriangles(all, 0);
        mesh.RecalculateNormals(); // 앞·뒤 점이 따로라 각 면이 자기 쪽 법선을 갖는다
        mesh.RecalculateBounds();
        mesh.RecalculateTangents();
        return RegionMeshKit.SaveMesh(mesh);
    }

    /// <summary>
    /// 눕혀 펼친 천 한 장(차양, 깔개). 가운데(localPosition) 기준으로 X = 폭, Z = 깊이.
    /// sag = 양옆 끝(X 방향)을 잡아 둘 때 가운데가 처지는 깊이(m). 깔개는 0.
    /// 앞 끝(-Z)은 해져 들쭉날쭉하고, 천 결이 살짝 물결친다. 양면이라 아래에서 봐도 비지 않는다.
    /// </summary>
    public static GameObject BuildClothSheet(Transform parent, string name, Vector3 localPosition, Quaternion localRotation,
        float width, float depth, float sag, Material cloth, int seed)
    {
        string meshName = "Sheet_" + Mathf.RoundToInt(width * 100f) + "x" + Mathf.RoundToInt(depth * 100f)
            + "_s" + Mathf.RoundToInt(sag * 100f) + "_" + seed;
        Mesh mesh = GetClothSheetMesh(meshName, width, depth, sag, seed);
        GameObject sheet = new GameObject(name);
        sheet.transform.SetParent(parent, false);
        sheet.transform.localPosition = localPosition;
        sheet.transform.localRotation = localRotation;
        sheet.AddComponent<MeshFilter>().sharedMesh = mesh;
        sheet.AddComponent<MeshRenderer>().sharedMaterial = cloth;
        return sheet; // 천은 뚫림 (충돌체 없음)
    }

    private static Mesh GetClothSheetMesh(string name, float width, float depth, float sag, int seed)
    {
        const int columns = 10; // X 방향 칸
        const int rows = 6;     // Z 방향 칸
        System.Random random = new System.Random(seed);
        // 앞 끝(-Z) 해짐: 칸마다 조금씩 짧게 뜯겨 나간 길이
        float[] fray = new float[columns + 1];
        for (int x = 0; x <= columns; x++)
        {
            fray[x] = (float)random.NextDouble() * 0.08f * depth;
        }

        Vector3[,] grid = new Vector3[columns + 1, rows + 1];
        for (int x = 0; x <= columns; x++)
        {
            float u = x / (float)columns;          // 0 = 왼쪽 끝, 1 = 오른쪽 끝
            float across = 2f * u - 1f;            // -1 ~ 1
            for (int z = 0; z <= rows; z++)
            {
                float v = z / (float)rows;         // 0 = 앞 끝(-Z), 1 = 뒤 끝(+Z)
                float pz = (v - 0.5f) * depth;
                if (z == 0)
                {
                    pz += fray[x];                 // 해진 앞 끝
                }
                // 양옆에서 잡힌 천은 가운데가 처진다 (끝 0, 가운데 sag). 앞 끝은 받침이 없어 조금 더 처진다.
                float py = -sag * (1f - across * across) * (1f + 0.4f * (1f - v));
                // 잔물결: 천이 판처럼 딱 펴져 보이지 않게 아주 얕게
                py += Mathf.Sin(u * 9.1f + v * 5.3f + seed) * 0.008f;
                grid[x, z] = new Vector3(across * width * 0.5f, py, pz);
            }
        }

        List<Vector3> vertices = new List<Vector3>();
        List<Vector2> uvs = new List<Vector2>();
        List<int> triangles = new List<int>();
        // 윗면과 아랫면은 점을 따로 둔다 (같은 점을 쓰면 법선이 0이 되어 이상하게 빛난다 — CLAUDE.md 11번)
        for (int side = 0; side < 2; side++)
        {
            int start = vertices.Count;
            for (int x = 0; x <= columns; x++)
            {
                for (int z = 0; z <= rows; z++)
                {
                    vertices.Add(grid[x, z]);
                    uvs.Add(new Vector2(x / (float)columns * width, z / (float)rows * depth));
                }
            }
            for (int x = 0; x < columns; x++)
            {
                for (int z = 0; z < rows; z++)
                {
                    int a = start + x * (rows + 1) + z;
                    int b = a + rows + 1;
                    if (side == 0)
                    {
                        // 윗면 (+Y를 본다)
                        triangles.Add(a); triangles.Add(a + 1); triangles.Add(b);
                        triangles.Add(b); triangles.Add(a + 1); triangles.Add(b + 1);
                    }
                    else
                    {
                        // 아랫면 (-Y를 본다)
                        triangles.Add(a); triangles.Add(b); triangles.Add(a + 1);
                        triangles.Add(b); triangles.Add(b + 1); triangles.Add(a + 1);
                    }
                }
            }
        }

        Mesh mesh = new Mesh();
        mesh.name = name;
        mesh.SetVertices(vertices);
        mesh.SetUVs(0, uvs);
        mesh.SetTriangles(triangles, 0);
        mesh.RecalculateNormals();
        mesh.RecalculateBounds();
        mesh.RecalculateTangents();
        return RegionMeshKit.SaveMesh(mesh);
    }

    private static void Part(Transform parent, string name, Mesh mesh, Material material, Vector3 localPosition, Quaternion localRotation)
    {
        GameObject part = new GameObject(name);
        part.transform.SetParent(parent, false);
        part.transform.localPosition = localPosition;
        part.transform.localRotation = localRotation;
        part.AddComponent<MeshFilter>().sharedMesh = mesh;
        part.AddComponent<MeshRenderer>().sharedMaterial = material;
    }
}
