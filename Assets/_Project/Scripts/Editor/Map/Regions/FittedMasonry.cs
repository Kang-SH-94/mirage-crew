// =============================================================================
// FittedMasonry.cs  (에디터 전용)
// 역할: "다듬어 맞춘 돌쌓기" 메시를 만든다. 벽 한 토막(여러 단의 돌) 또는 돌판 바닥을 메시 하나로 묶는다.
//       돌 하나는 모서리를 모따기한(깎은) 상자라서 줄눈에 빛이 걸리고, 줄눈은 0.03m로 좁고 일정하다.
//       위아래 줄눈은 엇갈리고, 몇 장은 살짝 들어가거나 모서리가 이 빠진다.
// 붙이는 곳: 어디에도 붙이지 않는다. RuinsCompoundBuilder가 부른다.
//
// 왜 메시 하나로: 돌 수백 개를 오브젝트로 두면 그리기 호출이 너무 늘어난다. 벽 토막 하나 = 메시 하나 = 호출 하나 (성능 규칙).
//   벽 뒤에 어두운 심벽(속 채움)을 같이 만들어, 줄눈 틈으로 빈 속이 비어 보이지 않게 한다 (지적: "그냥 블록이 쌓여 있는 것 같다").
// 면 방향: 모든 다각형을 "상자 중심에서 바깥쪽"으로 맞춘다 (볼록한 모양이라 법선 방향 검사로 감는 방향을 바로잡는다).
// UV: 4m에 한 번 (RegionMeshKit와 같은 규칙), 면의 가장 큰 축 기준 평면 투영.
// =============================================================================
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

public static class FittedMasonry
{
    public const float CourseHeight = 1.2f;   // 돌 한 단 높이 (대원 키의 반을 조금 넘는다)
    public const float JointWidth = 0.03f;    // 줄눈
    private const float Chamfer = 0.045f;     // 모서리 깎는 크기
    private const float UvPerMeter = 0.25f;

    /// <summary>
    /// 벽 한 토막 메시 (지역 좌표, 토막 왼쪽 아래 가운데가 원점이 아니라 "길이 가운데, 두께 가운데, 바닥"이 원점).
    /// length: 길이(x 방향), height: 높이, thickness: 두께(z 방향). ruin: 위 두 단에서 돌이 빠질 확률 0~1.
    /// </summary>
    public static Mesh Wall(string name, float length, float height, float thickness, int seed, float ruin)
    {
        System.Random rng = new System.Random(seed);
        MeshBuilder b = new MeshBuilder();
        int courses = Mathf.Max(1, Mathf.FloorToInt(height / CourseHeight));
        float ch = height / courses;
        // 심벽: 돌 뒤를 채우는 어두운 속 (줄눈·이 빠진 자리로 빈 속이 보이지 않게). 무너진 윗단 아래까지만.
        b.AddBox(new Vector3(0f, (ch * Mathf.Max(1, courses - 2)) * 0.5f, 0f),
            new Vector3(length - 0.02f, ch * Mathf.Max(1, courses - 2) - 0.02f, thickness * 0.7f), 0f);
        for (int c = 0; c < courses; c++)
        {
            float pos = -length * 0.5f - ((c % 2 == 0) ? 0f : 1.3f); // 홀수 단은 1.3m 엇갈려 시작
            float[] lengths = { 2.4f, 2.8f, 3.2f, 3.6f };
            while (pos < length * 0.5f - 0.01f)
            {
                float w = lengths[rng.Next(lengths.Length)];
                float a = Mathf.Max(pos, -length * 0.5f), e = Mathf.Min(pos + w, length * 0.5f);
                pos += w;
                if (e - a < 0.4f) { continue; }
                if (ruin > 0f && c >= courses - 2 && rng.NextDouble() < ruin) { continue; } // 무너져 빠진 돌
                float inset = (rng.Next(5) == 0) ? (rng.Next(2) == 0 ? 0.03f : -0.03f) : 0f; // 몇 장은 살짝 들어가거나 나옴
                bool chipped = c == courses - 1 && rng.Next(3) == 0;
                Vector3 center = new Vector3((a + e) * 0.5f, ch * (c + 0.5f), inset);
                Vector3 size = new Vector3(e - a - JointWidth, ch - JointWidth, thickness);
                b.AddBox(center, size, chipped ? 0.35f : 0f);
            }
        }
        return b.ToMesh(name);
    }

