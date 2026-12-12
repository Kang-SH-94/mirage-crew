// =============================================================================
// WideDungeonRegionBuilder.cs  (에디터 전용)
// 역할: "넓은 지하 던전"(지역 하나 약 15분 플레이)을 만든다. 방 30칸짜리 격자(가로 5 × 세로 6, 칸 18m) 위에
//       방을 하나씩 놓고, 이웃 방을 복도로 잇는다. 층은 세 개(바닥 0m, -3m, -6m)이고 층이 다른 방 사이 복도에는 계단이 있다.
//       갈림길·막다른 방(상자 뒤 보물, 무너진 방)·고리처럼 돌아오는 길이 섞여 있어 길을 찾아다니는 탐험이 된다.
// 붙이는 곳: 어디에도 붙이지 않는다. WideInteriorSceneBuilder가 부른다.
//
// 만드는 순서:
//   1) 길 그물: 맵 씨앗(MapSeed)으로 "모든 방이 한 번씩 이어지는 나무 모양 길"을 무작위로 판다 (깊이 우선 탐색).
//      그래서 같은 씨앗이면 같은 던전, 다른 씨앗이면 다른 던전이 나온다. 그 위에 고리 길 3개를 더 뚫는다.
//   2) 층: 입구 방은 0층. 이어진 방으로 갈 때마다 층이 그대로이거나 한 층 오르내린다 (한 번에 두 층은 안 바뀐다).
//   3) 방 크기: 8~12m. 몇 개는 기둥 큰 방(12m, 천장 5m).
//   4) 출구: 맨 위 줄에서 입구에서 가장 먼 방. 북쪽 벽 계단으로 올라가 바깥 빛이 드는 층계참.
//   5) 소품·횃불·함정·보물·상자. 막다른 방은 보물·상자 자리다 (욕심 내면 함정을 지나야 한다).
//
// 좌표: 모든 숫자는 지역 기준점(origin)에서 잰 미터. x = 동, z = 북, y = 높이.
// 성능: 벽·바닥은 상자 메시(같은 크기는 같은 메시를 함께 쓴다). 횃불은 그림자 없는 점 조명, 방마다 두 개.
//       URP Forward+라 조명 수가 늘어도 괜찮지만, 방이 30개라 횃불 조명 범위(range)를 방 크기에 맞춰 짧게 둔다.
// =============================================================================
using System.Collections.Generic;
using UnityEngine;

public static class WideDungeonRegionBuilder
{
    public const int DefaultSeed = 777; // 막다른 방 5개, 입구→출구 방 13개 (씨앗을 바꾸면 다른 던전)

    // ---- 격자와 크기 (미터) ----
    private const int Cols = 5;
    private const int Rows = 6;
    private const float CellSize = 19f;      // 방(최대 12m) 사이 복도가 6m 이상 남아 계단 12칸이 들어간다
    private const float WallThickness = 0.6f;
    private const float SlabThickness = 0.4f;
    private const float LevelHeight = 3f;        // 층 하나 높이. 계단 12칸(한 칸 0.25m)
    private const float CorridorHalfWidth = 1.5f; // 복도 폭 3m (둘이 지나갈 수 있다)
    private const float DoorHeight = 2.8f;       // 문 위 상인방 높이 (캐릭터 2.2m + 여유)
    private const float CorridorHeadroom = 3.2f;  // 복도 천장 = 바닥 + 3.2m
    private const int StepsPerLevel = 12;

    /// <summary>방 하나.</summary>
    private class Room
    {
        public int index, cx, cz;
        public Rect rect;            // x, z 범위 (지역 기준). rect.x = 서쪽 끝, rect.y = 남쪽 끝
        public int level;            // 0, 1, 2 → 바닥 0, -3, -6m
        public bool big;             // 기둥 큰 방
        public int treeDepth;        // 입구에서 길을 따라 몇 번째 방인지
        public int parent = -1;      // 나무 모양 길에서 앞 방
        public readonly List<Link> links = new List<Link>();
        public float FloorY => -level * LevelHeight;
        public float CeilingY => FloorY + (big ? 5f : 3.8f);
    }

    /// <summary>두 방을 잇는 복도. a가 서쪽(또는 남쪽) 방이다.</summary>
    private class Link
    {
        public Room a, b;
        public bool alongX;          // 동서로 이어지면 true (복도가 x 방향으로 뻗는다)
        public float line;           // 복도 가운데 줄 (alongX면 z, 아니면 x)
        public Room Other(Room r) { return r == a ? b : a; }
    }

    private struct FloorZone
    {
        public Rect area;
        public float yStart, yEnd;
        public bool alongX;
    }

    // 문 구멍: 벽 방향 좌표 from~to를 비우고 lintelY 위는 막는다
    private struct Gap
    {
        public float from, to, lintelY;
        public Gap(float from, float to, float lintelY) { this.from = from; this.to = to; this.lintelY = lintelY; }
    }

    private static readonly List<FloorZone> zones = new List<FloorZone>();
    private static Room[] rooms;
    private static readonly List<Link> allLinks = new List<Link>();
    private static Vector3 origin;
    private static Transform structure;
    private static TestMapMaterials m;
    private static Room startRoom, exitRoom;

    /// <summary>넓은 협곡과 같은 모양의 결과 (보상 자리, 길 검사 목록 포함).</summary>
    public class Result
    {
        public RegionBuildResult region;
        public Vector2[] chestPositions;
        public float[] chestYaws;
        public List<ProtectedZoneCheck.Route> routes;
    }

