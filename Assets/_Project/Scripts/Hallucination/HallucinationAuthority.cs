// =============================================================================
// HallucinationAuthority.cs
// 역할: 환각의 "서버 역할". 지역이 시작될 때 환각 배정을 하고, 정답을 혼자만 들고 있다.
//       화면 쪽(HallucinationView)에는 "무엇을 숨기고 어디에 무엇을 그릴지"만 보낸다.
//       화면 쪽이 물체를 만졌다고 알려 오면, 그게 신기루였는지 판정해서 결과만 돌려준다.
// 붙이는 곳: 씬의 HallucinationSystem 오브젝트 (맵 빌더가 만든다). 지역마다 하나.
//
// 지금은 혼자 하는 프로토타입이라 같은 컴퓨터 안에서 함수로 부르지만,
// 멀티플레이를 붙이면 이 스크립트는 서버(방장)에서만 돌고, 아래 두 통로만 네트워크 메시지로 바뀐다.
//   보내기: localPlayerView.ApplyView(...)        → "이 플레이어에게만" 보내는 메시지
//   받기:   ResolveSightingTouch(번호, 만진 사람)  → 플레이어가 보내는 "만졌어요" 메시지 (가짜 보물이면 여기서 피해를 준다)
//
// 지금 남아 있는 한계 (멀티 때 고칠 것):
//   진짜 함정은 씬에 미리 놓여 있어서 이 목록을 거치지 않는다. 멀티에서는 진짜 함정도 서버가
//   같은 "보여 줄 목록"으로 보내야, 클라이언트가 진짜와 가짜를 구분할 방법이 완전히 없어진다.
// =============================================================================
using System;
using System.Collections.Generic;
using UnityEngine;

public class HallucinationAuthority : MonoBehaviour
{
    [Header("규칙")]
    [SerializeField, Tooltip("환각 확률, 숨길 함정 비율, 가짜 개수")]
    private HallucinationRules rules = new HallucinationRules();

    [SerializeField, Tooltip("Random = 확률대로. AlwaysOn/AlwaysOff는 테스트용 (게임에서 F8로도 바꿀 수 있다)")]
    private HallucinationForceMode forceMode = HallucinationForceMode.Random;

    [SerializeField, Tooltip("0이면 지역마다 무작위. 0이 아니면 이 숫자로 고정 (버그를 똑같이 다시 볼 때)")]
    private int fixedSeed = 0;

    [Header("이 지역의 물체 (맵 빌더가 채운다)")]
    [SerializeField, Tooltip("진짜 함정 목록. 순서 번호가 함정의 id다. HallucinationView의 목록과 순서가 같아야 한다")]
    private Trap[] realTraps;

    [SerializeField, Tooltip("환각으로 숨기지 않는 함정 종류. 꺼지는 땅은 지형에 구덩이가 실제로 파여 있어서, 덮개만 숨기면 구덩이가 그대로 보인다")]
    private TrapKind[] unhideableKinds = { TrapKind.Pitfall };

    [SerializeField, Tooltip("가짜 함정이 나타날 수 있는 후보 자리. 위치와 회전을 쓴다")]
    private Transform[] fakeTrapSpots;

    [SerializeField, Tooltip("가짜 보물이 나타날 수 있는 후보 자리")]
    private Transform[] fakeTreasureSpots;

    [Header("가짜 보물 = 신기루 함정")]
    [SerializeField, Tooltip("가짜 보물을 만졌을 때 받는 피해 (체력 100 기준). 진짜 함정(25)보다 약하게")]
    private int fakeTreasureDamage = 10;

    [SerializeField, Tooltip("가짜 보물을 만진 뒤 느려지는 시간 (초). 손에 모래가 흘러내려 허둥대는 느낌")]
    private float fakeTreasureSlowSeconds = 2f;

    [SerializeField, Range(0.1f, 1f), Tooltip("느려졌을 때 속도 배율. 0.6이면 60% 속도")]
    private float fakeTreasureSlowMultiplier = 0.6f;

    [Header("연결")]
    [SerializeField, Tooltip("이 컴퓨터 플레이어의 화면 쪽. 멀티에서는 플레이어마다 따로 보낸다")]
    private HallucinationView localPlayerView;

    // 지역이 새로 시작됐을 때 알린다. 지금은 디버그 도구만 듣는다.
    public event Action RegionStarted;

    // ---- 서버만 아는 값 (화면 쪽에 그대로 넘기지 않는다) ----
    private HallucinationPlan currentPlan = HallucinationPlan.None;
    private int currentSeed;
    // 아직 살아 있는 신기루: 번호 → (종류, 위치). 만졌을 때 무슨 일이 일어날지 여기서 정한다.
    // Dictionary: 번호로 바로 찾는 표. 처음 크기를 잡아 두면 게임 중에 다시 늘어나지 않는다.
    private readonly Dictionary<int, Sighting> activePhantoms = new Dictionary<int, Sighting>(16);
    private int nextSightingId = 1;
    // 지역마다 새로 만들지 않고 재사용하는 보낼 목록
    private readonly HallucinationViewData viewData = new HallucinationViewData();
    // 숨길 수 있는 진짜 함정의 id(realTraps 순서 번호) 목록. 지역을 시작할 때마다 다시 채운다.
    private readonly List<int> hideableTrapIds = new List<int>(16);

    private void Start()
    {
        StartRegion(fixedSeed != 0 ? fixedSeed : NewRandomSeed());
    }

