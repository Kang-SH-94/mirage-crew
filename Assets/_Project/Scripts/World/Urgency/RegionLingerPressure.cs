// =============================================================================
// RegionLingerPressure.cs
// 역할: "한 지역에 오래 머물면 손해" 압박 (2026-12 사용자가 고른 1번 + 3번).
//   1) 짙어지는 신기루: 지역에 들어온 뒤 5분부터 3분마다 신기루가 한 단계 짙어진다(최대 3단계).
//      환각자 눈에는 먼 곳에 가짜가 하나씩 늘고, 정상인도 가끔 무해한 가짜 함정을 본다 → 오래 있을수록 눈을 덜 믿게 된다.
//   2) 가라앉는 보물: 7분부터 1분 30초마다 아무도 안 주운 보물 하나가 땅속으로 가라앉는다(지역마다 최대 5개).
//      각자 눈의 가짜 보물도 같은 모습으로 가끔 같이 가라앉는다 (끝까지 남은 보물 = 가짜가 되지 않게).
//   아무도 다치지 않고 길도 막히지 않는다. 추리·퍼즐 시간은 그대로 두고 "빨리 정할까, 더 확인할까"만 고르게 한다.
// 붙이는 곳: 씬의 RewardSystem 오브젝트 (보상 시스템 만들기 도구가 붙인다). 모든 PC에 있다.
//
// 누가 무엇을 모르게 되나 (CLAUDE.md 0번, 7번):
//   - 무엇이 늘었는지, 어느 보물이 가라앉을지는 방장·혼자 PC의 서버 역할만 정한다.
//   - "짙어졌다" 안내는 모두에게 같은 때 뜬다. 안내만으로는 내 눈에 가짜가 늘었는지 모른다.
//   - "어딘가에서 보물이 가라앉았다" 안내도 모두에게 같다. 어디인지는 말하지 않는다.
// 성능: 1초에 한 번만 시계를 본다. 새 메모리를 만들지 않는다 (사람 위치 배열은 미리 만든다).
// 켜고 끄기: Inspector의 deepeningEnabled / fadingEnabled (시제품이라 따로 끄고 비교해 볼 수 있게).
// =============================================================================
using UnityEngine;

public class RegionLingerPressure : MonoBehaviour
{
    [Header("켜고 끄기 (시제품)")]
    [SerializeField, Tooltip("짙어지는 신기루 켜기")]
    private bool deepeningEnabled = true;

    [SerializeField, Tooltip("가라앉는 보물 켜기")]
    private bool fadingEnabled = true;

    [Header("짙어지는 신기루")]
    [SerializeField, Min(0f), Tooltip("지역에 들어온 뒤 이 시간(초) 동안은 그대로. 지역 하나는 약 15분이 기준이라 5분")]
    private float deepenCalmSeconds = 300f;

    [SerializeField, Min(1f), Tooltip("그 뒤 몇 초마다 한 단계씩 짙어지나")]
    private float deepenStepSeconds = 180f;

    [SerializeField, Range(0, 5), Tooltip("최대 단계. 단계마다 환각자 눈에 가짜가 하나 는다 (풀 크기 6을 넘지 않게)")]
    private int deepenMaxLevel = 3;

    [Header("가라앉는 보물")]
    [SerializeField, Min(0f), Tooltip("지역에 들어온 뒤 이 시간(초)부터 보물이 가라앉기 시작한다")]
    private float fadeStartSeconds = 420f;

    [SerializeField, Min(1f), Tooltip("그 뒤 몇 초마다 하나씩")]
    private float fadeIntervalSeconds = 90f;

    [SerializeField, Range(0, 20), Tooltip("한 지역에서 가라앉는 최대 개수. 다 사라지면 탐험할 맛이 없어진다")]
    private int maxFadesPerRegion = 5;

    [SerializeField, Min(1f), Tooltip("누군가에게서 이 거리(미터) 안의 보물만 고른다 = 지금 사람들이 있는 지역")]
    private float fadeNearRadius = 150f;