    /// <summary>돌판 바닥 메시 (가운데가 원점, 윗면이 y = 0.02 + 판 두께). 판 사이 줄눈에 어두운 깔개가 보인다. 일부 판은 빠지거나 높이가 다르다.</summary>
    public static Mesh Floor(string name, float sizeX, float sizeZ, int seed, float tile)
    {
        System.Random rng = new System.Random(seed);
        MeshBuilder b = new MeshBuilder();
        b.AddBox(new Vector3(0f, 0.03f, 0f), new Vector3(sizeX, 0.06f, sizeZ), 0f); // 어두운 깔개 (줄눈 밑)
        int nx = Mathf.Max(1, Mathf.RoundToInt(sizeX / tile)), nz = Mathf.Max(1, Mathf.RoundToInt(sizeZ / tile));
        float sx = sizeX / nx, sz = sizeZ / nz;
        for (int i = 0; i < nx; i++)
        {
            for (int j = 0; j < nz; j++)
            {
                if (rng.NextDouble() < 0.06) { continue; } // 깨져 빠진 판 (깔개가 보인다)
                float lift = (float)(rng.NextDouble() - 0.5) * 0.02f;
                Vector3 center = new Vector3(-sizeX * 0.5f + (i + 0.5f) * sx, 0.06f + 0.06f + lift, -sizeZ * 0.5f + (j + 0.5f) * sz);
                b.AddBox(center, new Vector3(sx - 0.05f, 0.12f, sz - 0.05f), 0f);
            }
        }
        return b.ToMesh(name);
    }

    // ---------------------------------------------------------------- 메시 모으개
    private class MeshBuilder
    {
        private readonly List<Vector3> vertices = new List<Vector3>();
        private readonly List<Vector2> uvs = new List<Vector2>();
        private readonly List<int> triangles = new List<int>();

        /// <summary>모따기한 상자 하나. notch &gt; 0이면 위쪽 한 모서리를 이 빠뜨린다(꼭짓점 하나를 안쪽으로 당김).</summary>
        public void AddBox(Vector3 center, Vector3 size, float notch)
        {
            Vector3 h = size * 0.5f;
            float c = Mathf.Min(Chamfer, Mathf.Min(h.x, Mathf.Min(h.y, h.z)) * 0.5f);
            // 모서리 8개마다 세 점: 각 면 위의 점 (면에서 c만큼 안쪽으로 들어간 사각형의 꼭짓점)
            Vector3[,] corner = new Vector3[8, 3];
            for (int i = 0; i < 8; i++)
            {
                float sx = (i & 1) == 0 ? -1f : 1f, sy = (i & 2) == 0 ? -1f : 1f, sz = (i & 4) == 0 ? -1f : 1f;
                corner[i, 0] = center + new Vector3(sx * h.x, sy * (h.y - c), sz * (h.z - c)); // x 면 위
                corner[i, 1] = center + new Vector3(sx * (h.x - c), sy * h.y, sz * (h.z - c)); // y 면 위
                corner[i, 2] = center + new Vector3(sx * (h.x - c), sy * (h.y - c), sz * h.z); // z 면 위
                if (notch > 0f && sy > 0f && sx > 0f && sz > 0f)
                {
                    // 이 빠진 귀퉁이: 위·앞·오른쪽 꼭짓점을 안쪽·아래로 당긴다
                    Vector3 pull = new Vector3(-notch, -notch * 0.6f, -notch * 0.5f);
                    corner[i, 0] += pull; corner[i, 1] += pull; corner[i, 2] += pull;
                }
            }
            // 면 6개 (각 면의 모서리 4개의 해당 점)
            for (int axis = 0; axis < 3; axis++)
            {
                for (int side = 0; side < 2; side++)
                {
                    int[] idx = FaceCorners(axis, side);
                    AddPoly(center, corner[idx[0], axis], corner[idx[1], axis], corner[idx[2], axis], corner[idx[3], axis]);
                }
            }
            // 모서리(변) 12개: 서로 이웃한 두 면 사이의 띠
            for (int i = 0; i < 8; i++)
            {
                for (int axis = 0; axis < 3; axis++)
                {
                    int j = i ^ (1 << axis); // 이 축 방향 이웃 모서리
                    if (j < i) { continue; }
                    for (int other = 0; other < 3; other++)
                    {
                        if (other == axis) { continue; }
                        int third = 3 - axis - other;
                        // 변은 axis 방향으로 뻗고, 두 면은 other와 third 면이다. other < third일 때만 한 번 만든다.
                        if (other > third) { continue; }
                        AddPoly(center, corner[i, other], corner[j, other], corner[j, third], corner[i, third]);
                    }
                }
            }
            // 모서리(꼭짓점) 8개: 세 점의 삼각형
            for (int i = 0; i < 8; i++)
            {
                AddPoly(center, corner[i, 0], corner[i, 1], corner[i, 2]);
            }
        }