    public static Result Build(Transform parent, Vector3 regionOrigin, TestMapMaterials materials, int seed)
    {
        RegionMeshKit.ResetCache();
        origin = regionOrigin;
        m = materials;
        zones.Clear();
        allLinks.Clear();
        MapSeed mapSeed = new MapSeed(seed);

        Transform root = new GameObject("Region_WideDungeon").transform;
        root.SetParent(parent, false);
        root.position = origin;
        structure = new GameObject("Structure").transform;
        structure.SetParent(root, false);

        PlanRooms(mapSeed);
        for (int i = 0; i < rooms.Length; i++)
        {
            BuildRoom(rooms[i]);
        }
        for (int i = 0; i < allLinks.Count; i++)
        {
            BuildCorridor(allLinks[i]);
        }
        BuildEntryStair(startRoom);
        BuildExitStair(exitRoom);

        // 소품은 바닥에 광선을 쏴서 놓으므로, 방금 만든 충돌체를 물리 세계에 반영한다
        Physics.SyncTransforms();
        Transform props = new GameObject("Props").transform;
        props.SetParent(root, false);
        BuildTorches(props);
        BuildRoomDressing(props, mapSeed.Stream("dungeon/props"));
        BuildWayMarkers(props);

        Result result = new Result { routes = BuildRoutes() };
        RegionBuildResult region = new RegionBuildResult
        {
            style = RegionStyle.Dungeon,
            root = root,
            entrance = Floor(startRoom.rect.center.x, startRoom.rect.yMin + 2.5f),
            exit = W(exitRoom.rect.center.x, exitRoom.FloorY + 1f, exitRoom.rect.yMax + 2.6f),
            groundHeight = GroundHeight,
            look = RegionLightingSetup.CreateLook(RegionStyle.Dungeon, materials),
        };
        PlaceGameplay(root, region, result, mapSeed.Stream("dungeon/loot"));
        result.region = region;
        Debug.Log("[넓은 던전] 방 " + rooms.Length + "개, 복도 " + allLinks.Count + "개, 함정 " + region.traps.Length
                  + "개, 보물 " + region.treasures.Length + "개, 상자 " + result.chestPositions.Length + "개 (씨앗 " + seed + ")");
        return result;
    }

    // ================================================================== 1) 설계도

    private static void PlanRooms(MapSeed seed)
    {
        System.Random random = seed.Stream("dungeon/layout");
        rooms = new Room[Cols * Rows];
        for (int cz = 0; cz < Rows; cz++)
        {
            for (int cx = 0; cx < Cols; cx++)
            {
                Room room = new Room { index = cz * Cols + cx, cx = cx, cz = cz };
                rooms[room.index] = room;
            }
        }

        // 나무 모양 길: 입구(아래 줄 가운데)부터 판다 ("자라는 나무" 방식).
        //   열린 방 목록에서 절반은 가장 최근 방(길게 구불구불한 길), 절반은 아무 방(곁가지·막다른 방)을 골라 이어 간다.
        //   깊이 우선만 쓰면 한 줄로 길게 이어져 막다른 방이 1~2개뿐이었다.
        startRoom = rooms[(Cols / 2)];
        bool[] visited = new bool[rooms.Length];
        List<Room> open = new List<Room>();
        visited[startRoom.index] = true;
        open.Add(startRoom);
        while (open.Count > 0)
        {
            int pick = random.NextDouble() < 0.5 ? open.Count - 1 : random.Next(open.Count);
            Room current = open[pick];
            List<Room> options = new List<Room>();
            foreach (Room n in Neighbours(current))
            {
                if (!visited[n.index])
                {
                    options.Add(n);
                }
            }
            if (options.Count == 0)
            {
                open.RemoveAt(pick);
                continue;
            }
            Room next = options[random.Next(options.Count)];
            visited[next.index] = true;
            next.parent = current.index;
            next.treeDepth = current.treeDepth + 1;
            // 층: 앞 방과 같거나 한 층 차이 (0~2층 안에서). 같은 층이 조금 더 자주 나온다.
            int delta = random.Next(5) - 2; // -2 ~ 2
            delta = delta < -1 ? 0 : (delta > 1 ? 0 : delta);
            next.level = Mathf.Clamp(current.level + delta, 0, 2);
            Connect(current, next);
            open.Add(next);
        }

        // 고리 길 3개: 이어지지 않은 이웃 중 층 차이가 1 이하이고, 길 깊이 차이가 커서 돌아오는 지름길이 되는 곳
        int loops = 0;
        for (int attempt = 0; attempt < 200 && loops < 3; attempt++)
        {
            Room r = rooms[random.Next(rooms.Length)];
            List<Room> ns = Neighbours(r);
            Room n = ns[random.Next(ns.Count)];
            if (IsLinked(r, n) || Mathf.Abs(r.level - n.level) > 1 || Mathf.Abs(r.treeDepth - n.treeDepth) < 5)
            {
                continue;
            }
            Connect(r, n);
            loops++;
        }

        // 출구: 맨 위 줄에서 입구에서 가장 먼 방 (북쪽 벽 너머가 비어 있어 출구 계단을 낼 수 있다)
        exitRoom = null;
        for (int cx = 0; cx < Cols; cx++)
        {
            Room r = rooms[(Rows - 1) * Cols + cx];
            if (exitRoom == null || r.treeDepth > exitRoom.treeDepth)
            {
                exitRoom = r;
            }
        }

        // 방 크기: 큰 방은 12m, 나머지 8~11m. 칸 가운데에서 조금씩 비켜 놓아 줄 맞춘 격자처럼 보이지 않게.
        for (int i = 0; i < rooms.Length; i++)
        {
            Room r = rooms[i];
            r.big = r != startRoom && r != exitRoom && random.Next(4) == 0;
            float sizeX = r.big ? 12f : 8f + (float)random.NextDouble() * 3f;
            float sizeZ = r.big ? 12f : 8f + (float)random.NextDouble() * 3f;
            if (r == startRoom || r == exitRoom)
            {
                sizeX = 10f;
                sizeZ = 10f;
            }
            Vector2 center = CellCenter(r.cx, r.cz) + new Vector2(((float)random.NextDouble() - 0.5f) * 1.2f, ((float)random.NextDouble() - 0.5f) * 1.2f);
            r.rect = new Rect(center.x - sizeX * 0.5f, center.y - sizeZ * 0.5f, sizeX, sizeZ);
        }

        // 복도 줄: 두 방이 겹치는 범위의 가운데 (문이 방 모서리 소품과 겹치지 않게 모서리에서 3.2m 안쪽)
        for (int i = 0; i < allLinks.Count; i++)
        {
            Link link = allLinks[i];
            if (link.alongX)
            {
                float lo = Mathf.Max(link.a.rect.yMin, link.b.rect.yMin) + 3.2f;
                float hi = Mathf.Min(link.a.rect.yMax, link.b.rect.yMax) - 3.2f;
                link.line = Mathf.Clamp((link.a.rect.center.y + link.b.rect.center.y) * 0.5f, lo, Mathf.Max(lo, hi));
            }
            else
            {
                float lo = Mathf.Max(link.a.rect.xMin, link.b.rect.xMin) + 3.2f;
                float hi = Mathf.Min(link.a.rect.xMax, link.b.rect.xMax) - 3.2f;
                link.line = Mathf.Clamp((link.a.rect.center.x + link.b.rect.center.x) * 0.5f, lo, Mathf.Max(lo, hi));
            }
        }
    }