    /// <summary>
    /// 지역을 시작한다: 환각을 새로 배정하고 화면 쪽에 보여 줄 목록을 보낸다.
    /// 환각은 이 지역이 끝날 때까지 유지되고, 다음 지역에서 다시 정한다.
    /// </summary>
    public void StartRegion(int seed)
    {
        currentSeed = seed;
        CollectHideableTraps();
        // 배정 계산에는 "숨길 수 있는 함정" 수만 넘긴다. 결과 번호는 hideableTrapIds의 몇 번째인지를 뜻한다.
        currentPlan = HallucinationPlanner.CreatePlan(seed, rules, forceMode,
            hideableTrapIds.Count, Count(fakeTrapSpots), Count(fakeTreasureSpots));

        activePhantoms.Clear();
        viewData.Clear();

        for (int i = 0; i < currentPlan.HiddenRealTrapIndices.Count; i++)
        {
            // 몇 번째 "숨길 수 있는 함정"인지 → 진짜 함정 id로 바꿔서 보낸다
            viewData.hiddenTrapIds.Add(hideableTrapIds[currentPlan.HiddenRealTrapIndices[i]]);
        }
        AddSightings(currentPlan.FakeTrapSpotIndices, fakeTrapSpots, SightingKind.Trap);
        AddSightings(currentPlan.FakeTreasureSpotIndices, fakeTreasureSpots, SightingKind.Treasure);

        if (localPlayerView != null)
        {
            localPlayerView.ApplyView(viewData);
        }
        RegionStarted?.Invoke();
    }

    /// <summary>
    /// 화면 쪽에서 "이 번호의 물체를 만졌다"고 알려 오면 결과를 정하고, 피해 같은 실제 결과는 여기서 준다.
    ///   가짜 함정 → Dispel: 아무 일 없이 사라진다.
    ///   가짜 보물 → MirageTrap: 모래로 부서지며 만진 사람이 조금 다치고 잠깐 느려진다.
    /// 같은 번호는 한 번만 처리한다.
    /// toucherHealth / toucherMovement: 만진 사람. 멀티에서는 "누가 보낸 메시지인지"로 서버가 직접 안다.
    /// </summary>
    public SightingTouchResult ResolveSightingTouch(int sightingId, PlayerHealth toucherHealth, PlayerMovement toucherMovement)
    {
        // TryGetValue + Remove: 들어 있었으면 꺼내고 지운다. 두 번째 신호는 못 찾아서 무시된다.
        if (!activePhantoms.TryGetValue(sightingId, out Sighting sighting))
        {
            return SightingTouchResult.Nothing;
        }
        activePhantoms.Remove(sightingId);

        if (sighting.kind != SightingKind.Treasure)
        {
            return SightingTouchResult.Dispel;
        }

        // 신기루 함정: 이 피해는 "진짜"다. 다른 사람 눈에는 보석이 없으니, 혼자 갑자기 다친 것처럼 보인다.
        // (기획: "왜 너만 다쳐?" 하는 의심 거리)
        if (toucherHealth != null && toucherHealth.TakeDamage(fakeTreasureDamage, sighting.position, HitStyle.Sting)
            && toucherMovement != null && fakeTreasureSlowSeconds > 0f)
        {
            toucherMovement.ApplySlow(fakeTreasureSlowMultiplier, fakeTreasureSlowSeconds);
        }
        return SightingTouchResult.MirageTrap;
    }

    // 정답표에서 고른 후보 자리마다 번호를 새로 붙여 "보여 줄 목록"에 넣는다.
    // 번호는 지역이 바뀌어도 계속 늘어나서, 지난 지역의 번호와 겹치지 않는다.
    private void AddSightings(IReadOnlyList<int> spotIndices, Transform[] spots, SightingKind kind)
    {
        for (int i = 0; i < spotIndices.Count; i++)
        {
            Transform spot = spots[spotIndices[i]];
            int id = nextSightingId++;
            Sighting sighting = new Sighting(id, kind, spot.position, spot.eulerAngles.y);
            activePhantoms.Add(id, sighting);
            viewData.sightings.Add(sighting);
        }
    }

    private void CollectHideableTraps()
    {
        hideableTrapIds.Clear();
        if (realTraps == null)
        {
            return;
        }
        for (int i = 0; i < realTraps.Length; i++)
        {
            if (realTraps[i] != null && System.Array.IndexOf(unhideableKinds, realTraps[i].Kind) < 0)
            {
                hideableTrapIds.Add(i);
            }
        }
    }

    private static int Count<T>(T[] array)
    {
        return array != null ? array.Length : 0;
    }

    public static int NewRandomSeed()
    {
        return UnityEngine.Random.Range(1, int.MaxValue);
    }

    // ---------------------------------------------------------------- 디버그 도구 전용
    // 아래는 HallucinationDebugTools(개발용 치트)만 쓴다. 게임 화면 코드는 쓰면 안 된다.

    public HallucinationForceMode ForceMode
    {
        get => forceMode;
        set => forceMode = value;
    }

    public HallucinationPlan DebugCurrentPlan => currentPlan;

    /// <summary>정답표의 "숨긴 함정" 번호(숨길 수 있는 함정 중 몇 번째)를 진짜 함정 id로 바꾼다.</summary>
    public int DebugHiddenTrapId(int planIndex)
    {
        return hideableTrapIds[planIndex];
    }
    public int DebugCurrentSeed => currentSeed;

    public bool DebugIsPhantom(int sightingId)
    {
        return activePhantoms.ContainsKey(sightingId);
    }
}
