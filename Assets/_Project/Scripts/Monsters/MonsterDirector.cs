// =============================================================================
// MonsterDirector.cs
// 역할: 몬스터의 "서버 역할". 몬스터 두뇌(Brains)를 들고 돌리며, 진짜·가짜(환각) 몬스터, 던진 돌, 털린 돈을 판정한다.
//       결과는 알아야 하는 사람에게만 보낸다. 참가자 PC에서는 받은 결과를 화면(MonsterView)에 넘기기만 한다.
// 붙이는 곳: 씬의 MonsterSystem 오브젝트 (몬스터 시스템 만들기 도구가 만들고 연결한다). 지역마다 하나.
//
// 멀티플레이에서 하는 일 (방장 방식: 방장 PC가 서버 역할, 방장 사람이 정하는 것은 없다):
//   - 혼자 하기·방장 PC: 두뇌를 돌린다. 진짜 몬스터 상태는 모두에게, 가짜 몬스터는 그것을 보는 사람에게만 보낸다.
//   - 참가자 PC: 두뇌가 없다. 돌 던지기·상자 열기·구하기·줍기는 요청만 보내고, 받은 상태를 보여 준다.
//
// 숨겨진 정보 (CLAUDE.md 7번):
//   - 누가 환각인지, 어느 몬스터가 가짜인지: 이 스크립트(방장 PC)만 안다. 가짜 몬스터는 그 사람 PC에만 간다.
//   - 털린 금액, 주운 주머니 금액: 그 사람에게만. 다른 사람은 "여우가 주머니를 물고 달아난다"만 본다.
//
// 파일 나눔: 두뇌(Brains/), 보이는 몸(Views/), 대원 목록(MonsterCrewRoster), 내 캐릭터에 효과 넣기(MonsterEffectReceiver),
//            네트워크 통로(Network/MonsterNetworkChannel). 이 파일은 그것들을 잇는 일만 한다.
// 성능: 매 프레임 두뇌 Tick + 움직이는 몬스터마다 땅 검사 한 번. 네트워크는 1초에 약 10번, 움직일 때만.
//       목록과 사전(Dictionary)은 처음에 크기를 잡아 두고 매 프레임 새로 만들지 않는다.
// =============================================================================
using System.Collections.Generic;
using UnityEngine;

public class MonsterDirector : MonoBehaviour, IMonsterWorld
{
    [Header("규칙")]
    [SerializeField, Tooltip("몬스터 다섯 종·돌·가짜 몬스터의 숫자")]
    private MonsterRules rules = new MonsterRules();

    [Header("이 지역 (만들기 도구가 채운다)")]
    [SerializeField, Tooltip("진짜 몬스터. 순서 번호가 몬스터 번호(id)다. 모든 PC의 씬에 같은 순서로 있다")]
    private MonsterView[] realMonsters;

    [SerializeField, Tooltip("가짜 몬스터(환각)용 빈 몸. 꺼진 채 대기한다. 종류마다 두 개씩")]
    private MonsterView[] fakePool;

    [SerializeField, Tooltip("가짜 몬스터가 나타날 수 있는 자리 (땅 위 점)")]
    private Transform[] fakeSpots;

    [SerializeField, Tooltip("여러 지역 맵에서 진짜 몬스터마다 속한 지역 번호 (realMonsters와 같은 순서). 비워 두면 모두 한 지역")]
    private int[] monsterRegions;

    [SerializeField, Tooltip("여러 지역 맵에서 가짜 자리마다 속한 지역 번호 (fakeSpots와 같은 순서). 비워 두면 모두 한 지역")]
    private int[] fakeSpotRegions;

    [SerializeField, Tooltip("여우가 떨어뜨리는 돈 주머니 풀")]
    private MonsterLootDrop[] dropPool;

    [SerializeField, Tooltip("빛먹이 무리를 태울 꺼진 화로. 순서 번호가 화로 번호다. 모든 PC의 씬에 같은 순서로 있다")]
    private FireBrazier[] braziers;

    [Header("연결")]
    [SerializeField, Tooltip("돈과 기여도를 맡은 보상 서버 역할")]
    private RewardAuthority rewards;

    [SerializeField, Tooltip("누가 환각인지 묻는 환각 서버 역할")]
    private HallucinationAuthority hallucination;

    [SerializeField, Tooltip("이 PC 플레이어에게 몬스터 효과를 넣는 곳")]
    private MonsterEffectReceiver localReceiver;

    [SerializeField, Tooltip("이 PC 플레이어의 이동 (대원 목록에 나를 넣을 때)")]
    private PlayerMovement localMovement;

    [SerializeField, Tooltip("이 PC 플레이어의 체력")]
    private PlayerHealth localHealth;

    [SerializeField, Tooltip("날아가는 돌 모양 풀 (남이 던진 돌을 그린다)")]
    private StoneProjectilePool projectiles;

    [Header("판정")]
    [SerializeField, Tooltip("땅·벽·바위로 칠 레이어. 대원(Ignore Raycast)은 빼서 몬스터 길 찾기와 시선 검사를 막지 않게 한다")]
    private LayerMask groundMask = ~(1 << 2);

    [SerializeField, Tooltip("몬스터가 한 번에 올라설 수 있는 턱 높이 (미터). 플레이어와 같게 0.5")]
    private float maxStepUp = 0.5f;

    [SerializeField, Range(0f, 1f), Tooltip("걸을 수 있는 땅의 기울기 한계. 0.64 = 약 50도. 이보다 가파른 면은 벽으로 본다")]
    private float minWalkableNormalY = 0.64f;

    [SerializeField, Tooltip("몬스터 위치를 보내는 간격 (초). 작을수록 부드럽지만 통신량이 는다")]
    private float sendInterval = 0.1f;

    [SerializeField, Tooltip("이보다 적게 움직였으면 위치를 다시 보내지 않는다 (미터)")]
    private float sendMoveThreshold = 0.05f;

