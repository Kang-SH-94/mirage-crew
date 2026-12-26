// =============================================================================
// TentMeshLibrary.cs  (에디터 전용)
// 역할: 캠프 천막의 천 메시를 코드로 만든다. 지붕 두 장은 기둥 사이에서 살짝 처지고, 아래 끝(치마)은 바깥으로 벌어진다.
//       뒷벽은 막혀 있고, 앞은 문 자락 두 장을 양옆으로 젖혀 묶어 가운데가 열려 있다.
// 붙이는 곳: 어디에도 붙이지 않는다. CampBuilder가 불러 쓴다.
//
// 왜 상자를 돌린 천막 대신 직접 만드나:
//   상자를 45도 돌린 천막은 면이 너무 평평하고 반듯해서 "장난감 블록"처럼 보였다 (사용자 피드백 2026-12-12).
//   진짜 천은 기둥과 줄 사이에서 처지고, 바닥 쪽은 말뚝에 당겨져 벌어진다. 그 모양을 공식으로 만든다.
//
// 메시는 두 부분(서브메시)으로 나눈다:
//   0번 = 바깥 면 (천 질감), 1번 = 안쪽 면 (어두운 그늘색). 그래서 열린 문 안을 들여다보면 어둡게 보인다.
//   (천 한 장을 양면으로 칠하는 셰이더 설정 대신 면을 두 벌 만든다. 점 수가 적어 비용은 거의 없다)
//
// 기준점: 천막 바닥 한가운데. 앞(문) = +Z. 크기는 2m 캐릭터 기준: 높이 1.6m, 폭 2.5m, 길이 2.6m.
// =============================================================================
using System.Collections.Generic;
using UnityEngine;

public static class TentMeshLibrary
{
    public const float Height = 1.6f;      // 용마루(꼭대기) 높이
    public const float HalfWidth = 1.25f;  // 바닥 폭의 절반
    public const float HalfLength = 1.3f;  // 앞뒤 길이의 절반

    // 지붕 칸 수. 처짐을 부드럽게 보이려면 칸이 조금 필요하다 (지붕 한 장에 점 9 x 7 = 63개)
    private const int LengthSteps = 8;
    private const int SlopeSteps = 6;

    // 천이 처지는 깊이 (미터). 너무 크면 낡아 보이고, 0이면 다시 블록처럼 보인다.
    private const float PanelSag = 0.07f;
    private const float RidgeSag = 0.035f;
    // 아래 끝(치마)이 바깥으로 벌어지는 거리
    private const float SkirtFlare = 0.12f;
    // 문 자락이 앞면 폭의 몇 %를 덮는지 (나머지 가운데가 열린 문)
    private const float DoorFlapCover = 0.3f;

    private static Mesh cached;

    /// <summary>
    /// 젖혀 묶은 문 자락의 아래 모서리 위치 (천막 기준점 좌표). side = -1(왼쪽) 또는 +1(오른쪽).
    /// 이 모서리는 땅에서 25cm 떠 있어서 받쳐 줄 나무 말뚝이 필요하다 (CampBuilder가 이 위치에 말뚝을 박는다).
    /// 2026-12-13 테스트 지적 "천막의 천이 나무 받침도 없이 떠 있어": 말뚝 없이 천만 허공에 떠 있었다.
    /// </summary>
    public static Vector3 DoorFlapCorner(float side)
    {
        float coverX = HalfWidth * (1f - DoorFlapCover * 2f);
        return new Vector3(side * coverX, 0.25f, HalfLength + 0.12f);
    }

    public static Mesh GetTentCanvas()
    {
        if (cached != null)
        {
            return cached;
        }
        List<Vector3> vertices = new List<Vector3>(256);
        List<int> outside = new List<int>(512);
        List<int> inside = new List<int>(512);

        AddRoofPanel(vertices, outside, inside, -1f);
        AddRoofPanel(vertices, outside, inside, 1f);
        AddEndWall(vertices, outside, inside, -1f, false); // 뒷벽: 막힘
        AddEndWall(vertices, outside, inside, 1f, true);   // 앞: 문 자락 두 장

        // 안쪽 면은 점을 따로 한 벌 더 만들어 쓴다.
        // 바깥·안쪽 면이 같은 점을 같이 쓰면 RecalculateNormals가 서로 반대인 두 방향을 평균 내서 법선이 0이 되고,
        // 빛 계산이 깨져(NaN) 블룸 효과가 화면 가득 하얗게 번진다 (2026-12-12 테스트에서 "천막이 빛난다").
        int shared = vertices.Count;
        for (int i = 0; i < shared; i++)
        {
            vertices.Add(vertices[i]);
        }
        for (int i = 0; i < inside.Count; i++)
        {
            inside[i] += shared;
        }

        Mesh mesh = new Mesh { name = "Tent_Canvas_v2" }; // 이름을 바꿔 예전에 저장된 메시 파일을 다시 쓰지 않게 한다
        mesh.SetVertices(vertices);
        mesh.subMeshCount = 2;
        mesh.SetTriangles(outside, 0);
        mesh.SetTriangles(inside, 1);
        mesh.RecalculateNormals();
        mesh.RecalculateBounds();
        cached = EditorAssetUtility.SaveOrLoadMesh(ProceduralMeshLibrary.MeshFolder, mesh);
        return cached;
    }

