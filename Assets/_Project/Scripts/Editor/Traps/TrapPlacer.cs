// =============================================================================
// TrapPlacer.cs  (에디터 전용)
// 역할: 진짜 함정 하나를 맵에 "놓는" 한 줄짜리 입구. 모양 만들기 → 자리 잡기(땅에 맞춤) → 받침 → Trap 붙이기 → 받침 연결.
//       맵 만들기 도구(넓은 협곡, 지역 빌더, 함정 전시장)가 새 함정을 놓을 때 이 함수 하나만 부르면 된다.
// 붙이는 곳: 어디에도 붙이지 않는다.
//
// 어느 맵에서나 쓸 수 있는 종류: 가시 발판, 이빨 덫, 굴러오는 바위, 포자 버섯, 벽 창 (땅 높이를 광선으로 잰다).
// 테스트 맵 전용 종류: 올가미, 흔들 통나무, 독침 바위, 꺼지는 땅 (받침이 테스트 맵 땅 공식 TestMapLayout을 쓴다).
//   그런 종류를 다른 맵에 놓으면 받침 나무·바위가 뜨거나 묻히므로 Console(콘솔)에 경고만 하고 놓는다.
//
// 놓는 자리 고르는 법 (CLAUDE.md 11번 + 심리전):
//   - 이빨 덫: 보물·상자 바로 앞, 좁은 길목. 욕심낸 사람이 묶인다.
//   - 굴러오는 바위: 한 줄로 걷게 되는 길. 줄(루트)에서 앞쪽 3.5m가 맞는 띠. 왼쪽(-X) 6m에 둔덕이 들어갈 빈 땅이 필요하다.
//   - 벽 창: 길 오른쪽(+X)에 벽이 설 자리. 발판에서 앞쪽 3.2m가 맞는 띠.
//   종류별 놓는 자리 규칙은 TrapPlacementRules(숫자)와 TrapGate(적용)에 있다 (CLAUDE.md 11번 "함정 배치").
//   - 포자 버섯: 시야가 가려지는 굽은 길, 갈림길. 함정 아닌 버섯 무리도 근처에 같이 두면 외워서 피할 수 없다.
// =============================================================================
using UnityEngine;

public static class TrapPlacer
{
    /// <summary>
    /// 진짜 함정을 worldPosition(땅 위 점)에 yaw(도) 방향으로 놓는다. 앞(+Z) = 길이 이어지는 방향.
    /// traps: 함정 루트를 넣을 부모 (환각이 숨기는 쪽). supports: 받침을 넣을 부모 (늘 보이는 쪽).
    /// bait: 미끼(보물·상자) 자리. pathDistance: 레이아웃의 "길까지 거리" 함수. 둘 다 배치 규칙(TrapGate)이 쓴다.
    /// applyPlacementRules: false면 규칙을 건너뛴다 (함정 전시장처럼 일부러 한가운데 놓는 곳).
    /// </summary>
    public static Trap Place(TrapKind kind, string name, Transform traps, Transform supports, TestMapMaterials materials,
        Vector3 worldPosition, float yaw, bool indoor = false, Vector2? bait = null,
        System.Func<float, float, float> pathDistance = null, bool applyPlacementRules = true)
    {
        if (DependsOnTestMapLayout(kind))
        {
            Debug.LogWarning("[TrapPlacer] " + kind + "의 받침은 테스트 맵 땅 공식을 씁니다. 다른 맵에서는 받침이 뜨거나 묻힐 수 있어요: " + name);
        }

        GameObject shape = TrapShapeBuilder.CreateTrapShape(kind, name, traps, materials, indoor);
        float ground = ExtraTrapShapes.GroundHeightAt(worldPosition, worldPosition.y);
        shape.transform.SetPositionAndRotation(new Vector3(worldPosition.x, ground, worldPosition.z), Quaternion.Euler(0f, yaw, 0f));
        if (LiesFlatOnGround(kind))
        {
            TrapShapeBuilder.FitToGround(shape.transform); // 비탈에 맞춰 눕힌다 (판 가장자리가 뜨지 않게)
        }

        if (TrapGate.RoleOf(kind) == TrapSiteRole.Tripwire)
        {
            TripwireFit.Fit(shape.transform); // 줄 양 끝을 각자 땅 높이에 건다 (비탈에서 파묻히거나 뜨지 않게)
        }

        Transform support = TrapShapeBuilder.CreateSupport(kind, shape, supports, materials);
        Trap trap = TrapShapeBuilder.AddRealTrap(shape, kind, materials);
        TrapShapeBuilder.LinkSupport(trap, support);
        if (applyPlacementRules)
        {
            // 종류별 배치 규칙: 열린 땅이면 바위로 길목·둥지를 만든다 (함정 전시장은 끈다)
            TrapGate.Apply(kind, name, shape.transform.position, yaw, bait, pathDistance, indoor, shape.transform, supports, materials);
        }
        // 둘레 바위까지 놓은 뒤에, 바위 속으로 들어간 풀줄기 덮개를 정리한다 (바위가 풀을 뚫고 나오지 않게)
        TrapShapeBuilder.TrimStalksAgainstSolids(shape);
        return trap;
    }

    /// <summary>땅에 깔리는 판 모양이라 비탈에 맞춰 눕혀야 하는 종류.</summary>
    public static bool LiesFlatOnGround(TrapKind kind)
    {
        return kind == TrapKind.SpikePlate || kind == TrapKind.Snare || kind == TrapKind.JawTrap
            || kind == TrapKind.SporePuff || kind == TrapKind.SpearWall;
    }

    /// <summary>
    /// 받침이 테스트 맵 땅 공식(TestMapLayout)에 묶여 있는 종류. 구덩이만 남았다: 구덩이는 테스트 맵 지형에 미리 파여 있어야 한다.
    /// (올가미·흔들 통나무·독침 바위 받침은 TrapGround로 실제 땅 높이를 재서 어느 맵에서나 놓을 수 있다.)
    /// </summary>
    public static bool DependsOnTestMapLayout(TrapKind kind)
    {
        return kind == TrapKind.Pitfall;
    }
}