    [SerializeField, Tooltip("돈 주머니를 주울 수 있는 거리 (멀리서 주운 척 막기, 미터)")]
    private float claimReach = 3f;

    // ---- 서버(혼자 하기·방장)만 쓰는 값 ----

    // 두뇌 하나 + 마지막으로 보낸 값. 바뀐 것만 보내려고 기억한다.
    private class TrackedBrain
    {
        public MonsterBrain brain;
        public Vector3 sentPosition;
        public float sentYaw;
        public MonsterState sentState;
        public float nextSendTime;
        public bool everSent;
    }

    private TrackedBrain[] realBrains;
    // 보는 사람 → 그 사람에게만 보이는 가짜 몬스터들
    private readonly Dictionary<ulong, List<TrackedBrain>> phantomsByViewer = new Dictionary<ulong, List<TrackedBrain>>(8);
    private readonly List<ulong> viewerKeys = new List<ulong>(8); // Dictionary를 돌면서 지우지 않으려고 쓰는 번호 목록
    private readonly MonsterCrewRoster crew = new MonsterCrewRoster();
    private readonly Dictionary<ulong, MonsterNetworkChannel> remoteChannels = new Dictionary<ulong, MonsterNetworkChannel>(8);
    private readonly List<MonsterKind> fakeKindChoices = new List<MonsterKind>(4);
    private readonly List<int> spotDeck = new List<int>(16);
    private int nextFakeId;
    private int[] dropAmounts;
    private bool[] dropActive;
    private int nextDropSlot;

    // ---- 모든 PC가 쓰는 값 ----
    private NetworkSessionLauncher launcher;
    private MonsterNetworkChannel localChannel;
    private bool clientMode;
    // 이 PC 화면에 떠 있는 가짜 몬스터: 번호 → 빌린 몸
    private readonly Dictionary<int, MonsterView> activeFakeViews = new Dictionary<int, MonsterView>(8);

    public MonsterRules Rules => rules;
    public MonsterCrewRoster Crew => crew;
    public float Now => Time.time;
    public MonsterEffectReceiver LocalReceiver => localReceiver;

    // 방장일 때만 "모두에게 알리기"를 한다. 혼자 하기에서는 알릴 사람이 없다.
    private MonsterNetworkChannel Broadcaster =>
        launcher != null && launcher.State == NetworkSessionLauncher.SessionState.Host ? localChannel : null;

    private static ulong LocalClientId =>
        Unity.Netcode.NetworkManager.Singleton != null ? Unity.Netcode.NetworkManager.Singleton.LocalClientId : 0;

    // 방장의 접속 번호는 Netcode에서 언제나 0이다. 혼자 하기도 0으로 쓴다 (보상·환각과 같은 약속).
    private const ulong ServerLocalId = 0;

    // =====================================================================================
    // 시작과 네트워크 상태
    // =====================================================================================

    private void Awake()
    {
        launcher = FindAnyObjectByType<NetworkSessionLauncher>(); // 씬에서 한 번만 찾는다
        CollectFoxDens(); // 여우 두뇌가 만들어질 때 가까운 굴을 고르므로 BuildRealBrains보다 먼저
        dropAmounts = new int[dropPool != null ? dropPool.Length : 0];
        dropActive = new bool[dropAmounts.Length];
        for (int i = 0; i < dropAmounts.Length; i++)
        {
            dropPool[i].DropId = i;
            dropPool[i].Hide();
        }
        if (fakePool != null)
        {
            for (int i = 0; i < fakePool.Length; i++)
            {
                fakePool[i].ReturnToPool();
            }
        }
        if (braziers != null)
        {
            for (int i = 0; i < braziers.Length; i++)
            {
                braziers[i].Setup(this, i); // 처음엔 모두 꺼진 화로
            }
        }
        BuildRealBrains();
        AddLocalPlayerToCrew();
    }

    private void OnEnable()
    {
        if (launcher != null)
        {
            launcher.StateChanged += HandleSessionStateChanged;
        }
        if (hallucination != null)
        {
            hallucination.PlayerPlanned += OnPlayerPlanned;
        }
    }

    private void OnDisable()
    {
        if (launcher != null)
        {
            launcher.StateChanged -= HandleSessionStateChanged;
        }
        if (hallucination != null)
        {
            hallucination.PlayerPlanned -= OnPlayerPlanned;
        }
    }

    // 진짜 몬스터 두뇌를 씬의 몸 위치(집)에서 새로 만든다. 처음과, 남의 방에서 나와 혼자 하기로 돌아올 때.
    private void BuildRealBrains()
    {
        int count = realMonsters != null ? realMonsters.Length : 0;
        realBrains = new TrackedBrain[count];
        for (int i = 0; i < count; i++)
        {
            MonsterView view = realMonsters[i];
            realBrains[i] = new TrackedBrain
            {
                brain = CreateBrain(view.Kind, i, view.transform.position, view.transform.eulerAngles.y, false, 0),
            };
        }
        nextFakeId = count + 1000; // 가짜 번호는 진짜와 겹치지 않게 멀리서 시작해 계속 늘어난다
    }

    private MonsterBrain CreateBrain(MonsterKind kind, int id, Vector3 home, float yaw, bool phantom, ulong viewer)
    {
        switch (kind)
        {
            case MonsterKind.SandFox: return new SandFoxBrain(id, home, yaw, this, phantom, viewer);
            case MonsterKind.HornGoat: return new HornGoatBrain(id, home, yaw, this, phantom, viewer);
            case MonsterKind.LightEaters: return new LightEatersBrain(id, home, yaw, this, phantom, viewer);
            case MonsterKind.WatcherStatue: return new WatcherStatueBrain(id, home, yaw, this, phantom, viewer);
            default: return new MimicChestBrain(id, home, yaw, this, phantom, viewer);
        }
    }