    private static Vector2 CellCenter(int cx, int cz)
    {
        return new Vector2((cx - (Cols - 1) * 0.5f) * CellSize, 6f + cz * CellSize);
    }

    private static List<Room> Neighbours(Room r)
    {
        List<Room> list = new List<Room>(4);
        if (r.cx > 0) list.Add(rooms[r.index - 1]);
        if (r.cx < Cols - 1) list.Add(rooms[r.index + 1]);
        if (r.cz > 0) list.Add(rooms[r.index - Cols]);
        if (r.cz < Rows - 1) list.Add(rooms[r.index + Cols]);
        return list;
    }

    private static bool IsLinked(Room r, Room n)
    {
        for (int i = 0; i < r.links.Count; i++)
        {
            if (r.links[i].Other(r) == n) return true;
        }
        return false;
    }

    private static void Connect(Room r, Room n)
    {
        bool alongX = r.cz == n.cz;
        bool rFirst = alongX ? r.cx < n.cx : r.cz < n.cz;
        Link link = new Link { a = rFirst ? r : n, b = rFirst ? n : r, alongX = alongX };
        r.links.Add(link);
        n.links.Add(link);
        allLinks.Add(link);
    }

    // ================================================================== 2) 방과 복도

    private static void BuildRoom(Room r)
    {
        Rect q = r.rect;
        float floorY = r.FloorY;
        float ceilingY = r.CeilingY;
        RegionMeshKit.Block("Floor", structure, W(q.xMin, floorY - SlabThickness, q.yMin), W(q.xMax, floorY, q.yMax), m.path);
        RegionMeshKit.Block("Ceiling", structure, W(q.xMin, ceilingY, q.yMin), W(q.xMax, ceilingY + SlabThickness, q.yMax), m.cliffRock);
        AddZone(q.xMin, q.xMax, q.yMin, q.yMax, floorY, floorY, false);

        // 벽 네 개. 이어진 쪽에는 문 구멍. 입구 방 남쪽 벽과 출구 방 북쪽 벽은 계단 통로 구멍 (폭 2m).
        List<Gap> south = new List<Gap>(), north = new List<Gap>(), west = new List<Gap>(), east = new List<Gap>();
        for (int i = 0; i < r.links.Count; i++)
        {
            Link link = r.links[i];
            Gap gap = new Gap(link.line - CorridorHalfWidth, link.line + CorridorHalfWidth, floorY + DoorHeight);
            if (link.alongX)
            {
                (link.a == r ? east : west).Add(gap);
            }
            else
            {
                (link.a == r ? north : south).Add(gap);
            }
        }
        if (r == startRoom)
        {
            south.Add(new Gap(q.center.x - 1f, q.center.x + 1f, floorY + 2.6f));
        }
        if (r == exitRoom)
        {
            north.Add(new Gap(q.center.x - 1.5f, q.center.x + 1.5f, floorY + 3.4f));
        }
        WallAlongX("Wall", q.yMin, q.xMin, q.xMax, floorY, ceilingY, Sorted(south));
        WallAlongX("Wall", q.yMax, q.xMin, q.xMax, floorY, ceilingY, Sorted(north));
        WallAlongZ("Wall", q.xMin, q.yMin, q.yMax, floorY, ceilingY, Sorted(west));
        WallAlongZ("Wall", q.xMax, q.yMin, q.yMax, floorY, ceilingY, Sorted(east));

        if (r.big)
        {
            // 기둥 넷 (뒤에 숨을 수 있는 그늘) + 천장 들보
            float px = q.width * 0.25f, pz = q.height * 0.25f;
            for (int sx = -1; sx <= 1; sx += 2)
            {
                for (int sz = -1; sz <= 1; sz += 2)
                {
                    float x = q.center.x + sx * px, z = q.center.y + sz * pz;
                    RegionMeshKit.Block("Pillar", structure, W(x - 0.45f, floorY, z - 0.45f), W(x + 0.45f, ceilingY, z + 0.45f), m.cliffRock);
                    RegionMeshKit.Block("PillarBase", structure, W(x - 0.6f, floorY - 0.02f, z - 0.6f), W(x + 0.6f, floorY + 0.3f, z + 0.6f), m.cliffRock, RegionMeshKit.ColliderKind.Box, false);
                }
            }
            for (float z = q.yMin + 2f; z < q.yMax - 1f; z += 3f)
            {
                RegionMeshKit.Block("Beam", structure, W(q.xMin - 0.3f, ceilingY - 0.4f, z - 0.18f), W(q.xMax + 0.3f, ceilingY, z + 0.18f), m.plankDark, RegionMeshKit.ColliderKind.None);
            }
        }
    }

    private static Gap[] Sorted(List<Gap> gaps)
    {
        gaps.Sort((x, y) => x.from.CompareTo(y.from)); // 벽 짓는 도구가 앞에서부터 구멍을 비우므로 순서대로
        return gaps.ToArray();
    }

    // 복도: 두 방 벽 사이. 층이 다르면 가운데에 계단(12칸)이 있고, 양쪽은 평평하다.
    private static void BuildCorridor(Link link)
    {
        float yA = link.a.FloorY, yB = link.b.FloorY;
        float start = link.alongX ? link.a.rect.xMax : link.a.rect.yMax;
        float end = link.alongX ? link.b.rect.xMin : link.b.rect.yMin;
        float length = end - start;
        float lo = link.line - CorridorHalfWidth, hi = link.line + CorridorHalfWidth;
        float top = Mathf.Max(yA, yB) + CorridorHeadroom;
        float bottom = Mathf.Min(yA, yB);

        float run = Mathf.Approximately(yA, yB) ? 0f : Mathf.Min(length - 1f, 6f);
        float stairStart = start + (length - run) * 0.5f;
        float stairEnd = stairStart + run;

        // 바닥: 평평한 앞부분 / 계단 / 평평한 뒷부분
        CorridorFloor(link.alongX, start, stairStart, lo, hi, yA);
        if (run > 0f)
        {
            CorridorSteps(link.alongX, stairStart, stairEnd, lo, hi, yA, yB);
        }
        CorridorFloor(link.alongX, stairEnd, end, lo, hi, yB);

        // 천장: 낮은 쪽 평평한 부분은 낮게, 계단 위는 높은 쪽 기준. 높이가 바뀌는 곳은 세운 판으로 막는다 (틈이 안 보이게).
        CorridorCeiling(link.alongX, start, stairStart, lo, hi, yA + CorridorHeadroom);
        CorridorCeiling(link.alongX, stairStart, stairEnd, lo, hi, top);
        CorridorCeiling(link.alongX, stairEnd, end, lo, hi, yB + CorridorHeadroom);
        if (run > 0f)
        {
            if (yA + CorridorHeadroom < top) CorridorDrop(link.alongX, stairStart, lo, hi, yA + CorridorHeadroom, top);
            if (yB + CorridorHeadroom < top) CorridorDrop(link.alongX, stairEnd, lo, hi, yB + CorridorHeadroom, top);
        }

        // 옆벽 두 개 (바닥 아래부터 가장 높은 천장 위까지)
        if (link.alongX)
        {
            WallAlongX("CorridorWall", lo, start, end, bottom, top);
            WallAlongX("CorridorWall", hi, start, end, bottom, top);
        }
        else
        {
            WallAlongZ("CorridorWall", lo, start, end, bottom, top);
            WallAlongZ("CorridorWall", hi, start, end, bottom, top);
        }
    }

