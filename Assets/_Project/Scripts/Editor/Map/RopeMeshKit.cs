// =============================================================================
// RopeMeshKit.cs  (에디터 전용)
// 역할: 중심선(점 목록)을 따라 "세 가닥을 꼰 밧줄" 메시를 만든다. 가닥 세 개가 중심선 둘레를 나선으로 돌아
//       덩어리 하나가 아니라 밧줄로 읽힌다. 여러 줄(감김, 매듭, 늘어진 끝)을 메시 하나에 모아 그리기 호출을 줄인다.
// 붙이는 곳: 어디에도 붙이지 않는다. FenceBuilder.BigKnot(매듭 울타리의 큰 매듭)이 부른다.
//
// 왜 만들었나 (2026-12-13 테스트: "매듭이라는 게 아직 명확해 보이진 않아"): 예전 매듭은 고리 몇 개와 울퉁불퉁한 공이라
//   멀리서 "뭉친 덩어리"로 보였다. 사용자가 OK한 시안(art-mock/fix-renders/knot-fence-mock.jpg)처럼
//   꼰 밧줄이 서로 꿰여 지나가는 세잎 매듭 + 해진 끝으로 바꿨다.
// 닫힌 모양: 가닥마다 양 끝을 막는다 (CLAUDE.md §11: 메시는 모두 닫힌 모양).
// 비용: 맵을 만들 때 한 번만 돈다. 매듭 하나에 점 약 1만 개 (울타리는 맵에 몇 개뿐).
// =============================================================================
using System.Collections.Generic;
using UnityEngine;

public class RopeMeshKit
{
    // 만들고 있는 메시의 점·면 (줄을 여러 개 더한 뒤 Build로 메시 하나를 만든다)
    private readonly List<Vector3> vertices = new List<Vector3>();
    private readonly List<Vector3> normals = new List<Vector3>();
    private readonly List<Vector2> uvs = new List<Vector2>();
    private readonly List<int> triangles = new List<int>();

    /// <summary>
    /// 세 가닥 꼰 밧줄 하나를 더한다. radius = 밧줄 전체 반지름. 꼬임은 밧줄 굵기의 약 3배 길이마다 한 바퀴.
    /// </summary>
    public void AddTwistedRope(List<Vector3> centerLine, float radius)
    {
        List<Vector3> points = Resample(centerLine, 0.02f); // 2cm마다 한 고리: 꼬임 한 바퀴(약 10cm)에 고리 5개
        List<Vector3> sides = new List<Vector3>(points.Count);
        List<Vector3> ups = new List<Vector3>(points.Count);
        BuildFrames(points, sides, ups);

        float twistLength = radius * 3.2f;
        List<Vector3> strand = new List<Vector3>(points.Count);
        for (int s = 0; s < 3; s++)
        {
            strand.Clear();
            float distance = 0f;
            for (int i = 0; i < points.Count; i++)
            {
                if (i > 0)
                {
                    distance += (points[i] - points[i - 1]).magnitude;
                }
                // 가닥마다 120도씩 어긋나서 같은 빠르기로 돈다 = 꼰 밧줄
                float angle = distance / twistLength * Mathf.PI * 2f + s * Mathf.PI * 2f / 3f;
                strand.Add(points[i] + (sides[i] * Mathf.Cos(angle) + ups[i] * Mathf.Sin(angle)) * radius * 0.48f);
            }
            AddTube(strand, radius * 0.56f, 6);
        }
    }

    /// <summary>가는 관 하나 (해진 끝 가닥처럼 꼬임이 필요 없는 줄). 양 끝을 막는다.</summary>
    public void AddTube(List<Vector3> line, float radius, int sideCount)
    {
        if (line.Count < 2)
        {
            return;
        }
        List<Vector3> sides = new List<Vector3>(line.Count);
        List<Vector3> ups = new List<Vector3>(line.Count);
        BuildFrames(line, sides, ups);

        int start = vertices.Count;
        float along = 0f;
        for (int i = 0; i < line.Count; i++)
        {
            if (i > 0)
            {
                along += (line[i] - line[i - 1]).magnitude;
            }
            for (int k = 0; k < sideCount; k++)
            {
                float a = (float)k / sideCount * Mathf.PI * 2f;
                Vector3 outward = sides[i] * Mathf.Cos(a) + ups[i] * Mathf.Sin(a);
                vertices.Add(line[i] + outward * radius);
                normals.Add(outward);
                uvs.Add(new Vector2((float)k / sideCount, along * 4f)); // 25cm에 무늬 한 번
            }
        }
        for (int i = 0; i + 1 < line.Count; i++)
        {
            for (int k = 0; k < sideCount; k++)
            {
                int a = start + i * sideCount + k;
                int b = start + i * sideCount + (k + 1) % sideCount;
                int c = a + sideCount;
                int d = b + sideCount;
                // 바깥을 보는 감김: 법선 cross(b-a, c-a) = cross(둘레 방향, 앞 방향) = 바깥 (MeshFacingMath와 같은 계산)
                triangles.Add(a); triangles.Add(b); triangles.Add(c);
                triangles.Add(b); triangles.Add(d); triangles.Add(c);
            }
        }
        // 양 끝 막기: 끝 고리 점을 따로 두어(법선이 끝 방향) 옆면 법선과 섞이지 않게 한다
        Cap(line[0], -(line[1] - line[0]).normalized, start, sideCount, true);
        Cap(line[line.Count - 1], (line[line.Count - 1] - line[line.Count - 2]).normalized, start + (line.Count - 1) * sideCount, sideCount, false);
    }