    private void AddLocalPlayerToCrew()
    {
        if (localMovement != null)
        {
            LanternRaise lantern = localReceiver != null ? localReceiver.Lantern : null;
            crew.Add(new MonsterCrewMember(ServerLocalId, localMovement, localHealth, lantern));
        }
    }

    private void HandleSessionStateChanged(NetworkSessionLauncher.SessionState state)
    {
        bool nowClient = state == NetworkSessionLauncher.SessionState.Client
                         || state == NetworkSessionLauncher.SessionState.Connecting;
        if (nowClient && !clientMode)
        {
            // 남의 방에 들어간다: 내 PC의 두뇌는 쉬고, 방장 PC가 보내 주는 상태를 보여 준다.
            clientMode = true;
            ClearAllPhantoms(false);
            ClearLocalFakeViews();
            HideAllDrops();
        }
        else if (!nowClient && clientMode)
        {
            // 남의 방에서 나와 혼자 하기로: 새로 시작한다.
            clientMode = false;
            localChannel = null;
            ClearLocalFakeViews();
            HideAllDrops();
            PutOutAllBraziers(); // 혼자 하기로 새로 시작: 무리도 새로 생기니 화로도 꺼진 채로
            BuildRealBrains();
            crew.RemoveAllRemote();
            if (localReceiver != null)
            {
                localReceiver.EndGrab(Vector3.zero);
            }
        }
        else if (state == NetworkSessionLauncher.SessionState.Offline)
        {
            // 내가 연 방이 닫혔다: 참가자들을 정리한다 (내 진행은 그대로)
            crew.RemoveAllRemote();
            remoteChannels.Clear();
            localChannel = null;
        }
    }

    /// <summary>이 PC 주인의 통로가 생기거나(this) 사라질 때(null) 통로가 부른다.</summary>
    public void SetLocalChannel(MonsterNetworkChannel channel)
    {
        localChannel = channel;
    }

    // =====================================================================================
    // 서버: 매 프레임
    // =====================================================================================

    private void Update()
    {
        if (clientMode)
        {
            return; // 참가자 PC: 몸(MonsterView)들이 받은 값을 스스로 따라간다
        }
        float deltaTime = Time.deltaTime;
        float now = Time.time;
        crew.UpdateSlowTimers(now, rules.fox.targetSlowSpeed);

        MonsterNetworkChannel broadcaster = Broadcaster;
        for (int i = 0; i < realBrains.Length; i++)
        {
            if (!IsInCurrentRegion(monsterRegions, i))
            {
                continue; // 다른 지역(꺼진 지역) 몬스터는 생각하지 않는다. 땅도 꺼져 있고, 연산도 아낀다
            }
            TrackedBrain tracked = realBrains[i];
            tracked.brain.Tick(deltaTime);
            MonsterBrain brain = tracked.brain;
            realMonsters[i].ApplyState(brain.position, brain.yaw, brain.State, true); // 내 화면은 정확한 값 그대로
            if (broadcaster != null)
            {
                SendIfChanged(tracked, now, broadcaster, false);
            }
        }

        TickPhantoms(deltaTime, now);
    }

    private void TickPhantoms(float deltaTime, float now)
    {
        viewerKeys.Clear();
        foreach (ulong key in phantomsByViewer.Keys) // 사람 수(최대 8)만큼이라 가볍다
        {
            viewerKeys.Add(key);
        }
        for (int v = 0; v < viewerKeys.Count; v++)
        {
            ulong viewer = viewerKeys[v];
            List<TrackedBrain> list = phantomsByViewer[viewer];
            bool isLocalViewer = viewer == ServerLocalId;
            remoteChannels.TryGetValue(viewer, out MonsterNetworkChannel channel);
            for (int i = list.Count - 1; i >= 0; i--)
            {
                TrackedBrain tracked = list[i];
                tracked.brain.Tick(deltaTime);
                MonsterBrain brain = tracked.brain;
                if (isLocalViewer)
                {
                    ApplyLocalState(brain.id, brain.kind, brain.position, brain.yaw, brain.State, true);
                }
                else if (channel != null)
                {
                    SendIfChanged(tracked, now, channel, true);
                }
                if (!brain.IsAlive)
                {
                    list.RemoveAt(i); // 사라짐(Gone)은 위에서 이미 보냈다
                }
            }
        }
    }

    // 바뀐 것만 보낸다. 상태가 바뀌면 바로(꼭 도착하게), 움직이기만 했으면 간격마다(잃어도 되게).
    private void SendIfChanged(TrackedBrain tracked, float now, MonsterNetworkChannel channel, bool privateToOwner)
    {
        MonsterBrain brain = tracked.brain;
        bool stateChanged = !tracked.everSent || brain.State != tracked.sentState;
        if (!stateChanged)
        {
            if (now < tracked.nextSendTime)
            {
                return;
            }
            bool moved = (brain.position - tracked.sentPosition).sqrMagnitude > sendMoveThreshold * sendMoveThreshold
                         || Mathf.Abs(Mathf.DeltaAngle(brain.yaw, tracked.sentYaw)) > 2f;
            if (!moved)
            {
                return;
            }
        }
        tracked.everSent = true;
        tracked.sentPosition = brain.position;
        tracked.sentYaw = brain.yaw;
        tracked.sentState = brain.State;
        tracked.nextSendTime = now + sendInterval;
        if (privateToOwner)
        {
            channel.SendPrivateState(brain.id, brain.kind, brain.position, brain.yaw, brain.State);
        }
        else
        {
            channel.BroadcastState(brain.id, brain.kind, brain.position, brain.yaw, brain.State, stateChanged);
        }
    }

    // =====================================================================================
    // 서버: 가짜 몬스터(환각) 정하기
    // =====================================================================================

