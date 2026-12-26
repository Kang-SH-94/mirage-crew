// =============================================================================
// GroundSurfaceClip.cs  (에디터 전용)
// 역할: 넓은 맵의 땅 조각 메시를 만들면서, 풀밭·흙길·바위 같은 땅 재질의 경계를 1m 칸 모양이 아니라
//       구불구불한 자연스러운 선으로 자른다. 경계가 지나가는 칸만 그 선을 따라 삼각형을 잘라 나눈다.
// 붙이는 곳: 어디에도 붙이지 않는다. WideCanyonRegionBuilder·WideRuinsRegionBuilder의 BuildGround와
//          테마 맵(소금 평원·포자 늪·광산)이 쓰는 WideRegionKit.BuildGround가 부른다.
//
// 왜 만들었나 (2026-12-13 테스트: "너무 직사각형 형태의 마감이야"): 예전에는 1m 칸마다 가운데 한 점으로 재질을 골라서
//   흙길 가장자리가 계단 모양, 비탈 바위가 네모 타일로 보였다.
//
// 어떻게: 재질마다 "경계 함수"를 준다. 값이 0보다 크면 그 재질, 0이면 정확히 경계다 (예: 흙길 = 길 폭 + 잡음 - 길까지 거리).
//   칸의 삼각형을 경계 함수가 0인 선에서 잘라(Sutherland-Hodgman 자르기, 아래 Split) 안쪽은 그 재질, 바깥은 다음 재질로 넘긴다.
//   잡음을 경계 함수에 넣어 두면 선이 저절로 구불거린다. 경계가 없는 칸은 예전처럼 삼각형 두 개 그대로라 점 수가 거의 늘지 않는다.
// 성능: 맵을 만들 때 한 번만 돈다. 늘어나는 삼각형은 경계 칸뿐이다 (조각당 수백 개).
// =============================================================================
using System.Collections.Generic;
using UnityEngine;

public static class GroundSurfaceClip
{
    /// <summary>재질 하나의 경계: kind = 재질 번호(materials 순서), field(x, z) > 0 이면 그 재질.</summary>
    public struct Layer
    {
        public int kind;
        public System.Func<float, float, float> field;

        public Layer(int kind, System.Func<float, float, float> field)
        {
            this.kind = kind;
            this.field = field;
        }
    }

