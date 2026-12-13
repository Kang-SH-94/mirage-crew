// =============================================================================
// RegionBuildResult.cs  (에디터 전용)
// 역할: 지역 내용 빌더(동굴·던전·유적)가 지역 하나를 만든 뒤 돌려주는 결과 묶음.
//       지역별 테스트 씬(RegionTestSceneBuilder)과 여러 지역을 이어 붙이는 탐험 맵이 같은 결과를 받아
//       플레이어 시작 자리, 환각 시스템, 보상 시스템, 지역 분위기를 연결한다.
// 붙이는 곳: 어디에도 붙이지 않는다 (값만 담는 그릇).
//
// 왜 결과를 묶어서 돌려주나:
//   지역 빌더는 "지역 안의 것"(지형, 장식, 빛, 함정, 보물)만 만든다. 플레이어·카메라·HUD 같은 "씬 껍데기"는
//   부르는 쪽이 만든다. 그래야 같은 지역을 혼자 테스트할 때와 15분 탐험 맵에 이어 붙일 때 똑같이 쓸 수 있다.
// =============================================================================
using System;
using UnityEngine;

public class RegionBuildResult
{
    /// <summary>어떤 지역인지 (분위기 종류)</summary>
    public RegionStyle style;

    /// <summary>지역의 모든 물체가 들어 있는 부모. 지역을 끄고 켤 때 이것 하나만 SetActive 하면 된다.</summary>
    public Transform root;

    /// <summary>플레이어가 들어오는 곳 (바닥 위 점, 월드 좌표). 테스트 씬은 여기서 시작한다.</summary>
    public Vector3 entrance;

    /// <summary>다음 지역으로 나가는 곳 (바닥 위 점, 월드 좌표).</summary>
    public Vector3 exit;

    // 들어온 길로 되돌아가는 통로 상자 자리 (바닥 높이). 되돌아갈 수 없는 지역은 hasReturn = false.
    // 2026-12-13 테스트: "동굴에 들어왔는데 여기는 막을 필요가 없어 보여, 되돌아갈 수도 있게 해 줘" → 동굴 입구 사다리를 오르면 캠프 1로 돌아간다.
    public bool hasReturn;
    public Vector3 returnExit;

    // 다음 지역에서 되돌아왔을 때 이 지역에서 서는 자리 (바닥 위 점, 월드 좌표). 이 지역의 사다리 구역 밖이어야 한다.
    public bool hasArrivalFromNext;
    public Vector3 arrivalFromNext;

    /// <summary>진짜 함정. 배열 순서가 함정 번호(id)다 (환각 시스템이 번호로 주고받는다).</summary>
    public Trap[] traps = new Trap[0];

    /// <summary>환각 속 가짜 함정이 나타날 수 있는 자리 (위치·방향만 있는 빈 오브젝트).</summary>
    public Transform[] fakeTrapSpots = new Transform[0];

    /// <summary>환각 속 가짜 보물이 나타날 수 있는 자리.</summary>
    public Transform[] fakeTreasureSpots = new Transform[0];

    /// <summary>
    /// 진짜 보물. 번호(pickupId)와 보상 서버 연결은 부르는 쪽이 한다 (여러 지역을 이으면 번호가 이어져야 해서).
    /// </summary>
    public TreasurePickup[] treasures = new TreasurePickup[0];

    /// <summary>treasures와 같은 순서의 보물 종류 (값어치는 종류로 정해진다).</summary>
    public LootKind[] treasureKinds = new LootKind[0];

    /// <summary>이 지역의 분위기 (하늘·해·주변광·안개·후처리·랜턴 필요 여부). RegionLookSwitcher에 넣는다.</summary>
    public RegionLookSwitcher.RegionLook look;

    /// <summary>
    /// 월드 (x, z) → 바닥 높이. 지역 안에 물건을 더 놓을 때 땅에 붙이려고 쓴다.
    /// Func&lt;float, float, float&gt; = "숫자 둘을 받아 숫자 하나를 돌려주는 함수"를 담는 칸.
    /// </summary>
    public Func<float, float, float> groundHeight;
}