    // 환각 서버 역할이 한 사람의 환각을 새로 정했다 (지역 시작, 참가자 입장). 그 사람의 가짜 몬스터도 새로 정한다.
    private void OnPlayerPlanned(ulong viewer)
    {
        if (clientMode)
        {
            return;
        }
        RemovePhantomsOf(viewer, true);
        if (hallucination == null || !hallucination.ServerIsHallucinating(viewer))
        {
            return;
        }
        // 이 지역에 있는 몬스터 종류만 가짜로 나온다 (협곡에 석상이 나오면 바로 들키니까).
        // 흉내 상자는 가짜로 만들지 않는다 (가짜 상자는 LATER.md의 다른 일).
        fakeKindChoices.Clear();
        for (int i = 0; i < realBrains.Length; i++)
        {
            MonsterKind kind = realBrains[i].brain.kind;
            if (IsInCurrentRegion(monsterRegions, i) && kind != MonsterKind.MimicChest && !fakeKindChoices.Contains(kind))
            {
                fakeKindChoices.Add(kind);
            }
        }
        // 지금 지역의 가짜 자리만 카드로 모은다. 섞어서 앞에서부터 쓴다 (같은 자리에 둘이 겹치지 않게). 지역 시작 때 한 번이라 가볍다.
        spotDeck.Clear();
        int allSpots = fakeSpots != null ? fakeSpots.Length : 0;
        for (int i = 0; i < allSpots; i++)
        {
            if (IsInCurrentRegion(fakeSpotRegions, i))
            {
                spotDeck.Add(i);
            }
        }
        int spotCount = spotDeck.Count;
        if (fakeKindChoices.Count == 0 || spotCount == 0)
        {
            return;
        }
        int count = MonsterRuleMath.PickFakeCount(rules.fakes.minFakes, rules.fakes.maxFakes, spotCount, Random.value * 0.9999);
        if (!phantomsByViewer.TryGetValue(viewer, out List<TrackedBrain> list))
        {
            list = new List<TrackedBrain>(4);
            phantomsByViewer.Add(viewer, list);
        }
        for (int n = 0; n < count; n++)
        {
            int pick = Random.Range(n, spotDeck.Count);
            int spotIndex = spotDeck[pick];
            spotDeck[pick] = spotDeck[n];
            spotDeck[n] = spotIndex;

            Transform spot = fakeSpots[spotIndex];
            MonsterKind kind = fakeKindChoices[Random.Range(0, fakeKindChoices.Count)];
            MonsterBrain brain = CreateBrain(kind, nextFakeId++, spot.position, spot.eulerAngles.y, true, viewer);
            list.Add(new TrackedBrain { brain = brain });
        }
    }

    // 여러 지역 맵에서 index번째 물체가 지금 지역에 있는지. 지역 번호표가 없으면(한 지역 맵) 늘 true.
    private bool IsInCurrentRegion(int[] regionTable, int index)
    {
        if (regionTable == null || index >= regionTable.Length || hallucination == null)
        {
            return true;
        }
        return regionTable[index] == hallucination.CurrentRegionIndex;
    }

    // 그 사람의 가짜를 모두 지운다. tellViewer = 그 사람 화면에서도 사라지게 알릴지.
    private void RemovePhantomsOf(ulong viewer, bool tellViewer)
    {
        if (!phantomsByViewer.TryGetValue(viewer, out List<TrackedBrain> list))
        {
            return;
        }
        if (tellViewer)
        {
            remoteChannels.TryGetValue(viewer, out MonsterNetworkChannel channel);
            for (int i = 0; i < list.Count; i++)
            {
                MonsterBrain brain = list[i].brain;
                if (viewer == ServerLocalId)
                {
                    ApplyLocalState(brain.id, brain.kind, brain.position, brain.yaw, MonsterState.Gone, true);
                }
                else if (channel != null && list[i].everSent)
                {
                    channel.SendPrivateState(brain.id, brain.kind, brain.position, brain.yaw, MonsterState.Gone);
                }
            }
        }
        list.Clear();
    }

    private void ClearAllPhantoms(bool tellViewers)
    {
        viewerKeys.Clear();
        foreach (ulong key in phantomsByViewer.Keys)
        {
            viewerKeys.Add(key);
        }
        for (int i = 0; i < viewerKeys.Count; i++)
        {
            RemovePhantomsOf(viewerKeys[i], tellViewers);
        }
    }

    // =====================================================================================
    // IMonsterWorld: 두뇌가 부르는 일 (서버에서만 불린다)
    // =====================================================================================

    public bool TryGetWalkableGround(Vector3 position, out float groundY)
    {
        // 지금 발 높이 + 0.5m(오를 수 있는 턱)에서 아래로 쏜다. 그보다 높은 벽·바위 위는 처음부터 닿지 않는다.
        // 벽 속에서 쏜 광선은 벽 겉면을 맞히지 않으므로(뒷면은 무시) 벽 쪽 걸음은 "땅 없음"이 되어 멈춘다.
        Vector3 from = new Vector3(position.x, position.y + maxStepUp, position.z);
        if (Physics.Raycast(from, Vector3.down, out RaycastHit hit, maxStepUp + 3f, groundMask, QueryTriggerInteraction.Ignore)
            && hit.normal.y >= minWalkableNormalY)
        {
            groundY = hit.point.y;
            return true;
        }
        groundY = position.y;
        return false;
    }

    // 돈 주머니를 떨어뜨릴 땅 높이 (걷기 규칙 없이 그냥 가장 가까운 아래 땅)
    private bool TryGetGround(Vector3 position, out float groundY)
    {
        Vector3 from = new Vector3(position.x, position.y + 2.5f, position.z);
        if (Physics.Raycast(from, Vector3.down, out RaycastHit hit, 8f, groundMask, QueryTriggerInteraction.Ignore))
        {
            groundY = hit.point.y;
            return true;
        }
        groundY = position.y;
        return false;
    }