    /// <summary>
    /// 땅 조각 하나. (startX, startZ)부터 cells x cells 칸, 칸 크기 step. layers는 앞의 것이 먼저 이긴다
    /// (예: 바위 → 흙길 순서면 가파른 길은 바위). 어느 층에도 안 들어가는 곳은 재질 0 (풀밭).
    /// skipCell(칸 가운데 x, z)이 true인 칸은 비운다 (다른 땅이 덮는 곳). 남은 칸이 없으면 null.
    /// steepKind(무게중심 x, z, 세모 면 법선)가 0 이상을 돌려주면 그 세모는 자르지 않고 통째로 그 재질이다
    /// (계단 벽처럼 세모 자체가 가파른 곳: 높이 공식 법선은 벽 위 가장자리에서 평평하게 읽혀 벽 면에 길 재질이 박혔다).
    /// flatDiagonal이 true면 칸을 나눌 대각선을 두 끝 높이 차가 작은 쪽으로 고른다 (가파른 벽 가장자리가 톱니처럼 안 보이게).
    /// 점 위치는 조각 기준(조각 오브젝트를 (startX, 0, startZ)에 놓는다), UV는 월드 기준이라 조각끼리 무늬가 이어진다.
    /// </summary>
    public static Mesh BuildChunk(string name, float startX, float startZ, int cells, float step, int kindCount,
        System.Func<float, float, float> height, System.Func<float, float, Vector3> normal, Layer[] layers, float uvPerMeter,
        System.Func<float, float, bool> skipCell = null,
        System.Func<float, float, Vector3, int> steepKind = null, bool flatDiagonal = false)
    {
        List<Vector3> vertices = new List<Vector3>();
        List<Vector3> normals = new List<Vector3>();
        List<Vector2> uvs = new List<Vector2>();
        Dictionary<long, int> indexOfPoint = new Dictionary<long, int>();
        List<int>[] triangles = new List<int>[kindCount];
        for (int k = 0; k < kindCount; k++)
        {
            triangles[k] = new List<int>();
        }

        List<Vector2> remaining = new List<Vector2>(8);
        List<Vector2> inside = new List<Vector2>(8);
        List<Vector2> outside = new List<Vector2>(8);
        for (int iz = 0; iz < cells; iz++)
        {
            for (int ix = 0; ix < cells; ix++)
            {
                float x0 = startX + ix * step, z0 = startZ + iz * step, x1 = x0 + step, z1 = z0 + step;
                if (skipCell != null && skipCell(x0 + step * 0.5f, z0 + step * 0.5f))
                {
                    continue;
                }
                // 위에서 봤을 때 시계 방향 = 앞면이 위를 본다 (예전 BuildGround와 같은 감김)
                bool splitOtherWay = flatDiagonal
                    && Mathf.Abs(height(x1, z0) - height(x0, z1)) < Mathf.Abs(height(x0, z0) - height(x1, z1));
                if (splitOtherWay)
                {
                    AddTriangle(new Vector2(x0, z0), new Vector2(x0, z1), new Vector2(x1, z0));
                    AddTriangle(new Vector2(x1, z0), new Vector2(x0, z1), new Vector2(x1, z1));
                }
                else
                {
                    AddTriangle(new Vector2(x0, z0), new Vector2(x1, z1), new Vector2(x1, z0));
                    AddTriangle(new Vector2(x0, z0), new Vector2(x0, z1), new Vector2(x1, z1));
                }
            }
        }

        // 아래 세 함수는 "지역 함수"(함수 안의 함수)다. 위의 목록들(vertices, triangles ...)을 그대로 같이 쓰려고 이렇게 뒀다.
        // AddTriangle: 삼각형 하나를 층마다 잘라 재질별로 나눈다.
        void AddTriangle(Vector2 a, Vector2 b, Vector2 c)
        {
            remaining.Clear();
            remaining.Add(a); remaining.Add(b); remaining.Add(c);
            if (steepKind != null)
            {
                // 세모 면 자체의 기울기로 가파른 곳을 먼저 고른다 (벽 면은 모양 그대로가 재질 경계라 자를 필요가 없다)
                Vector3 pa = new Vector3(a.x, height(a.x, a.y), a.y);
                Vector3 pb = new Vector3(b.x, height(b.x, b.y), b.y);
                Vector3 pc = new Vector3(c.x, height(c.x, c.y), c.y);
                Vector3 face = Vector3.Cross(pb - pa, pc - pa).normalized;
                if (face.y < 0f)
                {
                    face = -face;
                }
                Vector2 center = (a + b + c) / 3f;
                int steep = steepKind(center.x, center.y, face);
                if (steep >= 0)
                {
                    Emit(remaining, steep);
                    return;
                }
            }
            for (int l = 0; l < layers.Length && remaining.Count >= 3; l++)
            {
                Split(remaining, layers[l].field, inside, outside);
                Emit(inside, layers[l].kind);
                remaining.Clear();
                remaining.AddRange(outside);
            }
            Emit(remaining, 0);
        }

        // 볼록 다각형을 부채꼴 삼각형으로 (감김 방향은 그대로 유지된다)
        void Emit(List<Vector2> polygon, int kind)
        {
            if (polygon.Count < 3)
            {
                return;
            }
            int first = IndexOf(polygon[0]);
            for (int i = 1; i + 1 < polygon.Count; i++)
            {
                int second = IndexOf(polygon[i]);
                int third = IndexOf(polygon[i + 1]);
                if (first == second || second == third || first == third)
                {
                    continue; // 경계가 꼭짓점을 지나 넓이 0이 된 조각
                }
                triangles[kind].Add(first);
                triangles[kind].Add(second);
                triangles[kind].Add(third);
            }
        }

        // 같은 자리(1mm 단위)의 점은 하나로 합친다: 이웃 삼각형이 점을 같이 써서 틈·이음매가 없다
        int IndexOf(Vector2 p)
        {
            long key = ((long)Mathf.RoundToInt(p.x * 1000f) << 32) ^ (uint)Mathf.RoundToInt(p.y * 1000f);
            if (indexOfPoint.TryGetValue(key, out int index))
            {
                return index;
            }
            index = vertices.Count;
            vertices.Add(new Vector3(p.x - startX, height(p.x, p.y), p.y - startZ));
            normals.Add(normal(p.x, p.y));
            uvs.Add(p * uvPerMeter);
            indexOfPoint.Add(key, index);
            return index;
        }

        if (vertices.Count == 0)
        {
            return null;
        }
        Mesh mesh = new Mesh { name = name };
        mesh.indexFormat = UnityEngine.Rendering.IndexFormat.UInt32; // 경계 칸이 잘리면 점이 65535개를 넘을 수 있다
        mesh.SetVertices(vertices);
        mesh.SetNormals(normals);
        mesh.SetUVs(0, uvs);
        mesh.subMeshCount = kindCount;
        for (int k = 0; k < kindCount; k++)
        {
            mesh.SetTriangles(triangles[k], k);
        }
        mesh.RecalculateTangents();
        mesh.RecalculateBounds();
        return mesh;
    }

    /// <summary>
    /// 볼록 다각형을 field = 0 선으로 두 쪽으로 자른다 (Sutherland-Hodgman). 변 위의 경계점은 두 끝 값으로 비례해 찾는다.
    /// 두 쪽 모두 원래 감김 방향을 지킨다.
    /// </summary>
    public static void Split(List<Vector2> polygon, System.Func<float, float, float> field, List<Vector2> inside, List<Vector2> outside)
    {
        inside.Clear();
        outside.Clear();
        int count = polygon.Count;
        for (int i = 0; i < count; i++)
        {
            Vector2 current = polygon[i];
            Vector2 next = polygon[(i + 1) % count];
            float a = field(current.x, current.y);
            float b = field(next.x, next.y);
            if (a > 0f)
            {
                inside.Add(current);
            }
            else
            {
                outside.Add(current);
            }
            if ((a > 0f) != (b > 0f))
            {
                float t = a / (a - b); // a와 b의 부호가 달라 분모는 0이 아니다
                Vector2 crossing = Vector2.Lerp(current, next, t);
                inside.Add(crossing);
                outside.Add(crossing);
            }
        }
    }

    /// <summary>경계를 구불거리게 하는 잡음 (-1 ~ 1 쯤). 큰 굽이 + 작은 굽이 두 겹. seed로 재질마다 다른 무늬.</summary>
    public static float EdgeNoise(float x, float z, float seed)
    {
        float big = Mathf.PerlinNoise(x * 0.31f + seed, z * 0.31f + seed * 1.7f) - 0.5f;
        float small = Mathf.PerlinNoise(x * 1.37f + seed * 2.3f, z * 1.37f - seed) - 0.5f;
        return big * 1.6f + small * 0.6f;
    }
}
