// =============================================================================
// BoxFaceLayoutTests.cs
// 역할: 상자 메시(RegionMeshKit.Box)의 면 6개 모두 앞면이 바깥을 보는지 지킨다.
// 2026-12-13 테스트 지적: "계단이 뚫린다", "함정 판이 공중에 떠 있다".
//   원인: 윗면·아랫면의 감는 방향이 거꾸로라 위에서 보면 윗면이 안 그려졌다 (BoxFaceLayout 머리말 참고).
// =============================================================================
using NUnit.Framework;

public class BoxFaceLayoutTests
{
    [Test]
    public void EveryFace_FrontPointsOutward_ForBothTriangles()
    {
        for (int f = 0; f < BoxFaceLayout.Faces.Length; f++)
        {
            BoxFaceLayout.Face face = BoxFaceLayout.Faces[f];
            for (int t = 0; t < 2; t++)
            {
                int a = BoxFaceLayout.TriangleCorners[t * 3];
                int b = BoxFaceLayout.TriangleCorners[t * 3 + 1];
                int c = BoxFaceLayout.TriangleCorners[t * 3 + 2];
                BoxFaceLayout.FrontDirection(face, a, b, c, out int x, out int y, out int z);
                // 앞쪽 방향과 바깥 방향의 안쪽 곱이 양수여야 앞면이 바깥을 본다
                int dot = x * face.normalX + y * face.normalY + z * face.normalZ;
                Assert.Greater(dot, 0, "면 " + f + " 삼각형 " + t + ": 앞면이 상자 안쪽을 본다");
            }
        }
    }

    [Test]
    public void FacesCoverAllSixDirections_OnceEach()
    {
        bool[] seen = new bool[6];
        foreach (BoxFaceLayout.Face face in BoxFaceLayout.Faces)
        {
            int index = face.normalX == 1 ? 0 : face.normalX == -1 ? 1 : face.normalY == 1 ? 2 : face.normalY == -1 ? 3 : face.normalZ == 1 ? 4 : 5;
            Assert.IsFalse(seen[index], "같은 방향 면이 두 번 있다");
            seen[index] = true;
        }
        for (int i = 0; i < 6; i++)
        {
            Assert.IsTrue(seen[i], "빠진 방향 면이 있다: " + i);
        }
    }

    [Test]
    public void FaceAxes_AreUnitAndPerpendicularToNormal()
    {
        foreach (BoxFaceLayout.Face face in BoxFaceLayout.Faces)
        {
            int uDot = face.uX * face.normalX + face.uY * face.normalY + face.uZ * face.normalZ;
            int vDot = face.vX * face.normalX + face.vY * face.normalY + face.vZ * face.normalZ;
            int uvDot = face.uX * face.vX + face.uY * face.vY + face.uZ * face.vZ;
            Assert.AreEqual(0, uDot);
            Assert.AreEqual(0, vDot);
            Assert.AreEqual(0, uvDot);
        }
    }
}