    public bool IsBlocked(Vector3 from, Vector3 direction, float distance, float radius)
    {
        // 가파른 면(벽, 큰 바위 옆구리)에 닿으면 막힌 것. 완만한 비탈은 막힌 게 아니다.
        return Physics.SphereCast(from, radius, direction, out RaycastHit hit, distance, groundMask, QueryTriggerInteraction.Ignore)
               && hit.normal.y < 0.6f;
    }

    public bool HasLineOfSight(Vector3 from, Vector3 to)
    {
        return !Physics.Linecast(from, to, groundMask, QueryTriggerInteraction.Ignore);
    }

    public void HurtPlayer(MonsterCrewMember victim, MonsterKind attacker, int damage, Vector3 source, HitStyle style, Vector3 impulse)
    {
        if (victim.isLocal)
        {
            if (localReceiver != null)
            {
                localReceiver.ApplyHit(attacker, damage, source, style, impulse);
            }
        }
        else if (victim.remoteChannel != null)
        {
            victim.remoteChannel.SendHit(attacker, damage, source, style, impulse);
        }
    }

    // 여우 굴 입구 자리 (시작할 때 한 번만 모은다). 꺼져 있는 지역의 굴도 넣는다 (자리만 쓴다).
    private Vector3[] foxDenMouths = new Vector3[0];

    private void CollectFoxDens()
    {
        FoxDen[] dens = FindObjectsByType<FoxDen>(FindObjectsInactive.Include, FindObjectsSortMode.None);
        foxDenMouths = new Vector3[dens.Length];
        for (int i = 0; i < dens.Length; i++)
        {
            foxDenMouths[i] = dens[i].MouthPosition;
        }
    }

    public bool TryFindLitFire(Vector3 from, float radius, out Vector3 firePosition)
    {
        firePosition = Vector3.zero;
        if (braziers == null)
        {
            return false;
        }
        float bestSqr = radius * radius;
        bool found = false;
        for (int i = 0; i < braziers.Length; i++)
        {
            FireBrazier brazier = braziers[i];
            if (brazier == null || !brazier.IsLit)
            {
                continue;
            }
            Vector3 fire = brazier.FirePosition;
            float dx = fire.x - from.x;
            float dz = fire.z - from.z;
            float sqr = dx * dx + dz * dz;
            if (sqr <= bestSqr)
            {
                bestSqr = sqr;
                firePosition = fire;
                found = true;
            }
        }
        return found;
    }

    public int FoxDenCount => foxDenMouths.Length;

    public Vector3 GetFoxDen(int index)
    {
        return foxDenMouths[index];
    }

    public bool HasPocketMoney(MonsterCrewMember member)
    {
        // 돈 체계가 없는 맵이면 훔칠 것도 없다
        return rewards != null && MonsterRuleMath.FoxMayTarget(rewards.ServerGetPocket(member.clientId));
    }

    public int StealFrom(MonsterCrewMember victim)
    {
        if (rewards == null)
        {
            return 0;
        }
        FoxRules fox = rules.fox;
        int pocket = rewards.ServerGetPocket(victim.clientId);
        int amount = MonsterRuleMath.StealAmount(pocket, fox.stealFraction, fox.stealMin, fox.stealMax);
        int taken = amount > 0 ? rewards.ServerTakeFromPocket(victim.clientId, amount) : 0;
        // 금액은 털린 사람에게만 (0이면 "빈 주머니를 뒤졌다"는 안내)
        if (victim.isLocal)
        {
            if (localReceiver != null)
            {
                localReceiver.NotifyStolen(taken);
            }
        }
        else if (victim.remoteChannel != null)
        {
            victim.remoteChannel.SendStolen(taken);
        }
        return taken;
    }

    public void SnuffLantern(MonsterCrewMember victim, float seconds)
    {
        if (victim.isLocal)
        {
            if (localReceiver != null)
            {
                localReceiver.SnuffLantern(seconds);
            }
        }
        else if (victim.remoteChannel != null)
        {
            victim.remoteChannel.SendSnuff(seconds);
        }
    }

    public void GrabPlayer(MonsterCrewMember victim, int monsterId, Vector3 holdPoint)
    {
        if (victim.isLocal)
        {
            if (localReceiver != null)
            {
                localReceiver.BeginGrab(monsterId, holdPoint);
            }
        }
        else if (victim.remoteChannel != null)
        {
            victim.remoteChannel.SendGrab(monsterId, holdPoint);
        }
    }

    public void ReleasePlayer(ulong victimClientId, Vector3 impulse)
    {
        MonsterCrewMember victim = crew.Find(victimClientId);
        if (victim == null)
        {
            return;
        }
        if (victim.isLocal)
        {
            if (localReceiver != null)
            {
                localReceiver.EndGrab(impulse);
            }
        }
        else if (victim.remoteChannel != null)
        {
            victim.remoteChannel.SendRelease(impulse);
        }
    }

    public void DropStolenMoney(Vector3 position, int amount)
    {
        if (dropAmounts.Length == 0 || amount <= 0)
        {
            return;
        }
        // 빈 칸을 찾는다. 다 차 있으면 가장 오래된 칸을 다시 쓴다 (그 주머니는 사라진다).
        int slot = -1;
        for (int i = 0; i < dropActive.Length; i++)
        {
            if (!dropActive[i])
            {
                slot = i;
                break;
            }
        }
        if (slot < 0)
        {
            slot = nextDropSlot;
            nextDropSlot = (nextDropSlot + 1) % dropActive.Length;
        }
        if (TryGetGround(position, out float groundY))
        {
            position.y = groundY;
        }
        dropAmounts[slot] = amount;
        dropActive[slot] = true;
        dropPool[slot].ShowAt(position);
        if (Broadcaster != null)
        {
            Broadcaster.BroadcastDropSpawned(slot, position); // 금액은 보내지 않는다
        }
    }

    public void AddContribution(ulong clientId, int points)
    {
        if (rewards != null)
        {
            rewards.ServerAddContribution(clientId, points);
        }
    }

