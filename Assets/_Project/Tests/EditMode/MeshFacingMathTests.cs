// =============================================================================
// MeshFacingMathTests.cs
// 역할: 닫힌 메시의 앞면이 바깥을 보는지 가리는 계산(MeshFacingMath)을 지킨다.
// 2026-12-13 테스트 지적: "오크통이 투명해", "종유석이 뚫려 보여" — 점 순서가 거꾸로인 메시를 계산으로 찾는다.
// =============================================================================
using System.Collections.Generic;
using NUnit.Framework;

public class MeshFacingMathTests
{
    // 한 변 2인 상자. outward=true면 앞면이 바깥, false면 안쪽을 본다.
    private static void BuildCube(bool outward, out float[] positions, out int[] triangles)
    {
        positions = new float[]
        {
            -1, -1, -1,  1, -1, -1,  1, 1, -1,  -1, 1, -1,
            -1, -1,  1,  1, -1,  1,  1, 1,  1,  -1, 1,  1,
        };
        // 바깥을 보는 순서 (유니티: 보는 쪽에서 시계 방향 = 외적이 보는 쪽을 향함)
        int[] outwardTriangles =
        {
            0, 2, 1,  0, 3, 2,   // -z
            4, 5, 6,  4, 6, 7,   // +z
            0, 1, 5,  0, 5, 4,   // -y
            3, 7, 6,  3, 6, 2,   // +y
            0, 4, 7,  0, 7, 3,   // -x
            1, 2, 6,  1, 6, 5,   // +x
        };
        List<int> list = new List<int>(outwardTriangles);
        if (!outward)
        {
            for (int i = 0; i < list.Count; i += 3)
            {
                int swap = list[i + 1];
                list[i + 1] = list[i + 2];
                list[i + 2] = swap;
            }
        }
        triangles = list.ToArray();
    }

    // 둘레 12칸, 높이 2칸의 원기둥 (위·아래 뚜껑 포함). 둘레는 x→z 방향.
    private static void BuildCylinder(bool outward, out float[] positions, out int[] triangles)
    {
        const int sides = 12;
        List<float> p = new List<float>();
        for (int ring = 0; ring < 2; ring++)
        {
            for (int s = 0; s < sides; s++)
            {
                float a = s / (float)sides * 6.2831853f;
                p.Add((float)System.Math.Cos(a)); p.Add(ring * 2f); p.Add((float)System.Math.Sin(a));
            }
        }
        int bottomCenter = p.Count / 3; p.Add(0); p.Add(0); p.Add(0);
        int topCenter = p.Count / 3; p.Add(0); p.Add(2); p.Add(0);
        List<int> t = new List<int>();
        for (int s = 0; s < sides; s++)
        {
            int n = (s + 1) % sides;
            int b0 = s, b1 = n, t0 = sides + s, t1 = sides + n;
            // 옆면 바깥: (아래, 위, 다음 위) — 둘레가 x→z일 때 외적이 바깥을 향한다
            t.Add(b0); t.Add(t0); t.Add(t1);
            t.Add(b0); t.Add(t1); t.Add(b1);
            t.Add(topCenter); t.Add(t1); t.Add(t0);       // 위 뚜껑(위를 봄)
            t.Add(bottomCenter); t.Add(b0); t.Add(b1);    // 아래 뚜껑(아래를 봄)
        }
        if (!outward)
        {
            for (int i = 0; i < t.Count; i += 3)
            {
                int swap = t[i + 1];
                t[i + 1] = t[i + 2];
                t[i + 2] = swap;
            }
        }
        positions = p.ToArray();
        triangles = t.ToArray();
    }

    [Test]
    public void OutwardCube_IsNotInverted()
    {
        BuildCube(true, out float[] positions, out int[] triangles);
        Assert.Less(MeshFacingMath.InvertedFraction(positions, triangles, 100), 0.05f);
    }

    [Test]
    public void FlippedCube_IsInverted()
    {
        BuildCube(false, out float[] positions, out int[] triangles);
        Assert.Greater(MeshFacingMath.InvertedFraction(positions, triangles, 100), 0.95f);
    }

    [Test]
    public void OutwardCylinder_IsNotInverted()
    {
        BuildCylinder(true, out float[] positions, out int[] triangles);
        Assert.Less(MeshFacingMath.InvertedFraction(positions, triangles, 100), 0.05f);
    }

    [Test]
    public void FlippedCylinder_IsInverted()
    {
        BuildCylinder(false, out float[] positions, out int[] triangles);
        Assert.Greater(MeshFacingMath.InvertedFraction(positions, triangles, 100), 0.95f);
    }

    [Test]
    public void EmptyMesh_ReturnsZero()
    {
        Assert.AreEqual(0f, MeshFacingMath.InvertedFraction(new float[0], new int[0], 10));
    }
}