        // 한 축의 한 면을 이루는 모서리 4개 번호 (나머지 두 축의 부호를 돌며)
        private static int[] FaceCorners(int axis, int side)
        {
            int bit = 1 << axis;
            List<int> list = new List<int>();
            for (int i = 0; i < 8; i++)
            {
                if (((i & bit) != 0) == (side == 1)) { list.Add(i); }
            }
            // 순서는 AddPoly가 바깥 방향으로 바로잡으므로 사각형 한 바퀴 순서만 맞추면 된다: 0,1,3,2 식으로 돈다
            return new[] { list[0], list[1], list[3], list[2] };
        }

        // 다각형 한 장 (3 또는 4 점). 앞면이 상자 중심에서 바깥을 보게 감는 방향을 바로잡는다.
        // 유니티 앞면: Cross(b-a, c-a)가 바깥을 보는 방향.
        private void AddPoly(Vector3 boxCenter, params Vector3[] p)
        {
            Vector3 normal = Vector3.Cross(p[1] - p[0], p[2] - p[0]);
            Vector3 centroid = Vector3.zero;
            for (int i = 0; i < p.Length; i++) { centroid += p[i]; }
            centroid /= p.Length;
            if (Vector3.Dot(normal, centroid - boxCenter) < 0f)
            {
                System.Array.Reverse(p);
                normal = -normal;
            }
            // 평면 투영 UV: 법선의 가장 큰 축을 버리고 나머지 둘을 쓴다
            Vector3 an = new Vector3(Mathf.Abs(normal.x), Mathf.Abs(normal.y), Mathf.Abs(normal.z));
            int start = vertices.Count;
            for (int i = 0; i < p.Length; i++)
            {
                vertices.Add(p[i]);
                Vector2 uv;
                if (an.x >= an.y && an.x >= an.z) { uv = new Vector2(p[i].z, p[i].y); }
                else if (an.y >= an.z) { uv = new Vector2(p[i].x, p[i].z); }
                else { uv = new Vector2(p[i].x, p[i].y); }
                uvs.Add(uv * UvPerMeter);
            }
            for (int i = 1; i < p.Length - 1; i++)
            {
                triangles.Add(start); triangles.Add(start + i); triangles.Add(start + i + 1);
            }
        }

        public Mesh ToMesh(string name)
        {
            Mesh mesh = new Mesh { name = name, indexFormat = IndexFormat.UInt32 };
            mesh.SetVertices(vertices);
            mesh.SetUVs(0, uvs);
            mesh.SetTriangles(triangles, 0);
            mesh.RecalculateNormals();
            mesh.RecalculateTangents();
            mesh.RecalculateBounds();
            return RegionMeshKit.SaveMesh(mesh);
        }
    }
}