    // =====================================================================================
    // 이 PC의 도구·물체가 부르는 함수. 참가자 PC면 요청만 보내고, 혼자 하기·방장이면 바로 판정한다.
    // =====================================================================================

    /// <summary>내가 돌을 던졌다 (StoneThrower가 부른다. 내 화면의 돌은 이미 날아가고 있다).</summary>
    public void ThrowStone(Vector3 origin, Vector3 velocity)
    {
        if (clientMode)
        {
            if (localChannel != null)
            {
                localChannel.RequestThrowStone(origin, velocity);
            }
            return;
        }
        if (Broadcaster != null)
        {
            Broadcaster.BroadcastStoneThrown(origin, velocity, ServerLocalId);
        }
        ResolveStone(ServerLocalId, origin, velocity);
    }

    public void OpenMimic(int monsterId)
    {
        if (clientMode)
        {
            if (localChannel != null)
            {
                localChannel.RequestOpenMimic(monsterId);
            }
            return;
        }
        ServerHandleOpenMimic(ServerLocalId, monsterId);
    }

    public void SetRescueHold(int monsterId, bool holding)
    {
        if (clientMode)
        {
            if (localChannel != null)
            {
                localChannel.RequestRescueHold(monsterId, holding);
            }
            return;
        }
        ServerHandleRescueHold(ServerLocalId, monsterId, holding);
    }

    public void ClaimDrop(int dropId)
    {
        if (clientMode)
        {
            if (localChannel != null)
            {
                localChannel.RequestClaimDrop(dropId);
            }
            return;
        }
        Vector3 position = localMovement != null ? localMovement.transform.position : Vector3.zero;
        ServerHandleClaimDrop(ServerLocalId, dropId, position);
    }

    // =====================================================================================
    // 서버: 요청 처리 (방장 PC에서는 통로가, 혼자 하기에서는 위 함수가 부른다)
    // =====================================================================================

    /// <summary>참가자가 들어왔다: 몬스터가 노릴 수 있는 사람에 넣고, 지금 몬스터·주머니 상태를 보낸다.</summary>
    public void ServerHandlePlayerJoined(ulong clientId, NetworkCrewAvatar avatar, MonsterNetworkChannel channel)
    {
        if (clientMode || avatar == null)
        {
            return;
        }
        crew.Add(new MonsterCrewMember(clientId, avatar, channel));
        remoteChannels[clientId] = channel;
        for (int i = 0; i < realBrains.Length; i++)
        {
            MonsterBrain brain = realBrains[i].brain;
            channel.SendPrivateState(brain.id, brain.kind, brain.position, brain.yaw, brain.State);
        }
        for (int i = 0; i < dropActive.Length; i++)
        {
            if (dropActive[i])
            {
                channel.SendDropSnapshot(i, dropPool[i].transform.position);
            }
        }
        for (int i = 0; braziers != null && i < braziers.Length; i++)
        {
            if (braziers[i].IsLit)
            {
                channel.SendBrazierSnapshot(i); // 이미 붙은 화로는 늦게 들어온 사람 화면에도 타고 있어야 한다
            }
        }
        // 이 사람의 가짜 몬스터: 환각이 이미 정해졌으면 다음 프레임부터 보내진다 (everSent = false라서).
    }

    public void ServerHandlePlayerLeft(ulong clientId)
    {
        for (int i = 0; i < realBrains.Length; i++)
        {
            realBrains[i].brain.OnPlayerLeft(clientId);
        }
        RemovePhantomsOf(clientId, false);
        phantomsByViewer.Remove(clientId);
        crew.Remove(clientId);
        remoteChannels.Remove(clientId);
    }

    /// <summary>참가자가 돌을 던졌다. senderPosition = 방장 PC가 보고 있는 그 사람 몸 위치.</summary>
    public void ServerHandleThrow(ulong clientId, Vector3 origin, Vector3 velocity, Vector3 senderPosition)
    {
        if (clientMode)
        {
            return;
        }
        StoneRules stone = rules.stone;
        // 몸에서 너무 먼 곳에서 던졌다고 하면 받지 않는다 (몸 가운데에서 눈·손까지 약 1.5m를 더 봐준다)
        float tolerance = stone.originTolerance + 1.5f;
        if ((origin - senderPosition).sqrMagnitude > tolerance * tolerance)
        {
            return;
        }
        // 정해진 빠르기보다 세게 던졌다고 하면 줄인다
        velocity = Vector3.ClampMagnitude(velocity, stone.maxThrowSpeed * 1.05f); // 끝까지 모은 힘보다 빠른 돌은 깎는다 (속임 막기)
        if (projectiles != null)
        {
            projectiles.Launch(origin, velocity, stone.gravity, stone.maxFlightSeconds); // 방장 화면에도 그린다
        }
        if (Broadcaster != null)
        {
            Broadcaster.BroadcastStoneThrown(origin, velocity, clientId);
        }
        ResolveStone(clientId, origin, velocity);
    }

    // 던진 돌이 어디에 떨어지고, 어느 진짜 몬스터에 먼저 맞는지 계산한다.
    // 가짜 몬스터는 넣지 않는다: 돌이 그냥 지나간다 (이것이 환각을 확인하는 방법).
    private void ResolveStone(ulong throwerId, Vector3 origin, Vector3 velocity)
    {
        StoneRules stone = rules.stone;
        float step = Mathf.Max(0.01f, stone.traceStep);
        Vector3 from = origin;
        for (float t = step; t <= stone.maxFlightSeconds + 0.0001f; t += step)
        {
            Vector3 to = MonsterRuleMath.StonePosition(origin, velocity, stone.gravity, t);
            Vector3 segment = to - from;
            float length = segment.magnitude;
            bool hitGround = false;
            Vector3 landing = to;
            if (length > 0.0001f && Physics.Raycast(from, segment / length, out RaycastHit hit, length, groundMask, QueryTriggerInteraction.Ignore))
            {
                hitGround = true;
                landing = hit.point;
                to = hit.point; // 땅에 닿은 곳까지만 몬스터를 검사한다
            }

            MonsterBrain struck = FindFirstMonsterOnSegment(from, to);
            if (struck != null)
            {
                struck.OnStoneHit(throwerId);
                NotifyStoneLanded(throwerId, struck.position);
                return;
            }
            if (hitGround)
            {
                NotifyStoneLanded(throwerId, landing);
                return;
            }
            from = to;
        }
        NotifyStoneLanded(throwerId, from);
    }

