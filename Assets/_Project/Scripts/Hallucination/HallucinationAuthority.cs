// =============================================================================
// HallucinationAuthority.cs
// 역할: 환각의 "서버 역할". 지역이 시작될 때 사람마다 환각을 배정하고, 정답을 혼자만 들고 있다.
//       각 사람의 화면 쪽(HallucinationView)에는 "무엇을 숨기고 어디에 무엇을 그릴지"만, 그 사람에게만 보낸다.
//       화면 쪽이 물체를 만졌다고 알려 오면, 그게 신기루였는지 판정해서 결과만 돌려준다.
// 붙이는 곳: 씬의 HallucinationSystem 오브젝트 (맵 빌더가 만든다). 지역마다 하나.
//
// 어디서 도나 (사람이 아니라 게임 코드가 자동으로 정한다):
//   - 혼자 하기: 내 PC에서 돈다. 나 한 명 분만 정한다.
//   - 방장:     방장 PC에서 돈다. 방 안 모든 사람 분을 사람마다 다른 씨앗으로 정한다.
//               방장 화면에도 남의 정답은 나오지 않는다 (자기 몫의 "보여 줄 목록"만 자기 화면에 간다).
//   - 참가자:   이 스크립트는 쉰다. 방장이 보내 준 자기 몫의 목록만 화면에 그린다.
//   네트워크로 주고받는 일은 HallucinationNetworkChannel(각 대원 프리팹에 붙음)이 맡는다.
//
// 방장 메모리 속 숨은 값: 신기루 종류는 판마다 바뀌는 열쇠로 섞어서 둔다 (HiddenValueMask). 치트 도구로 쉽게 못 찾게.
//
// 남은 한계 (LATER.md): 진짜 함정은 씬에 미리 놓여 있어서, 내 PC 메모리를 뒤지는 치트 도구를 쓰면
//   "내 화면의 추가 물체 중 무엇이 씬에 없는지"로 내 가짜를 알아낼 수 있다. 남의 환각은 내 PC에 아예 오지 않는다.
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

    [Header("여러 지역 맵 (15분 원정 맵). 비워 두면 위 목록을 한 지역으로 쓴다")]
    [SerializeField, Tooltip("진짜 함정마다 몇 번 지역에 있는지. realTraps와 같은 순서·같은 개수. " +
                             "지금 지역의 함정만 숨길 수 있다 (지나간 지역·앞 지역의 함정은 건드리지 않는다)")]
    private int[] trapRegionIndices;

    [SerializeField, Tooltip("지역마다의 가짜 함정·가짜 보물 후보 자리. 0번 = 첫 지역")]
    private RegionSpots[] regionSpots;

    // 한 지역 몫의 후보 자리 묶음. [System.Serializable]이 있어야 Inspector에 보이고 씬에 저장된다.
    [System.Serializable]
    public class RegionSpots
    {
        [Tooltip("가짜 함정 후보 자리")]
        public Transform[] fakeTrapSpots;
        [Tooltip("가짜 보물 후보 자리")]
        public Transform[] fakeTreasureSpots;
        [Tooltip("가짜 울타리 후보 자리 (길을 가로질러 서는 방향으로 회전). 비워 두면 이 지역엔 가짜 울타리가 없다")]
        public Transform[] fakeFenceSpots;
    }

    [SerializeField, Range(0f, 1f), Tooltip("환각에 걸렸을 때 가짜 울타리가 하나 보일 확률")]
    private float fakeFenceChance = 0.6f;

    [Header("환각자가 쓸모 있다 / 정상인의 착시 (기획서 환각 원칙 2, 3)")]
    [SerializeField, Range(0f, 1f), Tooltip("환각에 걸렸을 때, 가짜 보물 사이에 '진짜 숨은 보물'이 하나 섞일 확률. 환각자 눈에만 보이고 만지면 진짜 골드가 된다")]
    private float secretTreasureChance = 0.5f;

    [SerializeField, Min(0), Tooltip("진짜 숨은 보물을 만졌을 때 받는 골드")]
    private int secretTreasureGold = 40;

    [SerializeField, Range(0f, 1f), Tooltip("환각에 안 걸린 사람에게도 가짜 함정 하나가 보일 확률 (착시). 실수 하나로 환각자라고 확정하지 못하게")]
    private float normalMisperceptionChance = 0.2f;

    [Header("가짜 보물 = 신기루 함정")]
    [SerializeField, Tooltip("가짜 보물을 만졌을 때 받는 피해 (체력 100 기준). 진짜 함정(25)보다 약하게")]
    private int fakeTreasureDamage = 10;

    [SerializeField, Tooltip("가짜 보물을 만진 뒤 느려지는 시간 (초). 손에 모래가 흘러내려 허둥대는 느낌")]
    private float fakeTreasureSlowSeconds = 2f;

    [SerializeField, Range(0.1f, 1f), Tooltip("느려졌을 때 속도 배율. 0.6이면 60% 속도")]
    private float fakeTreasureSlowMultiplier = 0.6f;

    [Header("오래 머문 지역 (RegionLingerPressure가 단계마다 부른다)")]
    [SerializeField, Range(0f, 1f), Tooltip("신기루가 짙어질 때마다 환각에 안 걸린 사람에게도 무해한 가짜 함정이 하나 생길 확률. " +
                                            "환각자만 가짜가 늘면 '짙어진 뒤 이상한 걸 본 사람 = 환각자'로 바로 확정되니 정상인에게도 가끔 섞는다")]
    private float deepenMisperceptionChance = 0.25f;

    [SerializeField, Range(0f, 1f), Tooltip("진짜 보물이 하나 가라앉을 때, 각자 눈의 가짜 보물도 하나 같이 가라앉을 확률. " +
                                            "진짜만 가라앉으면 '끝까지 남은 보물 = 가짜'라는 판별법이 생긴다")]
    private float phantomTreasureFadeChance = 0.5f;

    [SerializeField, Min(0f), Tooltip("짙어질 때 새 가짜는 그 사람에게서 이만큼(미터) 먼 자리에만 생긴다. 눈앞에서 갑자기 생기면 가짜인 티가 난다")]
    private float deepenMinSpawnDistance = 35f;

    [Header("연결")]
    [SerializeField, Tooltip("이 컴퓨터 플레이어의 화면 쪽. 혼자 하기와 방장 자신은 여기로 바로 보낸다")]
    private HallucinationView localPlayerView;

    // 지역이 새로 시작됐을 때 알린다. 지금은 디버그 도구만 듣는다.
    public event Action RegionStarted;

    // 한 사람의 환각이 새로 정해졌을 때 (지역 시작, 참가자 입장). 넘겨주는 값: 그 사람 번호.
    // 몬스터 서버 역할(MonsterDirector)이 듣고 그 사람의 가짜 몬스터를 다시 정한다. 서버 PC 안에서만 불린다.
    public event Action<ulong> PlayerPlanned;

    // 혼자 하기와 방장 자신의 번호. (Netcode에서 방장의 번호는 항상 0이다)
    public const ulong LocalPlayerKey = 0;

    // ---- 서버만 아는 값 (화면 쪽에 그대로 넘기지 않는다) ----

    // 한 사람 몫의 환각 상태
    private class PlayerHallucination
    {
        // 남에게 보낼 통로. 혼자 하기·방장 자신은 null (내 화면으로 바로 보낸다)
        public IHallucinationViewSender sender;
        // 아직 살아 있는 신기루: 번호 → 섞어 둔 종류 + 위치. 번호가 여기 있으면 "이 사람 화면의 가짜"다.
        public readonly Dictionary<int, MaskedSighting> phantoms = new Dictionary<int, MaskedSighting>(8);
        // 디버그(F7/F8)용 정답표. 내 몫만 들고, 남의 몫은 보내고 나면 버린다 (메모리에 덜 남기려고).
        public HallucinationPlan plan = HallucinationPlan.None;
        // 야영지 지도 탁자를 이 지역에서 이미 썼는지. 새 지역이 시작되면(PlanAndSend) 다시 false가 된다.
        public bool campRevealUsed;
        // 이 지역에서 환각에 걸렸는지 (유물의 속삭임이 알려 줄 수 있다). 남의 정답표는 버리므로 따로 기억한다.
        public bool hallucinatedThisRegion;
        // 진짜 숨은 보물: 번호 → 위치. 화면에는 가짜 보물과 똑같은 "보물"로 보낸다 (그 사람도 진짜인지 모른다).
        // 가짜 목록(phantoms)과 따로 두는 이유: 지도 탁자·속삭임은 "가짜"만 세고 알려 줘야 하기 때문이다.
        public readonly Dictionary<int, Vector3> secrets = new Dictionary<int, Vector3>(2);
        // 이 사람이 지금 있는 지역과 그 지역의 환각 씨앗. 사람마다 따로 지역을 넘나드는 원정에서 사람마다 다르다.
        // 한 방향 진행(모두 같은 지역)에서는 StartRegion이 모두 같은 값으로 채운다.
        public int regionIndex;
        public int seed;
        // 이 지역에 들어온 시각과, 그 뒤 이미 적용한 "짙어짐" 단계 (오래 머문 지역 압박을 사람마다 따로 재려고)
        public float regionEnterTime;
        public int appliedDeepenLevel;
    }

    // 섞어 둔 신기루 정보. kind는 HiddenValueMask로 섞은 값이다.
    private struct MaskedSighting
    {
        public int maskedKind;
        public Vector3 position;
    }

    // 플레이어 번호 → 그 사람의 환각 상태. 최대 8명이라 처음부터 8칸.
    private readonly Dictionary<ulong, PlayerHallucination> players = new Dictionary<ulong, PlayerHallucination>(8);
    private int currentSeed;
    // 지역마다 한 번 정한 씨앗. 같은 지역에 늦게 들어온 사람도 같은 씨앗에서 (자기 번호로) 배정받는다.
    private readonly RegionSeedTable regionSeeds = new RegionSeedTable();
    private int nextSightingId = 1;
    private HiddenValueMask kindMask = new HiddenValueMask(1);
    // 지역마다 새로 만들지 않고 재사용하는 보낼 목록 (한 사람씩 채워서 보내고 비운다)
    private readonly HallucinationViewData viewData = new HallucinationViewData();
    // 숨길 수 있는 진짜 함정의 id(realTraps 순서 번호) 목록. 지역을 시작할 때마다 다시 채운다.
    private readonly List<int> hideableTrapIds = new List<int>(16);
    private readonly List<int> localHideableTrapIds = new List<int>(16); // 내(이 PC 플레이어) 몫의 목록 (디버그 도구용)

    // 네트워크 상태를 알려 주는 연결 관리자 (씬에 없으면 혼자 하기만)
    private NetworkSessionLauncher launcher;

    // 지금 환각을 정하는 지역 번호 (여러 지역 맵에서만 뜻이 있다). 판 진행(RunDirector)이 바꾼다.
    private int currentRegionIndex;

    // 여러 지역 맵인지. 아니면 예전처럼 맵 전체가 한 지역이다.
    private bool HasRegions => regionSpots != null && regionSpots.Length > 0;

    // 지금 지역의 후보 자리. 여러 지역 맵이 아니면 위의 한 지역 목록.
    // 그 지역의 후보 자리 (사람마다 지역이 다를 수 있어서 지역 번호를 받는다)
    private Transform[] FakeTrapSpotsOf(int region) => HasRegions ? regionSpots[ClampRegion(region)].fakeTrapSpots : fakeTrapSpots;
    private Transform[] FakeTreasureSpotsOf(int region) => HasRegions ? regionSpots[ClampRegion(region)].fakeTreasureSpots : fakeTreasureSpots;
    private Transform[] FakeFenceSpotsOf(int region) => HasRegions ? regionSpots[ClampRegion(region)].fakeFenceSpots : null;

    private int ClampRegion(int region)
    {
        return Mathf.Clamp(region, 0, regionSpots.Length - 1);
    }

    /// <summary>참가자 PC면 true. 이때는 이 스크립트가 정답을 만들지 않는다 (방장 PC가 만든다).</summary>
    public bool IsClientOnly => launcher != null
        && (launcher.State == NetworkSessionLauncher.SessionState.Client
            || launcher.State == NetworkSessionLauncher.SessionState.Connecting);

    // 오래 머문 지역에서 쓰는 난수 (지역마다 새로)
    private System.Random lingerRandom = new System.Random(1);

    // 진짜 숨은 보물의 골드를 줄 보상 서버 역할 (씬에 없으면 골드 없이 줍는 연출만)
    private RewardAuthority rewards;

    private void Awake()
    {
        // 씬에서 한 번만 찾는다.
        launcher = FindAnyObjectByType<NetworkSessionLauncher>();
        rewards = FindAnyObjectByType<RewardAuthority>();
    }

    private void OnEnable()
    {
        if (launcher != null)
        {
            launcher.StateChanged += HandleSessionStateChanged;
        }
    }

    private void OnDisable()
    {
        if (launcher != null)
        {
            launcher.StateChanged -= HandleSessionStateChanged;
        }
    }

    private void Start()
    {
        ResetToSolo();
    }

    // 방을 만들거나, 남의 방에 들어가거나, 혼자 하기로 돌아올 때 환각을 처음부터 다시 정한다.
    private void HandleSessionStateChanged(NetworkSessionLauncher.SessionState state)
    {
        switch (state)
        {
            case NetworkSessionLauncher.SessionState.Offline:
                ResetToSolo();
                break;
            case NetworkSessionLauncher.SessionState.Host:
                // 방장: 나부터 새로 정한다. 참가자는 들어올 때(RegisterRemotePlayer) 정한다.
                ResetToSolo();
                break;
            default:
                // 참가자: 내 PC의 정답은 모두 버린다. 방장이 내 몫을 보내 줄 때까지 기다린다.
                players.Clear();
                break;
        }
    }

    private void ResetToSolo()
    {
        players.Clear();
        players.Add(LocalPlayerKey, new PlayerHallucination());
        StartRegion(fixedSeed != 0 ? fixedSeed : NewRandomSeed());
    }

    /// <summary>
    /// 지역을 시작한다: 방 안 모든 사람의 환각을 새로 배정하고, 각자에게 자기 몫만 보낸다.
    /// 환각은 이 지역이 끝날 때까지 유지되고, 다음 지역에서 다시 정한다.
    /// </summary>
    public void StartRegion(int seed)
    {
        if (IsClientOnly)
        {
            return; // 참가자 PC는 정답을 만들지 않는다
        }
        currentSeed = seed;
        regionSeeds.Clear(); // 새 판 또는 모두가 같이 새 지역에 들어갔다: 지역별 씨앗표를 비운다
        regionSeeds.Set(currentRegionIndex, seed);
        kindMask.Reseed(NewRandomSeed()); // 지역마다 섞는 열쇠도 바꾼다
        lingerRandom = new System.Random(unchecked(seed * 31 + 977)); // 지역에 한 번 만든다 (같은 씨앗이면 같은 결과)

        // foreach는 Dictionary를 돌 때 쓴다. 지역 시작 때 한 번이라 비용 문제는 없다.
        foreach (KeyValuePair<ulong, PlayerHallucination> pair in players)
        {
            pair.Value.regionIndex = currentRegionIndex;
            pair.Value.seed = seed;
            MarkRegionEntered(pair.Value);
            PlanAndSend(pair.Key, pair.Value);
        }
        RegionStarted?.Invoke();
    }

    /// <summary>
    /// 여러 지역 맵: 새 지역에 들어갈 때 판 진행(RunDirector)이 부른다. 그 지역의 함정과 후보 자리로
    /// 모두의 환각을 새로 정한다. 지난 지역의 가짜는 각자 화면에서 지워진다 (ApplyView가 먼저 지운다).
    /// 참가자 PC에서는 번호만 기억하고 정답은 만들지 않는다.
    /// </summary>
    public void BeginRegion(int regionIndex, int seed)
    {
        if (HasRegions)
        {
            // 범위를 넘는 번호가 와도 멈추지 않게 맞춘다 (빌더 실수 대비)
            currentRegionIndex = Mathf.Clamp(regionIndex, 0, regionSpots.Length - 1);
        }
        StartRegion(seed);
    }

    /// <summary>
    /// 사람마다 따로 지역을 넘나드는 원정: 이 사람이 새 지역에 들어갔다. 그 사람 몫의 환각만 그 지역 기준으로 다시 정한다.
    /// 지역의 씨앗은 그 지역에 처음 들어간 사람이 정하고, 늦게 들어온 사람도 같은 씨앗을 쓴다
    /// (같은 지역의 함정·가짜 후보 자리는 같고, 누가 환각에 걸릴지는 사람마다 따로 정해진다).
    /// 다른 사람의 환각과 전역 이벤트(RegionStarted)는 건드리지 않는다. 서버(방장·혼자) PC에서만 부른다.
    /// </summary>
    public void SetPlayerRegion(ulong playerKey, int region)
    {
        if (IsClientOnly || !HasRegions || !players.TryGetValue(playerKey, out PlayerHallucination player))
        {
            return;
        }
        region = ClampRegion(region);
        if (player.regionIndex == region)
        {
            return;
        }
        player.regionIndex = region;
        player.seed = regionSeeds.GetOrCreate(region, fixedSeed != 0 ? fixedSeed : NewRandomSeed());
        MarkRegionEntered(player);
        PlanAndSend(playerKey, player);
    }

    // 이 사람이 새 지역에 들어왔다: 오래 머문 지역의 시계를 이 사람 몫만 처음으로
    private static void MarkRegionEntered(PlayerHallucination player)
    {
        player.regionEnterTime = Time.time;
        player.appliedDeepenLevel = 0;
    }

    /// <summary>여러 지역 맵에서 지금 환각을 정한 지역 번호. 한 지역 맵이면 0.</summary>
    public int CurrentRegionIndex => currentRegionIndex;

    // ---------------------------------------------------------------- 방장: 참가자 등록

    /// <summary>방장 PC에서, 참가자의 대원이 생겼을 때 부른다. 그 사람 몫의 환각을 정해서 보낸다.</summary>
    public void RegisterRemotePlayer(ulong playerKey, IHallucinationViewSender sender)
    {
        if (IsClientOnly || playerKey == LocalPlayerKey)
        {
            return;
        }
        bool isNewPlayer = false;
        if (!players.TryGetValue(playerKey, out PlayerHallucination player))
        {
            player = new PlayerHallucination();
            players.Add(playerKey, player);
            isNewPlayer = true;
        }
        player.sender = sender;
        if (isNewPlayer)
        {
            // 새로 들어온 사람은 지금 지역의 씨앗으로 시작한다 (사람마다 따로 넘나드는 원정에서는 시작 지역 0)
            player.regionIndex = currentRegionIndex;
            player.seed = currentSeed;
            MarkRegionEntered(player);
        }
        PlanAndSend(playerKey, player);
    }

    /// <summary>참가자가 나갔을 때. 그 사람 몫의 정답을 지운다.</summary>
    public void UnregisterRemotePlayer(ulong playerKey)
    {
        if (playerKey != LocalPlayerKey)
        {
            players.Remove(playerKey);
        }
    }

    // ---------------------------------------------------------------- 만졌을 때

    /// <summary>
    /// 판정만 한다: 이 사람(playerKey) 화면의 이 번호 물체가 신기루였는지.
    ///   가짜 함정 → Dispel: 아무 일 없이 사라진다.
    ///   가짜 보물 → MirageTrap: 모래로 부서지며 만진 사람이 조금 다치고 잠깐 느려진다.
    /// 같은 번호는 한 번만 처리한다. 남의 번호를 보내도 그 사람 목록에 없으니 Nothing이다.
    /// </summary>
    public SightingTouchResult ResolveTouch(ulong playerKey, int sightingId, out Vector3 sightingPosition)
    {
        sightingPosition = Vector3.zero;
        if (IsClientOnly || !players.TryGetValue(playerKey, out PlayerHallucination player))
        {
            return SightingTouchResult.Nothing;
        }
        // 진짜 숨은 보물이었다: 골드를 그 사람 주머니에 넣는다 (잔액은 그 사람에게만 간다).
        if (player.secrets.TryGetValue(sightingId, out Vector3 secretPosition))
        {
            player.secrets.Remove(sightingId);
            sightingPosition = secretPosition;
            if (rewards != null)
            {
                rewards.ServerAddToPocket(playerKey, secretTreasureGold);
            }
            return SightingTouchResult.SecretTreasure;
        }
        // TryGetValue + Remove: 들어 있었으면 꺼내고 지운다. 두 번째 신호는 못 찾아서 무시된다.
        if (!player.phantoms.TryGetValue(sightingId, out MaskedSighting sighting))
        {
            return SightingTouchResult.Nothing;
        }
        player.phantoms.Remove(sightingId);
        sightingPosition = sighting.position;

        SightingKind kind = (SightingKind)kindMask.Unmask(sighting.maskedKind, sightingId);
        return kind == SightingKind.Treasure ? SightingTouchResult.MirageTrap : SightingTouchResult.Dispel;
    }

    /// <summary>
    /// 랜턴 불빛으로 비춰 본 결과 (서버 판정). 반환: 0 = 이 번호는 없음, 1 = 가짜 함정, 2 = 가짜 보물, 3 = 가짜 울타리, 4 = 진짜 숨은 보물.
    /// 가짜는 목록에서 지워서(불빛에 흩어진다) 나중에 만져도 아무 일 없고 피해도 없다. 진짜 숨은 보물은 그대로 둔다.
    /// 환각이 아닌 사람은 비출 물체가 없어서 항상 0이다 (그래서 0만으로는 환각 여부를 알 수 없다).
    /// </summary>
    public byte ResolveInspect(ulong playerKey, int sightingId)
    {
        if (IsClientOnly || !players.TryGetValue(playerKey, out PlayerHallucination player))
        {
            return 0;
        }
        if (player.secrets.ContainsKey(sightingId))
        {
            return 4;
        }
        if (!player.phantoms.TryGetValue(sightingId, out MaskedSighting sighting))
        {
            return 0;
        }
        player.phantoms.Remove(sightingId);
        SightingKind kind = (SightingKind)kindMask.Unmask(sighting.maskedKind, sightingId);
        return (byte)(1 + (int)kind);
    }

    /// <summary>
    /// 혼자 하기·방장 자신이 만졌을 때: 판정하고, 신기루 함정이면 피해까지 준다.
    /// </summary>
    public SightingTouchResult ResolveSightingTouch(int sightingId, PlayerHealth toucherHealth, PlayerMovement toucherMovement)
    {
        SightingTouchResult result = ResolveTouch(LocalPlayerKey, sightingId, out Vector3 position);
        if (result == SightingTouchResult.MirageTrap)
        {
            ApplyMirageTrapEffect(toucherHealth, toucherMovement, position);
        }
        return result;
    }

    /// <summary>
    /// 신기루 함정의 피해와 느려짐을 준다. 이 피해는 "진짜"다. 다른 사람 눈에는 보석이 없으니,
    /// 혼자 갑자기 다친 것처럼 보인다 (기획: "왜 너만 다쳐?" 하는 의심 거리).
    /// 지금은 체력이 각자 PC에 있어서, 참가자는 방장의 판정 결과를 받은 뒤 자기 PC에서 이 함수를 부른다.
    /// (체력을 방장 PC로 옮기는 것은 다음 단계)
    /// </summary>
    public void ApplyMirageTrapEffect(PlayerHealth toucherHealth, PlayerMovement toucherMovement, Vector3 sourcePosition)
    {
        if (toucherHealth != null && toucherHealth.TakeDamage(fakeTreasureDamage, sourcePosition, HitStyle.Sting)
            && toucherMovement != null && fakeTreasureSlowSeconds > 0f)
        {
            toucherMovement.ApplySlow(fakeTreasureSlowMultiplier, fakeTreasureSlowSeconds);
        }
    }

    // ---------------------------------------------------------------- 야영지 지도 탁자

    /// <summary>
    /// 야영지 지도 탁자: 이 사람이 지나온 지역에서 본 가짜(신기루) 중 하나를 알려 준다. 한 지역에 한 번만.
    /// 판정과 정답(무엇이 가짜인가)은 서버 역할만 안다. 알려 줄 때는 그 번호를 이 사람 목록에서 지워서,
    /// 나중에 그 물체를 만져도 피해가 없게 한다 (가짜인 줄 알게 됐으니 이제 속지 않는다).
    /// 가짜가 없거나 다 처리된 사람도 "비교해 봤지만 다른 곳이 없었다"를 똑같이 받고, 그 지역의 한 번을 쓴 것으로 친다.
    /// </summary>
    public CampRevealOutcome ResolveCampReveal(ulong playerKey, out int sightingId, out SightingKind kind)
    {
        sightingId = -1;
        kind = SightingKind.Trap;
        if (IsClientOnly || !players.TryGetValue(playerKey, out PlayerHallucination player))
        {
            return CampRevealOutcome.NothingFound;
        }

        CampRevealOutcome outcome = CampRevealDecision.Decide(player.campRevealUsed, player.phantoms.Count,
            UnityEngine.Random.Range(0, int.MaxValue), out int pickedIndex);
        if (outcome == CampRevealOutcome.AlreadyUsed)
        {
            return outcome;
        }
        player.campRevealUsed = true;
        if (outcome != CampRevealOutcome.Revealed)
        {
            return outcome;
        }

        // 몇 번째 가짜인지 찾는다. 가짜는 많아야 몇 개라서 순서대로 세어도 비용이 거의 없다.
        // (foreach는 Dictionary 안을 도는 일반적인 방법이다)
        int index = 0;
        foreach (KeyValuePair<int, MaskedSighting> pair in player.phantoms)
        {
            if (index == pickedIndex)
            {
                sightingId = pair.Key;
                kind = (SightingKind)kindMask.Unmask(pair.Value.maskedKind, pair.Key);
                break;
            }
            index++;
        }
        player.phantoms.Remove(sightingId);
        return outcome;
    }

    /// <summary>
    /// 유물의 속삭임: 유물을 바친 사람(askerKey)에게만 숨겨진 정보 하나를 알려 준다. 서버 역할(보상)만 부른다.
    /// 결과는 숫자 두 개(a, b)로 돌려주고, 글자로 만드는 일은 받는 사람 화면이 번역표로 한다.
    ///   WhoIsHallucinating: a = 0이면 바친 사람 자신, 아니면 (대원 접속 번호 + 1). b = 1이면 환각 중, 0이면 아님.
    ///   FakeCount:          a = 이 사람 화면에 남은 가짜 개수.
    ///   FakeBreakdown:      a = 남은 가짜 함정 개수, b = 남은 가짜 보물 개수.
    /// 속삭임은 사실만 말한다. 누구에게 어떤 속삭임이 갔는지는 바친 사람 말고는 모른다.
    /// </summary>
    public void ResolveWhisper(ulong askerKey, WhisperKind kind, out int a, out int b)
    {
        a = 0;
        b = 0;
        if (IsClientOnly || !players.TryGetValue(askerKey, out PlayerHallucination asker))
        {
            return;
        }
        switch (kind)
        {
            case WhisperKind.FakeCount:
                a = asker.phantoms.Count;
                break;
            case WhisperKind.FakeBreakdown:
                foreach (KeyValuePair<int, MaskedSighting> pair in asker.phantoms)
                {
                    if ((SightingKind)kindMask.Unmask(pair.Value.maskedKind, pair.Key) == SightingKind.Trap)
                    {
                        a++;
                    }
                    else
                    {
                        b++;
                    }
                }
                break;
            case WhisperKind.SelfCheck: // 진실의 가루: 나 자신만 확인한다 (서버만 아는 값이라 화면이 속일 수 없다)
                b = asker.hallucinatedThisRegion ? 1 : 0;
                break;
            default: // WhoIsHallucinating: 다른 대원 중 한 명을 무작위로 (없으면 나 자신)
                int others = 0;
                foreach (KeyValuePair<ulong, PlayerHallucination> pair in players)
                {
                    if (pair.Key != askerKey)
                    {
                        others++;
                    }
                }
                if (others == 0)
                {
                    a = 0;
                    b = asker.hallucinatedThisRegion ? 1 : 0;
                    break;
                }
                int pick = UnityEngine.Random.Range(0, others);
                foreach (KeyValuePair<ulong, PlayerHallucination> pair in players)
                {
                    if (pair.Key == askerKey)
                    {
                        continue;
                    }
                    if (pick-- == 0)
                    {
                        a = (int)pair.Key + 1;
                        b = pair.Value.hallucinatedThisRegion ? 1 : 0;
                        break;
                    }
                }
                break;
        }
    }

    // ---------------------------------------------------------------- 배정과 보내기

    // 한 사람의 정답표를 만들고, 그 사람에게만 "보여 줄 목록"을 보낸다.
    private void PlanAndSend(ulong playerKey, PlayerHallucination player)
    {
        // 이 사람이 있는 지역의 후보 자리와 숨길 수 있는 함정 (사람마다 지역이 다를 수 있다)
        int region = player.regionIndex;
        int seed = player.seed;
        Transform[] fakeTrapSpotsHere = FakeTrapSpotsOf(region);
        Transform[] fakeTreasureSpotsHere = FakeTreasureSpotsOf(region);
        Transform[] fakeFenceSpotsHere = FakeFenceSpotsOf(region);
        CollectHideableTraps(region);

        // 배정 계산에는 "숨길 수 있는 함정" 수만 넘긴다. 결과 번호는 hideableTrapIds의 몇 번째인지를 뜻한다.
        HallucinationPlan plan = HallucinationPlanner.CreatePlan(HallucinationSeeds.ForPlayer(seed, playerKey),
            rules, forceMode, hideableTrapIds.Count, Count(fakeTrapSpotsHere), Count(fakeTreasureSpotsHere));

        player.phantoms.Clear();
        player.secrets.Clear();
        player.campRevealUsed = false; // 새 지역: 지도 탁자를 다시 한 번 쓸 수 있다
        player.hallucinatedThisRegion = plan.IsHallucinating;
        viewData.Clear();
        for (int i = 0; i < plan.HiddenRealTrapIndices.Count; i++)
        {
            // 몇 번째 "숨길 수 있는 함정"인지 → 진짜 함정 id로 바꿔서 보낸다
            viewData.hiddenTrapIds.Add(hideableTrapIds[plan.HiddenRealTrapIndices[i]]);
        }
        AddSightings(player, plan.FakeTrapSpotIndices, fakeTrapSpotsHere, SightingKind.Trap);
        AddSightings(player, plan.FakeTreasureSpotIndices, fakeTreasureSpotsHere, SightingKind.Treasure);
        if (plan.IsHallucinating)
        {
            // 가짜 울타리: 환각자 눈에만 길을 막는다. 다른 사람은 그냥 지나간다 (그걸 보고 눈치챌 수 있다).
            int[] fences = HallucinationPlanner.PickFakeFenceSpots(HallucinationSeeds.ForPlayer(seed, playerKey),
                Count(fakeFenceSpotsHere), fakeFenceChance);
            AddSightings(player, fences, fakeFenceSpotsHere, SightingKind.Fence);

            // 환각자가 쓸모 있다: 가짜 보물 사이에 진짜 숨은 보물이 섞일 때가 있다
            int secretSpot = HallucinationPlanner.PickSecretTreasureSpot(HallucinationSeeds.ForPlayer(seed, playerKey),
                Count(fakeTreasureSpotsHere), plan.FakeTreasureSpotIndices, secretTreasureChance);
            if (secretSpot >= 0)
            {
                AddSecretTreasure(player, fakeTreasureSpotsHere[secretSpot]);
            }
        }
        else
        {
            // 정상인의 착시: 가끔 무해한 가짜 함정 하나 (지역에 한 번이라 작은 배열을 만들어도 괜찮다)
            int misSpot = HallucinationPlanner.PickMisperceptionSpot(HallucinationSeeds.ForPlayer(seed, playerKey),
                Count(fakeTrapSpotsHere), normalMisperceptionChance);
            if (misSpot >= 0)
            {
                AddSightings(player, new[] { misSpot }, fakeTrapSpotsHere, SightingKind.Trap);
            }
        }

        bool isLocal = player.sender == null;
        // 남의 정답표는 보내고 나면 들고 있지 않는다. 내 몫만 디버그용으로 남긴다.
        player.plan = isLocal ? plan : HallucinationPlan.None;
        if (isLocal)
        {
            // 디버그 도구는 내 몫의 "숨길 수 있는 함정" 목록을 읽는다. 남의 몫을 배정하면서 덮어쓰지 않게 따로 복사해 둔다.
            localHideableTrapIds.Clear();
            localHideableTrapIds.AddRange(hideableTrapIds);
        }

        if (isLocal)
        {
            if (localPlayerView != null)
            {
                localPlayerView.ApplyView(viewData);
            }
        }
        else
        {
            player.sender.SendView(viewData);
        }
        viewData.Clear();
        PlayerPlanned?.Invoke(playerKey);
    }

    // ---------------------------------------------------------------- 오래 머문 지역 (RegionLingerPressure)

    /// <summary>
    /// 신기루가 한 단계 짙어졌다. 환각자 눈에는 먼 자리에 가짜가 하나 더 생기고(보물·함정 번갈아),
    /// 정상인도 가끔 무해한 가짜 함정을 하나 본다. 모두에게 "짙어졌다" 소식을 같이 보내서
    /// 소식이 왔다는 것만으로는 내 눈에 무엇이 늘었는지 모르게 한다. 방장·혼자 PC에서만 일한다.
    /// </summary>
    public void ServerDeepen(int level)
    {
        if (IsClientOnly || level <= 0)
        {
            return;
        }
        // 단계가 바뀔 때 한 번이라 Dictionary를 foreach로 도는 비용은 괜찮다.
        foreach (KeyValuePair<ulong, PlayerHallucination> pair in players)
        {
            DeepenPlayer(pair.Value, level);
        }
    }

    /// <summary>
    /// 사람마다 따로 지역을 넘나드는 원정: 사람마다 "자기가 이 지역에 들어온 뒤" 시간으로 짙어짐을 정한다.
    /// 1초에 한 번쯤 부른다. 사람의 단계가 올라갔을 때만 그 사람 몫을 더한다. 방장·혼자 PC에서만 일한다.
    /// </summary>
    public void ServerUpdateDeepeningPerPlayer(float calmSeconds, float stepSeconds, int maxLevel)
    {
        if (IsClientOnly)
        {
            return;
        }
        foreach (KeyValuePair<ulong, PlayerHallucination> pair in players)
        {
            PlayerHallucination player = pair.Value;
            int level = LingerPressureMath.DeepenLevelAt(Time.time - player.regionEnterTime, calmSeconds, stepSeconds, maxLevel);
            if (level > player.appliedDeepenLevel)
            {
                player.appliedDeepenLevel = level;
                DeepenPlayer(player, level);
            }
        }
    }

    // 한 사람 눈의 신기루를 level 단계로 짙게 한다 (먼 자리에 가짜 하나 더). 이 사람이 있는 지역의 후보 자리를 쓴다.
    private void DeepenPlayer(PlayerHallucination player, int level)
    {
        viewData.Clear();
        viewData.additive = true;
        viewData.deepenLevel = (byte)Mathf.Min(level, 255);
        bool hasPosition = TryGetPlayerPosition(player, out Vector3 position);
        if (player.hallucinatedThisRegion)
        {
            // 홀수 단계 = 보물, 짝수 단계 = 함정. 자리가 없으면 다른 종류로 한 번 더 찾아본다.
            bool treasureFirst = level % 2 == 1;
            if (!TryAddFarSighting(player, treasureFirst, hasPosition, position))
            {
                TryAddFarSighting(player, !treasureFirst, hasPosition, position);
            }
        }
        else if (lingerRandom.NextDouble() < deepenMisperceptionChance)
        {
            TryAddFarSighting(player, false, hasPosition, position);
        }
        SendViewTo(player);
    }

    /// <summary>
    /// 진짜 보물 하나가 가라앉을 때 같이 부른다: 사람마다 확률로, 그 사람 눈의 가짜 보물(또는 숨은 보물) 하나를
    /// 진짜와 똑같은 모습으로 가라앉힌다. minDistance보다 가까운 것은 건드리지 않는다 (진짜 쪽 규칙과 같게).
    /// </summary>
    public void ServerFadePhantomTreasures(float minDistance, int onlyRegion = -1)
    {
        if (IsClientOnly)
        {
            return;
        }
        float minSqr = minDistance * minDistance;
        foreach (KeyValuePair<ulong, PlayerHallucination> pair in players)
        {
            PlayerHallucination player = pair.Value;
            if (onlyRegion >= 0 && player.regionIndex != onlyRegion)
            {
                continue; // 사람마다 따로 가는 원정: 보물이 가라앉은 지역에 있는 사람만
            }
            if (lingerRandom.NextDouble() >= phantomTreasureFadeChance)
            {
                continue;
            }
            bool hasPosition = TryGetPlayerPosition(player, out Vector3 position);
            int fadeId = FindFarTreasureSighting(player, hasPosition, position, minSqr);
            if (fadeId < 0)
            {
                continue;
            }
            player.phantoms.Remove(fadeId);
            player.secrets.Remove(fadeId);
            viewData.Clear();
            viewData.additive = true;
            viewData.removedSightingIds.Add(fadeId);
            SendViewTo(player);
        }
    }

    /// <summary>
    /// 신기루의 방해 행동 "가짜 함정 심기": 심은 사람(exceptKey)을 뺀 모두의 화면에 같은 자리 가짜 함정을 더한다.
    /// 밟으면 다른 가짜 함정처럼 녹아 사라진다(만진 사람만 "가짜였다"를 안다). 방장·혼자 PC에서만 일한다.
    /// 모두 같은 자리에 보이므로 "너도 보여? 나도" 하고 확인해도 진짜처럼 맞아떨어진다. 심은 사람 화면에만 없다.
    /// </summary>
    public int ServerAddPlantedTrap(ulong exceptKey, Vector3 position, float yawDegrees)
    {
        if (IsClientOnly)
        {
            return 0;
        }
        int added = 0;
        foreach (KeyValuePair<ulong, PlayerHallucination> pair in players)
        {
            if (pair.Key == exceptKey)
            {
                continue;
            }
            PlayerHallucination player = pair.Value;
            viewData.Clear();
            viewData.additive = true;
            int id = nextSightingId++;
            player.phantoms.Add(id, new MaskedSighting { maskedKind = kindMask.Mask((int)SightingKind.Trap, id), position = position });
            viewData.sightings.Add(new Sighting(id, SightingKind.Trap, position, yawDegrees));
            SendViewTo(player);
            added++;
        }
        return added;
    }

    // 그 사람 눈에 있는 보물 모양(가짜 보물, 숨은 보물) 중 minSqr보다 먼 첫 번호. 없으면 -1.
    private int FindFarTreasureSighting(PlayerHallucination player, bool hasPosition, Vector3 position, float minSqr)
    {
        foreach (KeyValuePair<int, MaskedSighting> pair in player.phantoms)
        {
            if ((SightingKind)kindMask.Unmask(pair.Value.maskedKind, pair.Key) == SightingKind.Treasure
                && (!hasPosition || (pair.Value.position - position).sqrMagnitude >= minSqr))
            {
                return pair.Key;
            }
        }
        foreach (KeyValuePair<int, Vector3> pair in player.secrets)
        {
            if (!hasPosition || (pair.Value - position).sqrMagnitude >= minSqr)
            {
                return pair.Key;
            }
        }
        return -1;
    }

    // 후보 자리 중 그 사람에게서 멀고, 이미 무언가 보이는 자리가 아닌 곳에 가짜 하나를 더한다.
    private bool TryAddFarSighting(PlayerHallucination player, bool treasure, bool hasPosition, Vector3 position)
    {
        Transform[] spots = treasure ? FakeTreasureSpotsOf(player.regionIndex) : FakeTrapSpotsOf(player.regionIndex);
        if (spots == null || spots.Length == 0)
        {
            return false;
        }
        float minSqr = deepenMinSpawnDistance * deepenMinSpawnDistance;
        int start = lingerRandom.Next(0, spots.Length);
        for (int i = 0; i < spots.Length; i++)
        {
            Transform spot = spots[(start + i) % spots.Length];
            if (spot == null || (hasPosition && (spot.position - position).sqrMagnitude < minSqr) || IsSpotTaken(player, spot.position))
            {
                continue;
            }
            int id = nextSightingId++;
            SightingKind kind = treasure ? SightingKind.Treasure : SightingKind.Trap;
            player.phantoms.Add(id, new MaskedSighting { maskedKind = kindMask.Mask((int)kind, id), position = spot.position });
            viewData.sightings.Add(new Sighting(id, kind, spot.position, spot.eulerAngles.y));
            return true;
        }
        return false;
    }

    // 이 자리(0.5m 안)에 이미 그 사람 눈의 가짜나 숨은 보물이 있는지
    private static bool IsSpotTaken(PlayerHallucination player, Vector3 spotPosition)
    {
        foreach (KeyValuePair<int, MaskedSighting> pair in player.phantoms)
        {
            if ((pair.Value.position - spotPosition).sqrMagnitude < 0.25f)
            {
                return true;
            }
        }
        foreach (KeyValuePair<int, Vector3> pair in player.secrets)
        {
            if ((pair.Value - spotPosition).sqrMagnitude < 0.25f)
            {
                return true;
            }
        }
        return false;
    }

    // 그 사람의 지금 위치. 이 PC의 나는 내 가방(PlayerInventory.Local)의 위치, 참가자는 그 사람 대원 통로의 위치.
    private static bool TryGetPlayerPosition(PlayerHallucination player, out Vector3 position)
    {
        if (player.sender == null)
        {
            PlayerInventory local = PlayerInventory.Local;
            position = local != null ? local.transform.position : Vector3.zero;
            return local != null;
        }
        if (player.sender is Component component && component != null)
        {
            position = component.transform.position;
            return true;
        }
        position = Vector3.zero;
        return false;
    }

    // 이 사람에게 지금 채운 viewData를 보내고 비운다.
    private void SendViewTo(PlayerHallucination player)
    {
        if (player.sender == null)
        {
            if (localPlayerView != null)
            {
                localPlayerView.ApplyView(viewData);
            }
        }
        else
        {
            player.sender.SendView(viewData);
        }
        viewData.Clear();
    }

    /// <summary>
    /// 서버 역할끼리만 쓰는 질문: 이 사람이 이번 지역에 환각에 걸렸는지.
    /// 화면 쪽 코드는 부르지 않는다 (CLAUDE.md 7번). 참가자 PC에서는 언제나 false.
    /// </summary>
    public bool ServerIsHallucinating(ulong playerKey)
    {
        return !IsClientOnly && players.TryGetValue(playerKey, out PlayerHallucination player) && player.hallucinatedThisRegion;
    }

    // 정답표에서 고른 후보 자리마다 번호를 새로 붙여 "보여 줄 목록"에 넣는다.
    // 번호는 지역이 바뀌어도, 사람이 달라도 계속 늘어나서 서로 겹치지 않는다.
    private void AddSightings(PlayerHallucination player, IReadOnlyList<int> spotIndices, Transform[] spots, SightingKind kind)
    {
        for (int i = 0; i < spotIndices.Count; i++)
        {
            Transform spot = spots[spotIndices[i]];
            int id = nextSightingId++;
            player.phantoms.Add(id, new MaskedSighting
            {
                maskedKind = kindMask.Mask((int)kind, id),
                position = spot.position,
            });
            viewData.sightings.Add(new Sighting(id, kind, spot.position, spot.eulerAngles.y));
        }
    }

    // 진짜 숨은 보물을 "보여 줄 목록"에 넣는다. 화면에는 가짜 보물과 같은 종류(Treasure)로 간다.
    private void AddSecretTreasure(PlayerHallucination player, Transform spot)
    {
        int id = nextSightingId++;
        player.secrets.Add(id, spot.position);
        viewData.sightings.Add(new Sighting(id, SightingKind.Treasure, spot.position, spot.eulerAngles.y));
    }

    private void CollectHideableTraps(int region)
    {
        hideableTrapIds.Clear();
        if (realTraps == null)
        {
            return;
        }
        for (int i = 0; i < realTraps.Length; i++)
        {
            if (realTraps[i] != null && System.Array.IndexOf(unhideableKinds, realTraps[i].Kind) < 0
                && IsTrapInRegion(i, region))
            {
                hideableTrapIds.Add(i);
            }
        }
    }

    // 여러 지역 맵이면 이 함정이 그 지역에 있는지. 한 지역 맵이면 언제나 true.
    private bool IsTrapInRegion(int trapId, int region)
    {
        if (!HasRegions || trapRegionIndices == null || trapId >= trapRegionIndices.Length)
        {
            return true;
        }
        return trapRegionIndices[trapId] == region;
    }

    private static int Count<T>(T[] array)
    {
        return array != null ? array.Length : 0;
    }

    public static int NewRandomSeed()
    {
        return UnityEngine.Random.Range(1, int.MaxValue);
    }

    /// <summary>
    /// 이 PC 플레이어(혼자 하기·방장)가 지금 지역에서 환각에 걸렸는지. 서버 역할끼리만 쓴다
    /// (예: 유적 퍼즐이 틀린 힌트를 보낼지 정할 때). 화면 표시 코드는 쓰면 안 된다 (CLAUDE.md 7번).
    /// </summary>
    public bool IsLocalPlayerHallucinating =>
        players.TryGetValue(LocalPlayerKey, out PlayerHallucination local) && local.plan.IsHallucinating;

    // ---------------------------------------------------------------- 디버그 도구 전용
    // 아래는 HallucinationDebugTools(개발용 치트)만 쓴다. 게임 화면 코드는 쓰면 안 된다.

    public HallucinationForceMode ForceMode
    {
        get => forceMode;
        set => forceMode = value;
    }

    // 내(이 PC 플레이어) 몫의 정답표. 참가자 PC에서는 정답이 없어서 항상 "환각 없음"이다.
    public HallucinationPlan DebugCurrentPlan =>
        players.TryGetValue(LocalPlayerKey, out PlayerHallucination local) ? local.plan : HallucinationPlan.None;

    /// <summary>정답표의 "숨긴 함정" 번호(숨길 수 있는 함정 중 몇 번째)를 진짜 함정 id로 바꾼다.</summary>
    public int DebugHiddenTrapId(int planIndex)
    {
        return localHideableTrapIds[planIndex];
    }
    public int DebugCurrentSeed => currentSeed;

    public bool DebugIsPhantom(int sightingId)
    {
        return players.TryGetValue(LocalPlayerKey, out PlayerHallucination local) && local.phantoms.ContainsKey(sightingId);
    }
}
