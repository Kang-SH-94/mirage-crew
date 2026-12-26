// =============================================================================
// BoxFaceLayout.cs  (엔진 없는 계산)
// 역할: 상자 메시(RegionMeshKit.Box)의 면 6개가 "바깥을 보는 앞면"이 되도록 면의 방향과 점 순서를 정해 둔다.
//       RegionMeshKit.Box가 이 표를 그대로 쓰고, EditMode 테스트(BoxFaceLayoutTests)가 6면 모두 앞면이 바깥인지 확인한다 (CLAUDE.md 12번).
// 붙이는 곳: 어디에도 붙이지 않는다 (static 표와 함수).
//
// 왜 만들었나 (2026-12-13 테스트 지적: "계단이 뚫린다", "함정 판이 공중에 떠 있다"):
//   예전 표는 윗면과 아랫면의 감는 방향이 거꾸로였다. 유니티는 "시계 방향으로 보이는 쪽"만 그리므로
//   위에서 보면 윗면은 안 그려지고 상자 속 아랫면이 보였다. 계단 디딤면이 사라져 뚫려 보이고,
//   바닥 위에 얹은 얇은 함정 판은 바닥(두께 0.4m)보다 높은 곳에 떠 보였다.
//   옆면 네 개는 맞았기 때문에 눈으로는 "계단 옆이 이상하다" 정도로만 보여 오래 못 찾았다.
//
// 앞면 규칙(유니티): 삼각형 (a, b, c)의 앞쪽 = 외적 (b - a) × (c - a) 방향 (수학 좌표 그대로 계산).
//   점 순서 0(-,-) 1(+,-) 2(+,+) 3(-,+) 에서 삼각형은 (0,2,1), (0,3,2).
// =============================================================================
public static class BoxFaceLayout
{
    /// <summary>상자 면 하나: 바깥 방향(normal)과 면 위의 가로축(u), 세로축(v). 모두 -1, 0, 1로 된 방향 값.</summary>
    public struct Face
    {
        public int normalX, normalY, normalZ;
        public int uX, uY, uZ;
        public int vX, vY, vZ;

        public Face(int nx, int ny, int nz, int ux, int uy, int uz, int vx, int vy, int vz)
        {
            normalX = nx; normalY = ny; normalZ = nz;
            uX = ux; uY = uy; uZ = uz;
            vX = vx; vY = vy; vZ = vz;
        }
    }

    /// <summary>
    /// 면 6개. 윗면·아랫면은 세로축 v를 +z / -z로 둔다 (예전엔 -z / +z라서 앞면이 안쪽을 봤다).
    /// 옆면 네 개는 예전과 같다.
    /// </summary>
    public static readonly Face[] Faces =
    {
        new Face(0, 1, 0,   1, 0, 0,    0, 0, 1),   // 위
        new Face(0, -1, 0,  1, 0, 0,    0, 0, -1),  // 아래
        new Face(0, 0, 1,   -1, 0, 0,   0, 1, 0),   // 앞(+z)
        new Face(0, 0, -1,  1, 0, 0,    0, 1, 0),   // 뒤(-z)
        new Face(1, 0, 0,   0, 0, 1,    0, 1, 0),   // 오른쪽(+x)
        new Face(-1, 0, 0,  0, 0, -1,   0, 1, 0),   // 왼쪽(-x)
    };

    /// <summary>삼각형 두 개의 점 번호 (점 0(-,-) 1(+,-) 2(+,+) 3(-,+) 기준).</summary>
    public static readonly int[] TriangleCorners = { 0, 2, 1, 0, 3, 2 };

    /// <summary>
    /// 삼각형 (면의 점 a, b, c) 앞쪽 방향. 길이는 1이 아니라 부호만 쓴다 (각 성분이 0이면 그 방향 성분 없음).
    /// 점 번호 0~3은 (u, v) 부호 (-,-) (+,-) (+,+) (-,+).
    /// </summary>
    public static void FrontDirection(Face face, int a, int b, int c, out int x, out int y, out int z)
    {
        int[] pa = CornerOffset(face, a);
        int[] pb = CornerOffset(face, b);
        int[] pc = CornerOffset(face, c);
        int bx = pb[0] - pa[0], by = pb[1] - pa[1], bz = pb[2] - pa[2];
        int cx = pc[0] - pa[0], cy = pc[1] - pa[1], cz = pc[2] - pa[2];
        x = by * cz - bz * cy;
        y = bz * cx - bx * cz;
        z = bx * cy - by * cx;
    }

    private static int[] CornerOffset(Face face, int corner)
    {
        int su = (corner == 0 || corner == 3) ? -1 : 1;
        int sv = corner < 2 ? -1 : 1;
        return new[]
        {
            face.uX * su + face.vX * sv,
            face.uY * su + face.vY * sv,
            face.uZ * su + face.vZ * sv,
        };
    }
}