    private static void CorridorFloor(bool alongX, float from, float to, float lo, float hi, float y)
    {
        if (to - from < 0.01f) return;
        if (alongX)
        {
            RegionMeshKit.Block("CorridorFloor", structure, W(from, y - SlabThickness, lo), W(to, y, hi), m.path);
            AddZone(from, to, lo, hi, y, y, false);
        }
        else
        {
            RegionMeshKit.Block("CorridorFloor", structure, W(lo, y - SlabThickness, from), W(hi, y, to), m.path);
            AddZone(lo, hi, from, to, y, y, false);
        }
    }

    // 계단 칸마다 바닥 아래부터 디딤면까지 꽉 찬 돌 상자 (밑이 비어 보이지 않게). 오르는 계단도 내리는 계단도 같은 식.
    private static void CorridorSteps(bool alongX, float from, float to, float lo, float hi, float yFrom, float yTo)
    {
        float depth = (to - from) / StepsPerLevel;
        float rise = (yTo - yFrom) / StepsPerLevel;
        float stepBottom = Mathf.Min(yFrom, yTo) - SlabThickness;
        for (int k = 0; k < StepsPerLevel; k++)
        {
            // 첫 칸 디딤면 = 시작 높이 + 한 단 (내려가는 계단이면 한 단 아래)
            float stepTop = yFrom + rise * (k + 1);
            float a = from + depth * k, b = from + depth * (k + 1);
            if (alongX)
                RegionMeshKit.Block("Step", structure, W(a, stepBottom, lo), W(b, stepTop, hi), m.path);
            else
                RegionMeshKit.Block("Step", structure, W(lo, stepBottom, a), W(hi, stepTop, b), m.path);
        }
        if (alongX) AddZone(from, to, lo, hi, yFrom, yTo, true);
        else AddZone(lo, hi, from, to, yFrom, yTo, false);
    }

    private static void CorridorCeiling(bool alongX, float from, float to, float lo, float hi, float y)
    {
        if (to - from < 0.01f) return;
        if (alongX)
            RegionMeshKit.Block("CorridorCeiling", structure, W(from, y, lo - 0.3f), W(to, y + SlabThickness, hi + 0.3f), m.cliffRock);
        else
            RegionMeshKit.Block("CorridorCeiling", structure, W(lo - 0.3f, y, from), W(hi + 0.3f, y + SlabThickness, to), m.cliffRock);
    }

    // 천장 높이가 바뀌는 자리를 막는 세운 판 (두께 0.3m)
    private static void CorridorDrop(bool alongX, float at, float lo, float hi, float yLow, float yHigh)
    {
        if (alongX)
            RegionMeshKit.Block("CeilingStep", structure, W(at - 0.15f, yLow, lo - 0.3f), W(at + 0.15f, yHigh + SlabThickness, hi + 0.3f), m.cliffRock);
        else
            RegionMeshKit.Block("CeilingStep", structure, W(lo - 0.3f, yLow, at - 0.15f), W(hi + 0.3f, yHigh + SlabThickness, at + 0.15f), m.cliffRock);
    }

    // 입구 방 남쪽: 위로 올라가는 짧은 계단 통로 (내려온 길). 위쪽이 무너져 막혔다.
    // 도착한 뒤 돌아보면 "저 계단으로 내려왔고 뒤가 무너졌다"가 보인다 (CLAUDE.md 11번).
    private static void BuildEntryStair(Room r)
    {
        float cx = r.rect.center.x;
        float z0 = r.rect.yMin;
        float y = r.FloorY;
        for (int k = 0; k < 8; k++)
        {
            float stepTop = y + 0.25f * (k + 1);
            RegionMeshKit.Block("EntryStep", structure, W(cx - 1f, y - SlabThickness, z0 - 0.5f * (k + 1)), W(cx + 1f, stepTop, z0 - 0.5f * k), m.path);
        }
        RegionMeshKit.Block("EntryLanding", structure, W(cx - 1f, y + 2f - SlabThickness, z0 - 6f), W(cx + 1f, y + 2f, z0 - 4f), m.path);
        WallAlongZ("EntryStairWall", cx - 1f, z0 - 6f, z0, y, y + 4.6f);
        WallAlongZ("EntryStairWall", cx + 1f, z0 - 6f, z0, y, y + 4.6f);
        RegionMeshKit.Block("EntryStairRoof", structure, W(cx - 1.3f, y + 4.6f, z0 - 6.2f), W(cx + 1.3f, y + 5f, z0), m.cliffRock);
        // 계단 지붕(+4.6)과 방 남쪽 벽 꼭대기(방 천장 + 0.4m) 사이 틈을 막는 머릿돌
        RegionMeshKit.Block("EntryHeader", structure, W(cx - 1.3f, r.CeilingY, z0 - 0.3f), W(cx + 1.3f, y + 5f, z0 + 0.3f), m.cliffRock);
        RegionMeshKit.Block("EntryStairEnd", structure, W(cx - 1.3f, y, z0 - 6.4f), W(cx + 1.3f, y + 5f, z0 - 6.1f), m.cliffRock);
        // 무너진 더미: 돌 질감 큰 덩어리가 계단 위쪽을 천장까지 막는다 + 깨진 마름돌 조각
        Mesh rock = NatureMeshLibrary.GetLumpySphere("Lumpy_Rock_Big", 2, 0.18f, 61);
        GameObject pile = RegionMeshKit.Place("CollapsePile", structure, rock, RubbleMaterial(), W(cx, y + 2.9f, z0 - 4.9f), Quaternion.identity, RegionMeshKit.ColliderKind.None);
        pile.transform.localScale = new Vector3(1.35f, 2.2f, 1.9f);
        pile.AddComponent<SphereCollider>().radius = 0.85f;
        MasonryChunk(structure, W(cx - 0.45f, y + 1.5f, z0 - 2.75f), 0.65f, 10f, 1);
        MasonryChunk(structure, W(cx + 0.4f, y + 1.75f, z0 - 3.25f), 0.8f, 77f, 2);
        RegionMeshKit.InvisibleWall(structure, W(cx, y + 2.4f, z0 - 3.1f), new Vector3(2f, 4.8f, 0.4f));
    }