    private MonsterBrain FindFirstMonsterOnSegment(Vector3 from, Vector3 to)
    {
        MonsterBrain best = null;
        float bestFraction = float.MaxValue;
        for (int i = 0; i < realBrains.Length; i++)
        {
            MonsterBrain brain = realBrains[i].brain;
            if (brain.State == MonsterState.Gone)
            {
                continue;
            }
            if (MonsterRuleMath.SegmentHitsSphere(from, to, brain.BodyCenter, brain.BodyRadius, out float fraction)
                && fraction < bestFraction)
            {
                bestFraction = fraction;
                best = brain;
            }
        }
        return best;
    }

    // 돌 떨어지는 소리: 진짜 몬스터 모두와, 던진 사람 눈에만 보이는 가짜 몬스터가 듣는다 (가짜도 진짜처럼 반응해야 하니까).
    private void NotifyStoneLanded(ulong throwerId, Vector3 landing)
    {
        for (int i = 0; i < realBrains.Length; i++)
        {
            realBrains[i].brain.OnStoneLanded(landing);
        }
        if (phantomsByViewer.TryGetValue(throwerId, out List<TrackedBrain> list))
        {
            for (int i = 0; i < list.Count; i++)
            {
                list[i].brain.OnStoneLanded(landing);
            }
        }
    }

    public void ServerHandleOpenMimic(ulong clientId, int monsterId)
    {
        if (clientMode || monsterId < 0 || monsterId >= realBrains.Length)
        {
            return;
        }
        realBrains[monsterId].brain.OnOpenRequested(crew.Find(clientId));
    }

    public void ServerHandleRescueHold(ulong clientId, int monsterId, bool holding)
    {
        if (clientMode || monsterId < 0 || monsterId >= realBrains.Length)
        {
            return;
        }
        realBrains[monsterId].brain.OnRescueHold(clientId, holding);
    }

    public void ServerHandleClaimDrop(ulong clientId, int dropId, Vector3 senderPosition)
    {
        if (clientMode || dropId < 0 || dropId >= dropActive.Length || !dropActive[dropId])
        {
            return; // 이미 누가 주웠다
        }
        Vector3 dropPosition = dropPool[dropId].transform.position;
        float dx = dropPosition.x - senderPosition.x;
        float dz = dropPosition.z - senderPosition.z;
        if (dx * dx + dz * dz > claimReach * claimReach)
        {
            return; // 멀리서 주운 척
        }
        int amount = dropAmounts[dropId];
        dropActive[dropId] = false;
        dropAmounts[dropId] = 0;
        dropPool[dropId].Hide();
        if (rewards != null)
        {
            rewards.ServerAddToPocket(clientId, amount);
        }
        // 얼마였는지는 주운 사람만 안다
        if (clientId == ServerLocalId)
        {
            if (localReceiver != null)
            {
                localReceiver.NotifyRecovered(amount);
            }
        }
        else if (remoteChannels.TryGetValue(clientId, out MonsterNetworkChannel channel) && channel != null)
        {
            channel.SendRecovered(amount);
        }
        if (Broadcaster != null)
        {
            Broadcaster.BroadcastDropTaken(dropId);
        }
    }

    // =====================================================================================
    // 이 PC 화면: 받은 상태를 몸에 넘기기 (참가자 PC, 그리고 방장 자신의 가짜 몬스터)
    // =====================================================================================

    private void ApplyLocalState(int monsterId, MonsterKind kind, Vector3 position, float yaw, MonsterState state, bool snap)
    {
        if (monsterId >= 0 && realMonsters != null && monsterId < realMonsters.Length)
        {
            realMonsters[monsterId].ApplyState(position, yaw, state, snap);
            return;
        }
        // 진짜 목록에 없는 번호 = 이 PC 화면에만 보이는 몬스터. 같은 종류의 빈 몸을 빌린다.
        if (!activeFakeViews.TryGetValue(monsterId, out MonsterView view))
        {
            if (state == MonsterState.Gone)
            {
                return; // 이미 정리됐다
            }
            view = BorrowFakeView(kind);
            if (view == null)
            {
                return; // 빈 몸이 모자라다 (만들기 도구가 종류마다 두 개씩 만든다)
            }
            view.FakeId = monsterId;
            view.gameObject.SetActive(true);
            view.ApplyState(position, yaw, state, true);
            activeFakeViews.Add(monsterId, view);
            return;
        }
        view.ApplyState(position, yaw, state, snap);
        if (state == MonsterState.Gone)
        {
            activeFakeViews.Remove(monsterId); // 몸은 천천히 사라진 뒤 스스로 풀로 돌아간다
        }
    }

    private MonsterView BorrowFakeView(MonsterKind kind)
    {
        if (fakePool == null)
        {
            return null;
        }
        for (int i = 0; i < fakePool.Length; i++)
        {
            MonsterView candidate = fakePool[i];
            if (candidate.Kind == kind && !candidate.gameObject.activeSelf)
            {
                return candidate;
            }
        }
        return null;
    }

    private void ClearLocalFakeViews()
    {
        foreach (MonsterView view in activeFakeViews.Values)
        {
            view.ReturnToPool();
        }
        activeFakeViews.Clear();
    }