    [SerializeField, Min(0f), Tooltip("모든 사람에게서 이 거리(미터)보다 먼 보물만 가라앉힌다 (손을 뻗던 보물이 눈앞에서 사라지지 않게)")]
    private float fadeMinDistance = 25f;

    [SerializeField, Min(1f), Tooltip("높이 차가 이보다 크면 다른 층(아래 굴 등)으로 보고 고르지 않는다 (미터)")]
    private float fadeMaxHeightDifference = 20f;

    [Header("연결 (보상 시스템 만들기 도구가 채운다)")]
    [SerializeField, Tooltip("보상 서버 역할. 보물을 가라앉히고 소식을 보낸다")]
    private RewardAuthority rewards;

    // 1초에 한 번만 보면 충분하다 (단계는 분 단위로 바뀐다)
    private const float CheckInterval = 1f;
    // 고를 보물이 없을 때 다시 볼 때까지 (초)
    private const float FadeRetrySeconds = 10f;

    private HallucinationAuthority hallucination;
    private HallucinationView localView;
    private RunDirector director;
    private Transform localPlayer;
    private readonly Vector3[] playerPositions = new Vector3[RewardAuthority.MaxPlayers];

    private float regionStartTime;
    private int appliedDeepenLevel;
    private int fadedThisRegion;
    private float nextCheckTime;
    private float nextFadeTryTime;

    // 사람마다 따로 지역을 넘나드는 원정: 지역마다 "처음 누군가 들어온 시각"과 가라앉은 개수를 따로 센다.
    private const int MaxTrackedRegions = 8;
    private readonly float[] regionFirstEntryTime = new float[MaxTrackedRegions];
    private readonly int[] fadedByRegion = new int[MaxTrackedRegions];
    private readonly float[] nextFadeTryByRegion = new float[MaxTrackedRegions];

    private void Awake()
    {
        // 씬에서 한 번만 찾는다. 없는 씬도 있다 (환각 없는 시험 맵 등).
        hallucination = FindAnyObjectByType<HallucinationAuthority>();
        localView = FindAnyObjectByType<HallucinationView>();
        director = FindAnyObjectByType<RunDirector>();
    }

    private void OnEnable()
    {
        if (hallucination != null)
        {
            hallucination.RegionStarted += HandleRegionStarted;
        }
        if (localView != null)
        {
            localView.MirageDeepened += HandleMirageDeepened;
        }
        if (rewards != null)
        {
            rewards.PickupFaded += HandlePickupFaded;
        }
    }

    private void OnDisable()
    {
        if (hallucination != null)
        {
            hallucination.RegionStarted -= HandleRegionStarted;
        }
        if (localView != null)
        {
            localView.MirageDeepened -= HandleMirageDeepened;
        }
        if (rewards != null)
        {
            rewards.PickupFaded -= HandlePickupFaded;
        }
    }

    private void Start()
    {
        if (PlayerInventory.Local != null)
        {
            localPlayer = PlayerInventory.Local.transform; // 가방은 이 PC의 내 대원에 붙어 있다
        }
        ResetClock();
    }

    // 새 지역(처음, 다음 지역, 실패 뒤 다시): 시계를 처음으로. 방장·혼자 PC에서만 불린다.
    private void HandleRegionStarted()
    {
        ResetClock();
    }

    private void ResetClock()
    {
        regionStartTime = Time.time;
        appliedDeepenLevel = 0;
        fadedThisRegion = 0;
        nextFadeTryTime = 0f;
        for (int i = 0; i < MaxTrackedRegions; i++)
        {
            regionFirstEntryTime[i] = -1f;
            fadedByRegion[i] = 0;
            nextFadeTryByRegion[i] = 0f;
        }
    }