    // 출구 방 북쪽: 10칸 계단으로 2.5m 올라가 층계참. 층계참 끝은 다음 지역으로 가는 통로 자리 (보이지 않는 벽 + 바깥 빛).
    private static void BuildExitStair(Room r)
    {
        float cx = r.rect.center.x;
        float z1 = r.rect.yMax;
        float y = r.FloorY;
        float landing = y + 1f;
        // 북쪽 벽 문을 지나 4칸(한 칸 0.25m, 깊이 0.5m)으로 1m 올라간 뒤 2m 층계참.
        for (int k = 0; k < 4; k++)
        {
            float stepTop = y + 0.25f * (k + 1);
            RegionMeshKit.Block("ExitStep", structure, W(cx - 1.5f, y - SlabThickness, z1 + 0.5f * k), W(cx + 1.5f, stepTop, z1 + 0.5f * (k + 1)), m.path);
        }
        AddZone(cx - 1.5f, cx + 1.5f, z1, z1 + 2f, y, landing, false);
        RegionMeshKit.Block("ExitLanding", structure, W(cx - 1.5f, landing - SlabThickness, z1 + 2f), W(cx + 1.5f, landing, z1 + 4f), m.path);
        AddZone(cx - 1.5f, cx + 1.5f, z1 + 2f, z1 + 4f, landing, landing, false);
        // 지붕 = 층계참 + 3m. 방 북쪽 벽 꼭대기(방 천장 + 0.4m)보다 낮게 둬서 벽과 지붕 사이에 틈이 생기지 않는다.
        WallAlongZ("ExitWall", cx - 1.5f, z1, z1 + 4f, y, landing + 3f);
        WallAlongZ("ExitWall", cx + 1.5f, z1, z1 + 4f, y, landing + 3f);
        RegionMeshKit.Block("ExitRoof", structure, W(cx - 1.8f, landing + 3f, z1), W(cx + 1.8f, landing + 3.4f, z1 + 4f), m.cliffRock);
        RegionMeshKit.InvisibleWall(structure, W(cx, landing + 2f, z1 + 4.2f), new Vector3(3.4f, 4f, 0.4f));
        // 통로 끝 너머: 밝은 바깥이 보이는 대신 짙은 바위로 막는다 (뒷면이 허공이 아니게)
        RegionMeshKit.Block("ExitBack", structure, W(cx - 1.8f, y - SlabThickness, z1 + 4.4f), W(cx + 1.8f, landing + 3.4f, z1 + 4.8f), m.cliffRock);

        // 바깥에서 들어오는 저녁빛 (출구를 알려 준다). 그림자 없음.
        GameObject light = new GameObject("ExitDaylight");
        light.transform.SetParent(structure, false);
        light.transform.SetPositionAndRotation(W(cx, landing + 2.5f, z1 + 3.8f), Quaternion.Euler(35f, 180f, 0f));
        Light spot = light.AddComponent<Light>();
        spot.type = LightType.Spot;
        spot.color = TestMapMaterials.HexColor("#FFC49A");
        spot.intensity = 6f;
        spot.range = 14f;
        spot.spotAngle = 80f;
        spot.shadows = LightShadows.None;
    }

    // ================================================================== 3) 소품

    private static void BuildTorches(Transform props)
    {
        Material iron = RegionMeshKit.IronMaterial();
        Material flame = RegionMeshKit.GlowMaterial("M_Region_TorchFlame", "#FFB070", 2.2f);
        for (int i = 0; i < rooms.Length; i++)
        {
            Room r = rooms[i];
            int placed = 0;
            // 문이 없는 벽 가운데에 하나씩, 방마다 최대 둘 (서 → 동 → 남 → 북 순으로 찾는다)
            for (int side = 0; side < 4 && placed < 2; side++)
            {
                if (SideHasDoor(r, side))
                {
                    continue;
                }
                Vector3 wallPoint;
                Vector3 outward;
                float y = r.FloorY + 1.9f; // 바닥에서 1.9m (손 닿는 높이, 머리 위 아님)
                switch (side)
                {
                    case 0: wallPoint = W(r.rect.xMin + WallThickness * 0.5f, y, r.rect.center.y); outward = Vector3.right; break;
                    case 1: wallPoint = W(r.rect.xMax - WallThickness * 0.5f, y, r.rect.center.y); outward = Vector3.left; break;
                    case 2: wallPoint = W(r.rect.center.x, y, r.rect.yMin + WallThickness * 0.5f); outward = Vector3.forward; break;
                    default: wallPoint = W(r.rect.center.x, y, r.rect.yMax - WallThickness * 0.5f); outward = Vector3.back; break;
                }
                Light torchLight = RegionMeshKit.Torch(props, wallPoint, outward, m.plankDark, iron, flame);
                if (torchLight != null)
                {
                    torchLight.range = Mathf.Min(torchLight.range, Mathf.Max(r.rect.width, r.rect.height) * 0.9f);
                }
                placed++;
            }
        }
    }

    // side: 0 서, 1 동, 2 남, 3 북. 그 벽에 문(또는 계단 통로)이 있는지
    private static bool SideHasDoor(Room r, int side)
    {
        if (side == 2 && r == startRoom) return true;
        if (side == 3 && r == exitRoom) return true;
        for (int i = 0; i < r.links.Count; i++)
        {
            Link link = r.links[i];
            int linkSide = link.alongX ? (link.a == r ? 1 : 0) : (link.a == r ? 3 : 2);
            if (linkSide == side) return true;
        }
        return false;
    }