    // 지붕 한 장. side = -1(왼쪽, -X) 또는 +1(오른쪽, +X)
    private static void AddRoofPanel(List<Vector3> vertices, List<int> outside, List<int> inside, float side)
    {
        int start = vertices.Count;
        for (int s = 0; s <= SlopeSteps; s++)
        {
            float v = (float)s / SlopeSteps; // 0 = 용마루, 1 = 바닥
            for (int l = 0; l <= LengthSteps; l++)
            {
                float u = (float)l / LengthSteps; // 0 = 뒤, 1 = 앞
                float z = Mathf.Lerp(-HalfLength, HalfLength, u);
                // 기본 경사면: 용마루(0, Height)에서 바닥(HalfWidth, 0)으로
                float x = side * HalfWidth * v;
                float y = Height * (1f - v);
                // 기둥(앞뒤 끝) 사이에서 가운데가 처진다. 용마루와 바닥 끝은 줄로 당겨져 덜 처진다.
                float alongSag = Mathf.Sin(Mathf.PI * u);
                float acrossSag = Mathf.Sin(Mathf.PI * Mathf.Clamp01(v * 1.15f));
                Vector3 inward = new Vector3(-side * Height, -HalfWidth, 0f).normalized; // 경사면 안쪽 방향
                Vector3 point = new Vector3(x, y, z) + inward * (PanelSag * alongSag * acrossSag);
                // 용마루도 기둥 사이에서 조금 처진다
                point.y -= RidgeSag * alongSag * (1f - v);
                // 아래 끝은 바깥으로 벌어진다 (말뚝에 당겨진 치마)
                float skirt = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.75f, 1f, v));
                point.x += side * SkirtFlare * skirt;
                // 바닥 끝은 땅에 살짝 묻는다 (공중에 뜬 천이 보이지 않게)
                if (s == SlopeSteps)
                {
                    point.y = -0.03f;
                }
                vertices.Add(point);
            }
        }
        int stride = LengthSteps + 1;
        for (int s = 0; s < SlopeSteps; s++)
        {
            for (int l = 0; l < LengthSteps; l++)
            {
                int a = start + s * stride + l;
                int b = a + 1;
                int c = a + stride;
                int d = c + 1;
                // 바깥 면은 바깥(side 쪽)을 향하게, 안쪽 면은 반대로 감는다.
                // Unity는 앞에서 봤을 때 시계 방향으로 감긴 면을 앞면으로 본다 (법선 = Cross(b - a, c - a)).
                if (side > 0f)
                {
                    AddQuad(outside, a, b, d, c);
                    AddQuad(inside, a, c, d, b);
                }
                else
                {
                    AddQuad(outside, a, c, d, b);
                    AddQuad(inside, a, b, d, c);
                }
            }
        }
    }

    // 앞뒤 끝 벽. end = -1(뒤) 또는 +1(앞). 앞이면 가운데를 비우고 양옆 자락만 만든다.
    private static void AddEndWall(List<Vector3> vertices, List<int> outside, List<int> inside, float end, bool withDoor)
    {
        float z = end * HalfLength;
        Vector3 top = new Vector3(0f, Height, z);
        Vector3 left = new Vector3(-HalfWidth - SkirtFlare, -0.03f, z);
        Vector3 right = new Vector3(HalfWidth + SkirtFlare, -0.03f, z);

        if (!withDoor)
        {
            AddTriangleBothSides(vertices, outside, inside, top, left, right, end);
            return;
        }
        // 문 자락: 꼭대기에서 바닥 바깥쪽 일부까지만 덮는다. 아래쪽은 바깥으로 젖혀 묶었다 (조금 앞으로 나옴).
        Vector3 leftInner = DoorFlapCorner(-1f);
        Vector3 rightInner = DoorFlapCorner(1f);
        AddTriangleBothSides(vertices, outside, inside, top, left, leftInner, end);
        AddTriangleBothSides(vertices, outside, inside, top, rightInner, right, end);
    }

    // 삼각형 하나를 바깥 면(앞뒤 방향 end 쪽을 향함)과 안쪽 면으로 두 벌 넣는다.
    private static void AddTriangleBothSides(List<Vector3> vertices, List<int> outside, List<int> inside,
        Vector3 a, Vector3 b, Vector3 c, float end)
    {
        int i = vertices.Count;
        vertices.Add(a);
        vertices.Add(b);
        vertices.Add(c);
        Vector3 normal = Vector3.Cross(b - a, c - a);
        bool facesOut = normal.z * end > 0f;
        if (facesOut)
        {
            outside.Add(i); outside.Add(i + 1); outside.Add(i + 2);
            inside.Add(i); inside.Add(i + 2); inside.Add(i + 1);
        }
        else
        {
            outside.Add(i); outside.Add(i + 2); outside.Add(i + 1);
            inside.Add(i); inside.Add(i + 1); inside.Add(i + 2);
        }
    }

    private static void AddQuad(List<int> triangles, int a, int b, int c, int d)
    {
        triangles.Add(a); triangles.Add(b); triangles.Add(c);
        triangles.Add(a); triangles.Add(c); triangles.Add(d);
    }
}