    private void Update()
    {
        if (Time.time < nextCheckTime)
        {
            return;
        }
        nextCheckTime = Time.time + CheckInterval;
        // 참가자 PC는 정하지 않는다 (방장이 정해서 보낸다). 판이 끝났거나 실패 화면이면 멈춘다.
        if (rewards == null || rewards.IsClientMode || IsRunPaused())
        {
            return;
        }
        // 사람마다 따로 지역을 넘나드는 원정: 시계가 사람마다(짙어짐), 지역마다(가라앉음) 따로 돈다
        if (director != null && director.IsIndividualMovement)
        {
            UpdateIndividual();
            return;
        }
        float seconds = Time.time - regionStartTime;

        if (deepeningEnabled && hallucination != null)
        {
            int level = LingerPressureMath.DeepenLevelAt(seconds, deepenCalmSeconds, deepenStepSeconds, deepenMaxLevel);
            if (level > appliedDeepenLevel)
            {
                appliedDeepenLevel = level;
                hallucination.ServerDeepen(level);
            }
        }

        if (fadingEnabled && Time.time >= nextFadeTryTime
            && fadedThisRegion < LingerPressureMath.FadeCountAt(seconds, fadeStartSeconds, fadeIntervalSeconds, maxFadesPerRegion))
        {
            TryFadeOne();
        }
    }

    private void TryFadeOne()
    {
        int count = rewards.ServerFillPlayerPositions(localPlayer, playerPositions);
        if (rewards.ServerTryFadeOnePickup(playerPositions, count, fadeNearRadius, fadeMinDistance, fadeMaxHeightDifference))
        {
            fadedThisRegion++;
            if (hallucination != null)
            {
                hallucination.ServerFadePhantomTreasures(fadeMinDistance);
            }
        }
        else
        {
            nextFadeTryTime = Time.time + FadeRetrySeconds; // 고를 보물이 없다 (다 주웠거나 모두 가까이 있음)
        }
    }

    // 짙어지는 신기루는 사람마다 "내가 이 지역에 들어온 뒤" 시간으로 (환각 서버 역할이 사람마다 잰다).
    // 가라앉는 보물은 지역마다 "처음 누군가 들어온 뒤" 시간으로 잰다: 누가 먼저 들어와 오래 머문 지역의 보물만 가라앉는다.
    private void UpdateIndividual()
    {
        if (deepeningEnabled && hallucination != null)
        {
            hallucination.ServerUpdateDeepeningPerPlayer(deepenCalmSeconds, deepenStepSeconds, deepenMaxLevel);
        }
        if (!fadingEnabled)
        {
            return;
        }
        int regions = Mathf.Min(director.IndividualRegionCount, MaxTrackedRegions);
        for (int region = 0; region < regions; region++)
        {
            int count = director.ServerFillPositionsInRegion(region, playerPositions);
            if (count == 0)
            {
                continue; // 아무도 없는 지역은 시계가 멈춘다 (아직 안 들어갔거나 모두 떠났다)
            }
            if (regionFirstEntryTime[region] < 0f)
            {
                regionFirstEntryTime[region] = Time.time;
            }
            float seconds = Time.time - regionFirstEntryTime[region];
            if (Time.time >= nextFadeTryByRegion[region]
                && fadedByRegion[region] < LingerPressureMath.FadeCountAt(seconds, fadeStartSeconds, fadeIntervalSeconds, maxFadesPerRegion))
            {
                if (rewards.ServerTryFadeOnePickup(playerPositions, count, fadeNearRadius, fadeMinDistance, fadeMaxHeightDifference))
                {
                    fadedByRegion[region]++;
                    if (hallucination != null)
                    {
                        hallucination.ServerFadePhantomTreasures(fadeMinDistance, region);
                    }
                }
                else
                {
                    nextFadeTryByRegion[region] = Time.time + FadeRetrySeconds;
                }
            }
        }
    }

    private bool IsRunPaused()
    {
        return director != null && (director.Phase == RunPhase.Finished || director.Phase == RunPhase.Failed);
    }

    // ---------------------------------------------------------------- 안내 (모든 PC)

    private void HandleMirageDeepened(int level)
    {
        if (deepeningEnabled && PlayerInventory.Local != null)
        {
            PlayerInventory.Local.ShowNotice("linger.deepen");
        }
    }

    private void HandlePickupFaded()
    {
        if (fadingEnabled && PlayerInventory.Local != null)
        {
            PlayerInventory.Local.ShowNotice("linger.fade");
        }
    }
}
