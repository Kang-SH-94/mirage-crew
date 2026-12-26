// =============================================================================
// RuinsCompoundLayout.cs  (엔진 없는 계산)
// 역할: 확대한 유적 단지(약 92x102m)의 방 배치도. 방·문·계단·퍼즐 자리를 숫자로 적어 두고,
//       "문이 대원 몸이 들어가는 크기인가", "압력판 둘이 혼자 못 밟을 만큼 떨어져 있나",
//       "퍼즐 자리가 제 방 안에 있나" 같은 규칙을 검사한다.
// 붙이는 곳: 어디에도 붙이지 않는다. RuinsCompoundBuilder(에디터)가 이 표를 읽어 건물을 만들고,
//            RuinsCompoundLayoutTests가 규칙을 지킨다.
//
// 왜 엔진 없이: 맵을 고칠 때마다 Unity를 열지 않고 자동 검사(PR)가 문 크기·퍼즐 자리를 지키게 하려고.
// 좌표: 단지 기준 (x = 동쪽, z = 북쪽). 앞마당 남쪽 문 가운데가 (0, 6). 높이 y는 앞마당 땅 = 0.
// 시안: 프로젝트 파일 art-mock/ruins-temple/layout/layout-plan-v2.png
// =============================================================================
public static class RuinsCompoundLayout
{
    public struct Room
    {
        public string name;
        public float x0, z0, x1, z1; // 바닥 사각형 (x0<x1, z0<z1)
        public float floorY;          // 바닥 윗면 높이
        public bool roofed;           // 지붕(석판)이 있는 실내인가
        public Room(string name, float x0, float z0, float x1, float z1, float floorY, bool roofed)
        {
            this.name = name; this.x0 = x0; this.z0 = z0; this.x1 = x1; this.z1 = z1; this.floorY = floorY; this.roofed = roofed;
        }
        public bool Contains(float x, float z) { return x >= x0 && x <= x1 && z >= z0 && z <= z1; }
    }

    public struct Door
    {
        public string name;
        public float x, z;       // 문 가운데 (벽 위)
        public bool alongX;      // true: 동서로 뻗은 벽에 난 문(폭이 x 방향), false: 남북으로 뻗은 벽(폭이 z 방향)
        public float width, height;
        public Door(string name, float x, float z, bool alongX, float width, float height)
        {
            this.name = name; this.x = x; this.z = z; this.alongX = alongX; this.width = width; this.height = height;
        }
    }

    // ---- 바깥 담 (이 안이 전부 건물)
    public const float OuterHalfX = 46f;
    public const float OuterZMin = 6f, OuterZMax = 108f;
    public const float WallHeight = 5.6f;        // 외곽·방 벽 높이 (대원 2.5m 머리 여유의 두 배 남짓)
    public const float PlatformFloorY = 4.5f;    // 거석 신전 단·위층 서고·성소 바닥
    public const float CryptFloorY = -3.5f;      // 지하 가면 사당 바닥
    public const float MaxStairRiser = 0.25f;    // 계단 한 칸 최대 높이 (CLAUDE.md 11번)

    public static readonly Room[] Rooms =
    {
        new Room("Forecourt",     -46f,   6f,  46f,  18f, 0f, false),
        new Room("Antechamber",   -14f,  18f,  14f,  40f, 0f, true),
        new Room("Hall",          -24f,  40f,  24f,  74f, 0f, false), // 열린 하늘 + 기둥 (지붕 없음)
        new Room("WestCloister",  -46f,  40f, -24f,  74f, 0f, true),
        new Room("Library",        24f,  40f,  46f,  74f, PlatformFloorY, true),
        new Room("Platform",      -24f,  82f,  24f, 104f, PlatformFloorY, false),
        new Room("Sanctum",       -10f, 104f,  10f, 120f, PlatformFloorY, false),
        new Room("Crypt",         -43f,  45f, -27f,  62f, CryptFloorY, true),
        new Room("SideCellA",     -46f,  68f, -40f,  74f, 0f, true),   // 옆방 A: 가짜 보물
        new Room("SideCellB",     -30f,  68f, -24f,  74f, 0f, true),   // 옆방 B: 작은 진짜 보물
    };

    // 큰 계단: 홀 끝 → 신전 단 (x ±4, z 74..82, 높이 0 → 4.5)
    public const float StairX0 = -4f, StairX1 = 4f, StairZ0 = 74f, StairZ1 = 82f;
    // 지하 사당으로 내려가는 계단 (서쪽 회랑 안, 높이 0 → -3.5)
    public const float CryptStairX0 = -38f, CryptStairX1 = -32f, CryptStairZ0 = 62f, CryptStairZ1 = 68f;
    // 위층 서고로 오르는 계단 (서고 안, 남에서 북으로 오른다. 높이 0 → 4.5, 길이 18m)
    public const float LibraryStairX0 = 26f, LibraryStairX1 = 30f, LibraryStairZ0 = 44f, LibraryStairZ1 = 62f;