    // 방 구석 소품: 통 무더기, 상자, 무너진 돌. 문 앞(문 구멍 ±1.5m)은 비운다 (문은 모서리에서 3.2m 안쪽이라 구석과 안 겹친다).
    private static void BuildRoomDressing(Transform props, System.Random random)
    {
        Material iron = RegionMeshKit.IronMaterial();
        for (int i = 0; i < rooms.Length; i++)
        {
            Room r = rooms[i];
            if (r == exitRoom)
            {
                continue;
            }
            float y = r.FloorY;
            // 구석 네 곳 중 둘에 소품 (방마다 다른 구석)
            int first = random.Next(4);
            for (int k = 0; k < 2; k++)
            {
                int corner = (first + k * 2) % 4;
                float sx = corner % 2 == 0 ? -1f : 1f;
                float sz = corner < 2 ? -1f : 1f;
                float x = r.rect.center.x + sx * (r.rect.width * 0.5f - 1.0f);
                float z = r.rect.center.y + sz * (r.rect.height * 0.5f - 1.0f);
                int kind = random.Next(3);
                if (kind == 0)
                {
                    RegionMeshKit.Barrel(props, W(x, y, z), 0.38f, m.crateWood, iron, 0, (float)random.NextDouble() * 360f);
                    RegionMeshKit.Barrel(props, W(x - sx * 0.85f, y, z), 0.36f, m.crateWood, iron, 1, (float)random.NextDouble() * 360f);
                    RegionMeshKit.Barrel(props, W(x, y, z - sz * 0.85f), 0.34f, m.crateWood, iron, 2, (float)random.NextDouble() * 360f);
                }
                else if (kind == 1)
                {
                    RegionMeshKit.Crate(props, W(x, y, z), 0.8f, (float)random.NextDouble() * 30f - 15f, m.crateWood);
                    RegionMeshKit.Crate(props, W(x - sx * 0.95f, y, z + sz * 0.05f), 0.6f, (float)random.NextDouble() * 40f, m.crateWood);
                }
                else
                {
                    MasonryChunk(props, W(x, y, z), 0.7f + (float)random.NextDouble() * 0.3f, (float)random.NextDouble() * 360f, 3 + random.Next(4));
                    MasonryChunk(props, W(x - sx * 0.8f, y, z + sz * 0.1f), 0.45f, (float)random.NextDouble() * 360f, 3 + random.Next(4));
                }
            }
        }
    }

    // 길잡이: 입구에서 출구까지 가는 방의 바닥에 새긴 화살 무늬 (다음 문 쪽). 조금 어두운 홈이라 가까이 봐야 보인다.
    private static void BuildWayMarkers(Transform props)
    {
        Material groove = EditorAssetUtility.CreateOrLoadLitMaterial("Assets/_Project/Art/Materials/Map/RegionProps", "M_Region_CarvedGroove",
            TestMapMaterials.HexColor("#3A322C"), 0f, null);
        List<Room> route = RouteToExit();
        for (int i = 0; i < route.Count - 1; i++)
        {
            Room r = route[i];
            Vector2 door = DoorPoint(r, LinkBetween(r, route[i + 1]));
            Vector2 toDoor = (door - r.rect.center).normalized;
            Vector2 at = r.rect.center + toDoor * 1.5f;
            FloorArrow(props, at, r.FloorY, toDoor, groove);
        }
    }

    private static void FloorArrow(Transform parent, Vector2 at, float floorY, Vector2 direction, Material groove)
    {
        Quaternion turn = Quaternion.LookRotation(new Vector3(direction.x, 0f, direction.y), Vector3.up);
        Vector3 center = W(at.x, floorY + 0.004f, at.y);
        RegionMeshKit.Place("ArrowShaft", parent, RegionMeshKit.Box(new Vector3(0.09f, 0.008f, 0.8f)), groove, center, turn, RegionMeshKit.ColliderKind.None, false);
        RegionMeshKit.Place("ArrowHead", parent, RegionMeshKit.Box(new Vector3(0.09f, 0.008f, 0.38f)), groove,
            center + turn * new Vector3(-0.1f, 0f, 0.27f), turn * Quaternion.Euler(0f, 35f, 0f), RegionMeshKit.ColliderKind.None, false);
        RegionMeshKit.Place("ArrowHead", parent, RegionMeshKit.Box(new Vector3(0.09f, 0.008f, 0.38f)), groove,
            center + turn * new Vector3(0.1f, 0f, 0.27f), turn * Quaternion.Euler(0f, -35f, 0f), RegionMeshKit.ColliderKind.None, false);
    }

    // ================================================================== 4) 놀이 요소