    private void Cap(Vector3 center, Vector3 direction, int ringStart, int sideCount, bool isStart)
    {
        int centerIndex = vertices.Count;
        vertices.Add(center);
        normals.Add(direction);
        uvs.Add(new Vector2(0.5f, 0.5f));
        int first = vertices.Count;
        for (int k = 0; k < sideCount; k++)
        {
            vertices.Add(vertices[ringStart + k]);
            normals.Add(direction);
            uvs.Add(new Vector2(0.5f, 0.5f));
        }
        for (int k = 0; k < sideCount; k++)
        {
            int a = first + k;
            int b = first + (k + 1) % sideCount;
            // 끝 막이 법선이 줄 밖(시작 = 뒤쪽, 끝 = 앞쪽)을 보게 감는다. 시작 끝은 반대로 감는다.
            if (isStart)
            {
                triangles.Add(centerIndex); triangles.Add(b); triangles.Add(a);
            }
            else
            {
                triangles.Add(centerIndex); triangles.Add(a); triangles.Add(b);
            }
        }
    }

    public Mesh Build(string name)
    {
        Mesh mesh = new Mesh { name = name };
        mesh.indexFormat = UnityEngine.Rendering.IndexFormat.UInt32; // 매듭 하나가 점 65535개를 넘을 수 있다
        mesh.SetVertices(vertices);
        mesh.SetNormals(normals);
        mesh.SetUVs(0, uvs);
        mesh.SetTriangles(triangles, 0);
        mesh.RecalculateTangents();
        mesh.RecalculateBounds();
        return mesh;
    }

    /// <summary>
    /// 점마다 옆·위 방향을 정한다 ("평행 이동" 방식: 앞 점의 방향을 조금씩만 돌려 이어 간다).
    /// 매 점에서 새로 "위쪽"을 고르면 줄이 세로로 설 때 방향이 홱 뒤집혀 관이 비틀려 보인다.
    /// </summary>
    private static void BuildFrames(List<Vector3> line, List<Vector3> sides, List<Vector3> ups)
    {
        Vector3 forward = Tangent(line, 0);
        Vector3 up = Mathf.Abs(forward.y) < 0.9f ? Vector3.up : Vector3.right;
        Vector3 side = Vector3.Cross(up, forward).normalized;
        up = Vector3.Cross(forward, side).normalized;
        for (int i = 0; i < line.Count; i++)
        {
            Vector3 next = Tangent(line, i);
            // 앞 방향이 바뀐 만큼만 옆·위를 같이 돌린다
            Quaternion turn = Quaternion.FromToRotation(forward, next);
            side = (turn * side).normalized;
            up = Vector3.Cross(next, side).normalized;
            forward = next;
            sides.Add(side);
            ups.Add(up);
        }
    }

    private static Vector3 Tangent(List<Vector3> line, int i)
    {
        Vector3 d = line[Mathf.Min(i + 1, line.Count - 1)] - line[Mathf.Max(i - 1, 0)];
        return d.sqrMagnitude > 1e-10f ? d.normalized : Vector3.forward;
    }

    /// <summary>줄을 거의 같은 간격(step)의 점으로 다시 나눈다</summary>
    public static List<Vector3> Resample(List<Vector3> line, float step)
    {
        List<Vector3> result = new List<Vector3>();
        for (int i = 0; i + 1 < line.Count; i++)
        {
            Vector3 a = line[i], b = line[i + 1];
            int n = Mathf.Max(1, Mathf.CeilToInt((b - a).magnitude / step));
            for (int k = 0; k < n; k++)
            {
                result.Add(Vector3.Lerp(a, b, (float)k / n));
            }
        }
        result.Add(line[line.Count - 1]);
        return result;
    }

    /// <summary>점 몇 개를 지나는 부드러운 곡선 (Catmull-Rom: 모든 점을 지나며 꺾이지 않게 잇는다). 구간마다 segments개.</summary>
    public static List<Vector3> Smooth(List<Vector3> path, int segments)
    {
        List<Vector3> result = new List<Vector3>();
        for (int i = 0; i + 1 < path.Count; i++)
        {
            Vector3 p0 = path[Mathf.Max(i - 1, 0)], p1 = path[i], p2 = path[i + 1], p3 = path[Mathf.Min(i + 2, path.Count - 1)];
            for (int k = 0; k < segments; k++)
            {
                float t = (float)k / segments;
                result.Add(0.5f * (2f * p1 + (-p0 + p2) * t + (2f * p0 - 5f * p1 + 4f * p2 - p3) * t * t
                    + (-p0 + 3f * p1 - 3f * p2 + p3) * t * t * t));
            }
        }
        result.Add(path[path.Count - 1]);
        return result;
    }
}