    public static readonly Door[] Doors =
    {
        new Door("SideCellADoor", -40f,  71f, false, 3f, 3.6f),
        new Door("SideCellBDoor", -30f,  71f, false, 3f, 3.6f),
        new Door("OuterGate",       0f,   6f, true,  6f, 5.0f),
        new Door("AntechamberGate", 0f,  18f, true,  6f, 4.6f),
        new Door("StoneSlabDoor",   0f,  40f, true,  3f, 4.4f), // 압력판으로 여는 문 (퍼즐 1)
        new Door("HallToWest",    -24f,  48f, false, 3.6f, 4.4f),
        new Door("HallToLibrary",  24f,  42.5f, false, 3.6f, 4.4f), // 계단 아래 승강장으로 들어간다
        new Door("HallToCrypt",   -35f,  64f, true,  3.2f, 4.2f), // 회랑 칸막이 문
        new Door("SanctumGate",     0f, 104f, true,  6f, 6.2f),   // 홀로 선 관문
    };

    // ---- 퍼즐 자리 (단지 기준)
    public static readonly float[] PlateA = { -11f, 32f };
    public static readonly float[] PlateB = { 11f, 32f };
    public static readonly float[] PushStone = { -6f, 26f };       // 혼자 하기용 미는 돌 (문간방 안)
    public static readonly float[] HintTablet = { 37f, 64f };      // 위층 서고 (아래 홀을 내려다봄)
    public static readonly float[] DialShrine = { -35f, 53f };     // 지하 사당 다이얼 3개 가운데
    public static readonly float[] CryptTreasure = { -35f, 47.6f };  // 지하 사당 안 작은 방 (다이얼로 문을 연다)
    public static readonly float[] CryptShrine = { -35f, 47.6f };     // 사당 작은 방 기준점 (뒤 벽에서 1.6m 앞)
    public static readonly float[] SideCellAItem = { -43f, 71f };     // 가짜 보물 자리
    public static readonly float[] SideCellBItem = { -27f, 71f };     // 진짜 보물 자리
    public static readonly float[] LibraryTreasure = { 41f, 70f };
    public static readonly float[] HallFakeSpot = { -5f, 56f };
    public static readonly float[] PlatformFakeSpot = { -10f, 92f };
    public static readonly float[] BigTreasure = { 0f, 113f };     // 성소

    /// <summary>두 압력판이 한 사람이 양발로 못 밟을 만큼(대원 몸 폭 1m, 팔 길이 감안) 떨어져야 한다.</summary>
    public const float MinPlateDistance = 6f;
    /// <summary>문은 대원 몸(키 2.2m, 폭 1m)이 실제로 들어가야 한다 (CLAUDE.md: 높이 2.4m 이상, 폭 1.2m 이상).</summary>
    public const float MinDoorHeight = 2.4f, MinDoorWidth = 1.2f;

    public static Room FindRoom(string name)
    {
        for (int i = 0; i < Rooms.Length; i++) { if (Rooms[i].name == name) { return Rooms[i]; } }
        throw new System.ArgumentException("방 이름이 없다: " + name);
    }

    /// <summary>방 사각형이 바깥 담 안에 있는가 (지하 사당은 서쪽 회랑 아래라 겹쳐도 되지만 담 안이어야 한다).</summary>
    public static bool IsInsideOuterWall(Room r)
    {
        return r.x0 >= -OuterHalfX && r.x1 <= OuterHalfX && r.z0 >= OuterZMin && r.z1 <= 120f;
    }

    public static bool IsDoorBigEnough(Door d)
    {
        return d.width >= MinDoorWidth && d.height >= MinDoorHeight;
    }

    /// <summary>계단 칸 수: 한 칸이 MaxStairRiser 이하가 되는 가장 적은 수.</summary>
    public static int StairStepCount(float heightDifference)
    {
        float h = heightDifference < 0f ? -heightDifference : heightDifference;
        int n = (int)System.Math.Ceiling(h / MaxStairRiser);
        return n < 1 ? 1 : n;
    }

    public static float Distance(float[] a, float[] b)
    {
        float dx = a[0] - b[0], dz = a[1] - b[1];
        return (float)System.Math.Sqrt(dx * dx + dz * dz);
    }

    /// <summary>점이 이름 붙인 방 안에 있는가.</summary>
    public static bool IsInRoom(string roomName, float[] point)
    {
        return FindRoom(roomName).Contains(point[0], point[1]);
    }

    /// <summary>이 건물이 바깥 담 안 넓이에서 차지하는 비율 (방 바닥 합 / 담 안 넓이). 시안 목표: 건물이 지도를 지배한다.</summary>
    public static float BuiltFraction()
    {
        float total = (2f * OuterHalfX) * (OuterZMax - OuterZMin);
        float built = 0f;
        for (int i = 0; i < Rooms.Length; i++)
        {
            Room r = Rooms[i];
            if (r.name == "Crypt" || r.name == "Forecourt") { continue; } // 지하는 위에 겹침, 앞마당은 열린 땅
            built += (r.x1 - r.x0) * (r.z1 - r.z0);
        }
        return built / total;
    }
}