    private void HideAllDrops()
    {
        for (int i = 0; i < dropActive.Length; i++)
        {
            dropActive[i] = false;
            dropAmounts[i] = 0;
            dropPool[i].Hide();
        }
    }

    // ---------------------------------------------------------------- 참가자 PC: 통로가 부르는 함수

    public void ClientReceiveState(int monsterId, MonsterKind kind, Vector3 position, float yaw, MonsterState state, bool snap)
    {
        if (clientMode)
        {
            ApplyLocalState(monsterId, kind, position, yaw, state, snap);
        }
    }

    public void ClientReceiveHit(MonsterKind attacker, int damage, Vector3 source, HitStyle style, Vector3 impulse)
    {
        if (localReceiver != null)
        {
            localReceiver.ApplyHit(attacker, damage, source, style, impulse);
        }
    }

    public void ClientReceiveGrab(int monsterId, Vector3 holdPoint)
    {
        if (localReceiver != null)
        {
            localReceiver.BeginGrab(monsterId, holdPoint);
        }
    }

    public void ClientReceiveRelease(Vector3 impulse)
    {
        if (localReceiver != null)
        {
            localReceiver.EndGrab(impulse);
        }
    }

    public void ClientReceiveSnuff(float seconds)
    {
        if (localReceiver != null)
        {
            localReceiver.SnuffLantern(seconds);
        }
    }

    public void ClientReceiveStolen(int amount)
    {
        if (localReceiver != null)
        {
            localReceiver.NotifyStolen(amount);
        }
    }

    public void ClientReceiveRecovered(int amount)
    {
        if (localReceiver != null)
        {
            localReceiver.NotifyRecovered(amount);
        }
    }

    public void ClientStoneThrown(Vector3 origin, Vector3 velocity, ulong throwerId)
    {
        if (throwerId == LocalClientId || projectiles == null)
        {
            return; // 내가 던진 돌은 이미 내 화면에서 날아가고 있다
        }
        projectiles.Launch(origin, velocity, rules.stone.gravity, rules.stone.maxFlightSeconds, rules.stone.breakImpactSpeed);
    }

    // =====================================================================================
    // 꺼진 화로에 불 붙이기 (FireBrazier가 부른다). 불이 붙었는지는 방장이 정하고 모두에게 맞춘다 (CLAUDE.md 7번).
    // 숨길 정보가 아니다: 누가 붙였는지는 보내지 않지만, 불은 모두의 눈에 보인다.
    // =====================================================================================

    /// <summary>내가 index번 화로에 랜턴 불을 옮겨 붙였다.</summary>
    public void LightBrazier(int index)
    {
        if (clientMode)
        {
            if (localChannel != null)
            {
                localChannel.RequestLightBrazier(index);
            }
            return;
        }
        ServerLightBrazier(index);
    }

    /// <summary>방장: 화로에 불을 붙이고 모두에게 알린다. 이미 붙었으면 아무 일도 없다.</summary>
    public void ServerLightBrazier(int index)
    {
        if (clientMode || braziers == null || index < 0 || index >= braziers.Length || braziers[index].IsLit)
        {
            return;
        }
        ApplyBrazierLit(index);
        if (Broadcaster != null)
        {
            Broadcaster.BroadcastBrazierLit(index);
        }
    }

    public void ClientBrazierLit(int index)
    {
        if (clientMode && braziers != null && index >= 0 && index < braziers.Length && !braziers[index].IsLit)
        {
            ApplyBrazierLit(index);
        }
    }

    private void ApplyBrazierLit(int index)
    {
        braziers[index].SetLit(true);
        AudioDirector.PlaySfx(SfxNames.BrazierLight, braziers[index].FirePosition, 0.9f);
    }

    private void PutOutAllBraziers()
    {
        if (braziers == null)
        {
            return;
        }
        for (int i = 0; i < braziers.Length; i++)
        {
            braziers[i].SetLit(false);
        }
    }

    /// <summary>
    /// 땅에 떨어진 던진 돌을 내가 주웠다 (ThrownStonePickup이 부른다. 내 화면의 돌은 이미 숨겼다).
    /// 다른 사람 화면의 같은 돌도 숨겨야 둘이 같은 돌을 또 줍지 않는다. 돌 개수는 각자 PC가 센다(숨길 정보 아님).
    /// </summary>
    public void PickUpThrownStone(Vector3 position)
    {
        if (clientMode)
        {
            if (localChannel != null)
            {
                localChannel.RequestPickThrownStone(position);
            }
            return;
        }
        ServerHandleStonePicked(position);
    }

    /// <summary>방장: 누군가 던진 돌을 주웠다. 방장 화면의 돌을 숨기고 모두에게 알린다.</summary>
    public void ServerHandleStonePicked(Vector3 position)
    {
        if (projectiles != null)
        {
            projectiles.HideRestingNear(position);
        }
        if (Broadcaster != null)
        {
            Broadcaster.BroadcastStonePicked(position);
        }
    }

    public void ClientStonePicked(Vector3 position)
    {
        if (projectiles != null)
        {
            projectiles.HideRestingNear(position);
        }
    }

    public void ClientDropSpawned(int dropId, Vector3 position)
    {
        if (clientMode && dropId >= 0 && dropId < dropPool.Length)
        {
            dropPool[dropId].ShowAt(position);
        }
    }

    public void ClientDropTaken(int dropId)
    {
        if (clientMode && dropId >= 0 && dropId < dropPool.Length)
        {
            dropPool[dropId].Hide();
        }
    }

    // ---------------------------------------------------------------- 개발용 (F 키 디버그 도구가 읽는다)

    /// <summary>개발용: 이 PC 화면의 가짜 몬스터 수. 서버 PC에서만 정확하다.</summary>
    public int DebugLocalPhantomCount =>
        phantomsByViewer.TryGetValue(ServerLocalId, out List<TrackedBrain> list) ? list.Count : 0;
}