    private static void PlaceGameplay(Transform root, RegionBuildResult region, Result result, System.Random random)
    {
        List<Vector3> trapPoints = new List<Vector3>();
        List<float> trapYaws = new List<float>();
        List<Vector3> lootPoints = new List<Vector3>();
        List<LootKind> lootKinds = new List<LootKind>();
        List<Vector2> chests = new List<Vector2>();
        List<float> chestYaws = new List<float>();
        List<Vector3> fakeTraps = new List<Vector3>();
        List<TrapKind> trapKinds = new List<TrapKind>(); // trapPoints와 같은 순서
        List<Vector3> fakeLoot = new List<Vector3>();

        for (int i = 0; i < rooms.Length; i++)
        {
            Room r = rooms[i];
            if (r == startRoom || r == exitRoom)
            {
                continue;
            }
            bool deadEnd = r.links.Count == 1;
            Link only = r.links[0];
            Vector2 door = DoorPoint(r, only);
            Vector2 far = r.rect.center + (r.rect.center - door).normalized * (Mathf.Min(r.rect.width, r.rect.height) * 0.5f - 1.4f);
            if (deadEnd)
            {
                // 막다른 방: 안쪽 벽 앞에 상자(최대 4개) 또는 비싼 보물. 문과 보물 사이 한가운데에 함정 (욕심 테스트).
                if (chests.Count < 4 && r.treeDepth % 2 == 0)
                {
                    chests.Add(Local2World(far));
                    Vector2 face = door - far;
                    chestYaws.Add(Mathf.Atan2(face.x, face.y) * Mathf.Rad2Deg); // 상자 앞면이 문 쪽을 본다
                }
                else
                {
                    lootPoints.Add(Floor(far.x, far.y));
                    lootKinds.Add(r.treeDepth > 8 ? LootKind.IdolFragment : LootKind.RoughGem);
                }
                Vector2 trap = Vector2.Lerp(door, far, 0.55f);
                trapPoints.Add(Floor(trap.x, trap.y));
                trapYaws.Add(random.Next(4) * 90f);
                // 막다른 방 함정은 가시 발판과 이빨 덫을 번갈아 (욕심낸 사람이 묶여 있는 동안 남이 먼저 가져갈 수 있다)
                trapKinds.Add(trapKinds.Count % 2 == 0 ? TrapKind.JawTrap : TrapKind.SpikePlate);
            }
            else if (r.big)
            {
                // 큰 방: 기둥 뒤 그늘에 보물 하나 (돌아봐야 보인다)
                float sx = random.Next(2) == 0 ? -1f : 1f, sz = random.Next(2) == 0 ? -1f : 1f;
                Vector2 behind = r.rect.center + new Vector2(sx * (r.rect.width * 0.25f + 0.9f), sz * (r.rect.height * 0.25f + 0.9f));
                lootPoints.Add(Floor(behind.x, behind.y));
                lootKinds.Add(LootKind.OldCoins);
                fakeLoot.Add(Floor(r.rect.center.x - sx * 2f, r.rect.center.y - sz * 1.5f));
            }
            else if (random.Next(3) == 0)
            {
                // 보통 방 셋 중 하나: 구석이 아닌 벽 밑에 작은 보물 (소품과 겹치지 않게 벽 가운데쯤)
                Vector2 spot = new Vector2(r.rect.center.x + (r.rect.width * 0.5f - 1.2f) * (random.Next(2) == 0 ? -1f : 1f), r.rect.center.y + 0.6f);
                lootPoints.Add(Floor(spot.x, spot.y));
                lootKinds.Add(random.Next(2) == 0 ? LootKind.OldCoins : LootKind.ExplorerPouch);
            }
            else
            {
                fakeTraps.Add(Floor(r.rect.center.x + 1.2f, r.rect.center.y - 0.8f));
            }
        }

        // 복도 함정: 층이 같은(계단 없는) 복도 중 길 깊이가 깊은 곳부터 몇 개. 복도 한가운데 (피할 곳이 없다)
        List<Link> flat = new List<Link>();
        foreach (Link link in allLinks)
        {
            if (link.a.level == link.b.level)
            {
                flat.Add(link);
            }
        }
        flat.Sort((x, y) => Mathf.Max(y.a.treeDepth, y.b.treeDepth).CompareTo(Mathf.Max(x.a.treeDepth, x.b.treeDepth)));
        for (int i = 0; i < flat.Count && trapPoints.Count < 14; i += 2)
        {
            Vector2 mid = CorridorMiddle(flat[i]);
            trapPoints.Add(Floor(mid.x, mid.y));
            trapYaws.Add(flat[i].alongX ? 90f : 0f);
            trapKinds.Add(TrapKind.SpikePlate); // 복도 한가운데: 피할 곳 없는 가시 발판
        }
        for (int i = 1; i < flat.Count && fakeTraps.Count < 8; i += 2)
        {
            Vector2 mid = CorridorMiddle(flat[i]);
            fakeTraps.Add(Floor(mid.x, mid.y));
        }

        List<WideTrapMix.Plan> trapPlans = new List<WideTrapMix.Plan>();
        for (int i = 0; i < trapPoints.Count; i++)
        {
            trapPlans.Add(new WideTrapMix.Plan(trapKinds[i], trapPoints[i], trapYaws[i]));
        }
        region.traps = WideTrapMix.Build(root, m, trapPlans, true);
        region.treasureKinds = lootKinds.ToArray();
        region.treasures = RegionContentBuilder.BuildTreasures(root, m, lootPoints.ToArray(), region.treasureKinds);
        region.fakeTrapSpots = RegionContentBuilder.CreateSpots(root, "FakeTrapSpot", fakeTraps.ToArray());
        region.fakeTreasureSpots = RegionContentBuilder.CreateSpots(root, "FakeTreasureSpot", fakeLoot.ToArray());
        result.chestPositions = chests.ToArray();
        result.chestYaws = chestYaws.ToArray();
    }

    // ================================================================== 5) 길 검사 목록

    // 입구 → 출구 길 + 막다른 방마다 가지 길. ProtectedZoneCheck가 이 길을 사람 몸으로 걸어 본다.
    private static List<ProtectedZoneCheck.Route> BuildRoutes()
    {
        List<ProtectedZoneCheck.Route> routes = new List<ProtectedZoneCheck.Route>();
        List<Room> main = RouteToExit();
        List<Vector2> points = new List<Vector2> { Local2World(new Vector2(startRoom.rect.center.x, startRoom.rect.yMin + 2.5f)) };
        for (int i = 0; i < main.Count - 1; i++)
        {
            AppendLeg(points, main[i], main[i + 1]);
        }
        points.Add(Local2World(new Vector2(exitRoom.rect.center.x, exitRoom.rect.yMax + 3f)));
        routes.Add(new ProtectedZoneCheck.Route { name = "던전 본길", points = points.ToArray(), halfWidth = 1.1f });

        for (int i = 0; i < rooms.Length; i++)
        {
            Room r = rooms[i];
            if (r.links.Count != 1 || r == startRoom || r == exitRoom || r.parent < 0)
            {
                continue;
            }
            List<Vector2> leg = new List<Vector2> { Local2World(rooms[r.parent].rect.center) };
            AppendLeg(leg, rooms[r.parent], r);
            routes.Add(new ProtectedZoneCheck.Route { name = "막다른 방 " + r.index, points = leg.ToArray(), halfWidth = 1.0f });
        }
        return routes;
    }

    // 방 a 가운데 → a의 문 → 복도 → b의 문 → b 가운데
    private static void AppendLeg(List<Vector2> points, Room a, Room b)
    {
        Link link = LinkBetween(a, b);
        points.Add(Local2World(DoorPoint(a, link)));
        points.Add(Local2World(DoorPoint(b, link)));
        points.Add(Local2World(b.rect.center));
    }

    private static List<Room> RouteToExit()
    {
        List<Room> route = new List<Room>();
        Room r = exitRoom;
        while (r != null)
        {
            route.Add(r);
            r = r.parent >= 0 ? rooms[r.parent] : null;
        }
        route.Reverse();
        return route;
    }

    private static Link LinkBetween(Room a, Room b)
    {
        for (int i = 0; i < a.links.Count; i++)
        {
            if (a.links[i].Other(a) == b) return a.links[i];
        }
        return null;
    }

    // 방 r 쪽 문 구멍 가운데 (방 안쪽으로 0.6m 들어온 바닥 점, 지역 기준 x, z)
    private static Vector2 DoorPoint(Room r, Link link)
    {
        if (link.alongX)
        {
            float x = link.a == r ? r.rect.xMax - 0.6f : r.rect.xMin + 0.6f;
            return new Vector2(x, link.line);
        }
        float z = link.a == r ? r.rect.yMax - 0.6f : r.rect.yMin + 0.6f;
        return new Vector2(link.line, z);
    }

    // 복도 한가운데 (지역 기준 x, z)
    private static Vector2 CorridorMiddle(Link link)
    {
        if (link.alongX)
        {
            return new Vector2((link.a.rect.xMax + link.b.rect.xMin) * 0.5f, link.line);
        }
        return new Vector2(link.line, (link.a.rect.yMax + link.b.rect.yMin) * 0.5f);
    }

    // ================================================================== 짓는 도구

    private static Vector3 W(float x, float y, float z)
    {
        return origin + new Vector3(x, y, z);
    }

    private static Vector2 Local2World(Vector2 local)
    {
        return new Vector2(origin.x + local.x, origin.z + local.y);
    }

    private static Vector3 Floor(float x, float z)
    {
        return W(x, LocalGroundHeight(x, z), z);
    }

    // z가 일정한 벽 (동서로 뻗는다). 바닥 아래·천장 위까지 조금 더 세워 틈이 안 보이게.
    private static void WallAlongX(string name, float z, float x0, float x1, float floorY, float ceilingY, params Gap[] gaps)
    {
        float bottom = floorY - SlabThickness;
        float top = ceilingY + SlabThickness;
        float cursor = x0 - WallThickness * 0.5f;
        for (int i = 0; i <= gaps.Length; i++)
        {
            float segmentEnd = i < gaps.Length ? gaps[i].from : x1 + WallThickness * 0.5f;
            if (segmentEnd - cursor > 0.01f)
            {
                RegionMeshKit.Block(name, structure, W(cursor, bottom, z - WallThickness * 0.5f), W(segmentEnd, top, z + WallThickness * 0.5f), m.cliffRock);
            }
            if (i < gaps.Length)
            {
                if (gaps[i].lintelY < top)
                {
                    RegionMeshKit.Block(name + "Lintel", structure, W(gaps[i].from, gaps[i].lintelY, z - WallThickness * 0.5f), W(gaps[i].to, top, z + WallThickness * 0.5f), m.cliffRock);
                }
                cursor = gaps[i].to;
            }
        }
    }

    // x가 일정한 벽 (남북으로 뻗는다)
    private static void WallAlongZ(string name, float x, float z0, float z1, float floorY, float ceilingY, params Gap[] gaps)
    {
        float bottom = floorY - SlabThickness;
        float top = ceilingY + SlabThickness;
        float cursor = z0 - WallThickness * 0.5f;
        for (int i = 0; i <= gaps.Length; i++)
        {
            float segmentEnd = i < gaps.Length ? gaps[i].from : z1 + WallThickness * 0.5f;
            if (segmentEnd - cursor > 0.01f)
            {
                RegionMeshKit.Block(name, structure, W(x - WallThickness * 0.5f, bottom, cursor), W(x + WallThickness * 0.5f, top, segmentEnd), m.cliffRock);
            }
            if (i < gaps.Length)
            {
                if (gaps[i].lintelY < top)
                {
                    RegionMeshKit.Block(name + "Lintel", structure, W(x - WallThickness * 0.5f, gaps[i].lintelY, gaps[i].from), W(x + WallThickness * 0.5f, top, gaps[i].to), m.cliffRock);
                }
                cursor = gaps[i].to;
            }
        }
    }

    // 깨진 마름돌 덩어리 (바닥 점 위). 무릎 넘는 돌무더기라 충돌체로 막는다.
    private static void MasonryChunk(Transform parent, Vector3 floorPoint, float scale, float yaw, int seed)
    {
        GameObject chunk = RegionMeshKit.Place("MasonryRubble", parent, PropMeshKit.MasonryRubble(seed), m.path,
            floorPoint, Quaternion.Euler(0f, yaw, 0f), RegionMeshKit.ColliderKind.None);
        chunk.transform.localScale = Vector3.one * scale;
        BoxCollider box = chunk.AddComponent<BoxCollider>();
        Bounds bounds = chunk.GetComponent<MeshFilter>().sharedMesh.bounds;
        box.center = bounds.center;
        box.size = bounds.size * 0.85f;
    }

    private static Material RubbleMaterial()
    {
        return EditorAssetUtility.CreateOrLoadPhotoMaterial("Assets/_Project/Art/Materials/Map/RegionProps", "M_Dungeon_Rubble",
            "cave-rock-wall", TestMapMaterials.HexColor("#9C8C80"), 0.12f, 1f, 1.2f);
    }

    private static void AddZone(float x0, float x1, float z0, float z1, float yStart, float yEnd, bool alongX)
    {
        zones.Add(new FloorZone { area = Rect.MinMaxRect(x0, z0, x1, z1), yStart = yStart, yEnd = yEnd, alongX = alongX });
    }

    private static float LocalGroundHeight(float x, float z)
    {
        Vector2 p = new Vector2(x, z);
        for (int i = 0; i < zones.Count; i++)
        {
            FloorZone zone = zones[i];
            if (!zone.area.Contains(p))
            {
                continue;
            }
            float t = zone.alongX
                ? Mathf.InverseLerp(zone.area.xMin, zone.area.xMax, x)
                : Mathf.InverseLerp(zone.area.yMin, zone.area.yMax, z);
            return Mathf.Lerp(zone.yStart, zone.yEnd, t);
        }
        return 0f;
    }

    /// <summary>월드 (x, z) → 바닥 높이 (월드). 보상 시스템이 상자를 놓을 때 쓴다.</summary>
    public static float GroundHeight(float x, float z)
    {
        return origin.y + LocalGroundHeight(x - origin.x, z - origin.z);
    }
}
