// =============================================================================
// HallucinationView.cs
// 역할: 환각의 "화면 쪽". 서버 역할(HallucinationAuthority)이 보낸 목록대로
//       진짜 함정 일부를 안 보이게 하고, 추가 물체(함정·보물 모양)를 풀에서 꺼내 그린다.
//       플레이어가 추가 물체를 만지면 서버에 번호만 알리고, 돌아온 결과대로 연출한다.
// 붙이는 곳: 씬의 LocalHallucinationView 오브젝트 (맵 빌더가 만든다). 이 컴퓨터의 플레이어 하나당 하나.
//
// 이 스크립트는 "누가 환각에 걸렸는지", "어떤 물체가 가짜인지"를 모른다. 받은 목록만 따른다. (CLAUDE.md 7번)
// 목록은 혼자 하기·방장이면 같은 PC의 서버 역할이, 참가자면 방장 PC가 네트워크로(HallucinationNetworkChannel) 보내 준다.
//
// 진짜 함정을 숨길 때는 그림(Renderer)만 끈다. 밟는 판정(Collider와 Trap)은 그대로 살아 있어서 밟으면 아프다.
// 추가 물체는 미리 만들어 둔 풀(pool)에서 꺼내 쓴다. 게임 중에 새로 만들거나 지우지 않는다. (CLAUDE.md 1번)
// =============================================================================
using UnityEngine;

public class HallucinationView : MonoBehaviour
{
    [Header("연결")]
    [SerializeField, Tooltip("서버 역할. 물체를 만지면 여기에 알린다")]
    private HallucinationAuthority authority;

    [SerializeField, Tooltip("가짜 물체 흔들림 담당")]
    private HallucinationWobble wobble;

    [Header("이 지역의 물체 (맵 빌더가 채운다)")]
    [SerializeField, Tooltip("진짜 함정 목록. 순서 번호가 id다. 서버 역할의 목록과 순서가 같아야 한다")]
    private Trap[] worldTraps;

    [SerializeField, Tooltip("함정 모양 추가 물체 풀. 한 지역에서 동시에 보일 수 있는 최대 개수만큼 둔다")]
    private PhantomObject[] trapPool;

    [SerializeField, Tooltip("보물 모양 추가 물체 풀")]
    private PhantomObject[] treasurePool;

    [SerializeField, Tooltip("울타리 모양 추가 물체 풀 (환각자 눈에만 길을 막는 울타리). 없으면 비워 둔다")]
    private PhantomObject[] fencePool;

    // 함정마다 그림(Renderer) 목록을 미리 찾아 둔다. 숨길 때마다 찾으면 느리다.
    // Renderer[][]: "목록의 목록". 함정 하나에 덮개와 나뭇가지 여러 개가 있어서 이렇게 담는다.
    private Renderer[][] trapRenderers;
    // 지금 이 화면에서 숨겨 둔 진짜 함정인지. 발동하면 드러나서 false가 된다.
    private bool[] trapHidden;

    [Header("신기루 함정 연출 (가짜 보물이 모래로 부서질 때)")]
    [SerializeField, Tooltip("부서지는 모래 색. 채도 낮게")]
    private Color sandColor = new Color(0.86f, 0.78f, 0.62f, 1f);

    [SerializeField, Tooltip("모래 먼지 크기")]
    private float sandDustSize = 0.6f;

    [SerializeField, Tooltip("화면 흔들림 세기 0~1 (설정에서 끄면 무시)")]
    private float crumbleShake = 0.15f;

    [SerializeField, Tooltip("무너진 자리에 남는 모래 더미 머티리얼 (맵 빌더가 넣는다). 비워 두면 더미 없이 무너지기만 한다")]
    private Material sandMoundMaterial;

    [SerializeField, Tooltip("동시에 남을 수 있는 모래 더미 수. 넘치면 가장 오래된 더미를 다시 쓴다")]
    private int sandMoundCount = 3;

    [SerializeField, Tooltip("모래 더미가 무너진 자리에 머무는 시간 (초). 그 뒤 천천히 땅에 스며든다")]
    private float sandMoundLinger = 3f;

    [SerializeField, Tooltip("모래 더미가 땅에 스며드는 시간 (초)")]
    private float sandMoundSinkTime = 2f;

    [SerializeField, Tooltip("한 번에 바람에 날리는 모래 알갱이 수 (무너지는 동안 세 번 날린다)")]
    private int driftGrainsPerBurst = 10;

    [SerializeField, Tooltip("바람 방향이 만진 사람 반대쪽에서 옆으로 틀어지는 각도 (도). 0이면 정확히 반대쪽")]
    private float windTurnDegrees = 25f;

    [Header("가짜 함정이 사라질 때 (밟은 사람 화면에서만)")]
    [SerializeField, Tooltip("흩어지는 모래 아지랑이 크기. 작고 옅게")]
    private float meltDustSize = 0.45f;

    [SerializeField, Tooltip("흩어지는 모래 알갱이 수")]
    private int meltGrainCount = 6;

    [SerializeField, Tooltip("사르르 소리 크기 0~1. 0이면 소리 없음")]
    private float meltSoundVolume = 0.35f;

    // 사르르 소리: 소리 파일이 아직 없어서 시작할 때 한 번 코드로 만든다 (모래가 흩어지는 낮은 쉬익 소리)
    private AudioClip meltSound;

    // 참가자일 때 방장에게 "만졌어요"를 보내는 통로. 혼자 하기에서는 null.
    private HallucinationNetworkChannel networkChannel;
    // 마지막으로 만진 이 PC 플레이어의 체력·이동 (참가자는 판정 결과가 나중에 와서 기억해 둔다)
    private PlayerHealth lastToucherHealth;
    private PlayerMovement lastToucherMovement;

    private void Awake()
    {
        trapRenderers = new Renderer[worldTraps.Length][];
        trapHidden = new bool[worldTraps.Length];
        for (int i = 0; i < worldTraps.Length; i++)
        {
            trapRenderers[i] = worldTraps[i].GetComponentsInChildren<Renderer>(true);
        }

        InitPool(trapPool);
        InitPool(treasurePool);
        InitPool(fencePool);
        meltSound = CreateSandHissClip();
        CreateSandMounds();
    }

    // 모래 더미 풀: 시작할 때 몇 개만 만들어 두고 돌려 쓴다 (게임 중 새로 만들지 않는다).
    private PhantomSandMound[] sandMounds;
    private int nextSandMound;

    private void CreateSandMounds()
    {
        if (sandMoundMaterial == null)
        {
            sandMounds = new PhantomSandMound[0];
            return;
        }
        sandMounds = new PhantomSandMound[Mathf.Max(1, sandMoundCount)];
        for (int i = 0; i < sandMounds.Length; i++)
        {
            sandMounds[i] = PhantomSandMound.Create(transform, sandMoundMaterial);
        }
    }

    /// <summary>
    /// 바람 방향: 만진 사람에게서 물체 쪽으로(= 사람 반대쪽), 땅과 나란하게, 옆으로 조금 틀어서.
    /// 모래가 만진 사람 쪽으로 빨려 오면 "입으로 빨아들이는 것 같다"(2026-12 사용자 지적)라서 늘 반대쪽으로 날린다.
    /// </summary>
    private Vector3 WindAwayFromToucher(Vector3 objectPosition)
    {
        Vector3 from;
        if (lastToucherMovement != null)
        {
            from = lastToucherMovement.transform.position;
        }
        else
        {
            Camera cam = Camera.main; // 만질 때 한 번만 불리므로 괜찮다
            from = cam != null ? cam.transform.position : objectPosition - Vector3.forward;
        }
        Vector3 away = objectPosition - from;
        away.y = 0f;
        if (away.sqrMagnitude < 0.0001f)
        {
            away = Vector3.forward;
        }
        away.Normalize();
        // 한쪽으로만 틀면 늘 같은 쪽으로 날아 기계적으로 보여서, 물체 위치로 왼쪽/오른쪽을 정한다 (같은 자리면 같은 방향).
        float sign = (Mathf.FloorToInt(objectPosition.x + objectPosition.z) & 1) == 0 ? 1f : -1f;
        return Quaternion.Euler(0f, windTurnDegrees * sign, 0f) * away;
    }

    /// <summary>무너진 자리에 모래 더미를 놓는다. 땅을 찾아 비탈을 따라 눕히고, 물체가 무너지는 동안 자라게 한다.</summary>
    private void PlaceSandMound(PhantomObject phantom, float crumbleDuration)
    {
        if (sandMounds.Length == 0)
        {
            return;
        }
        Vector3 basePoint = phantom.VisualBasePoint;
        Vector3 ground = basePoint;
        Vector3 normal = Vector3.up;
        // 실제 땅 면에 붙인다 (설계 높이만 믿으면 뜨거나 묻힌다 — CLAUDE.md 1번). 만질 때 한 번이라 Raycast 비용은 문제없다.
        if (Physics.Raycast(basePoint + Vector3.up * 0.6f, Vector3.down, out RaycastHit hit, 1.5f, ~0, QueryTriggerInteraction.Ignore))
        {
            ground = hit.point;
            normal = hit.normal;
        }
        // 보물 크기에 맞춘 낮은 더미: 폭은 보물보다 조금 넓게, 높이는 보물 높이의 35% (최대 0.3m)
        float radius = Mathf.Clamp(phantom.FootprintRadius * 1.35f, 0.25f, 0.9f);
        float height = Mathf.Clamp(phantom.VisualHeight * 0.35f, 0.08f, 0.3f);
        PhantomSandMound mound = sandMounds[nextSandMound];
        nextSandMound = (nextSandMound + 1) % sandMounds.Length;
        float yaw = phantom.transform.eulerAngles.y;
        // 보물이 꺼지기 시작한 뒤(25%)부터 자라서, 보물이 다 묻힐 때쯤 다 자란다.
        mound.Play(ground, normal, yaw, radius, height, crumbleDuration * 0.25f, crumbleDuration * 0.8f, sandMoundLinger, sandMoundSinkTime);
    }

    private void HideSandMounds()
    {
        for (int i = 0; sandMounds != null && i < sandMounds.Length; i++)
        {
            sandMounds[i].Stop();
        }
    }

    // 0.6초짜리 부드러운 모래 쉬익 소리를 만든다. 무작위 잡음을 아주 낮은 쪽만 남기고(고음 깎기)
    // 앞뒤를 부드럽게 키우고 줄여서 귀에 거슬리지 않게 한다. Awake에서 한 번만 만든다 (게임 중 할당 없음).
    private static AudioClip CreateSandHissClip()
    {
        const int sampleRate = 22050;
        const float length = 0.6f;
        int count = Mathf.RoundToInt(sampleRate * length);
        float[] samples = new float[count];
        System.Random random = new System.Random(7);
        float smooth = 0f;
        for (int i = 0; i < count; i++)
        {
            float noise = (float)random.NextDouble() * 2f - 1f;
            smooth += (noise - smooth) * 0.18f; // 고음을 깎는 아주 단순한 필터
            float t = (float)i / count;
            float envelope = Mathf.Sin(t * Mathf.PI) * (1f - t * 0.5f); // 천천히 커졌다가 작아진다
            samples[i] = smooth * envelope * 0.6f;
        }
        AudioClip clip = AudioClip.Create("PhantomSandHiss", count, 1, sampleRate, false);
        clip.SetData(samples, 0);
        return clip;
    }

    // 진짜 함정이 발동하는 순간을 듣는다. 숨겨 둔 함정이 발동하면 그 자리에서 드러낸다.
    // OnEnable/OnDisable에서 구독과 해제를 짝으로 맞춘다.
    private void OnEnable()
    {
        for (int i = 0; i < worldTraps.Length; i++)
        {
            worldTraps[i].Triggered += OnWorldTrapTriggered;
        }
    }

    private void OnDisable()
    {
        for (int i = 0; i < worldTraps.Length; i++)
        {
            worldTraps[i].Triggered -= OnWorldTrapTriggered;
        }
    }

    /// <summary>
    /// 진짜 함정이 발동했다. 발동은 누구에게나 보이는 일이라 숨길 이유가 없다.
    /// 숨겨 둔 함정이면 이 순간 드러내서, 가시가 솟는 등 원래 발동 모습이 그대로 보이게 한다.
    /// (밟은 사람이 "무엇에 당했는지" 알 수 있게. 드러난 함정은 이 지역이 끝날 때까지 보인다)
    /// </summary>
    private void OnWorldTrapTriggered(Trap trap, Vector3 victimPosition)
    {
        // 함정은 많아야 수십 개이고 발동은 가끔이라, 순서대로 찾아도 비용이 거의 없다.
        for (int i = 0; i < worldTraps.Length; i++)
        {
            if (worldTraps[i] == trap)
            {
                if (trapHidden[i])
                {
                    SetTrapVisible(i, true);
                }
                return;
            }
        }
    }

    /// <summary>
    /// 서버가 보낸 "보여 줄 목록"을 화면에 적용한다. 지난 지역의 환각은 먼저 모두 지운다.
    /// </summary>
    /// <summary>신기루가 한 단계 짙어졌다는 소식이 왔을 때 (단계 1~). 안내 글자(RegionLingerPressure)가 듣는다.</summary>
    public event System.Action<int> MirageDeepened;

    public void ApplyView(HallucinationViewData data)
    {
        // 덧붙이기 소식(오래 머문 지역)이면 지금 보이는 것을 그대로 두고 더하거나 가라앉히기만 한다.
        if (!data.additive)
        {
            ClearView();
        }
        for (int i = 0; i < data.removedSightingIds.Count; i++)
        {
            PhantomObject sinking = FindInUse(data.removedSightingIds[i]);
            if (sinking != null)
            {
                wobble.Remove(sinking.Visual); // 흔들림이 크기를 덮어쓰지 않게 먼저 뺀다
                sinking.BeginSinkLikeTreasure();
            }
        }

        for (int i = 0; i < data.hiddenTrapIds.Count; i++)
        {
            SetTrapVisible(data.hiddenTrapIds[i], false);
        }

        for (int i = 0; i < data.sightings.Count; i++)
        {
            Sighting sighting = data.sightings[i];
            PhantomObject phantom = TakeFreeFromPool(PoolFor(sighting.kind));
            if (phantom == null)
            {
                // 풀이 모자라면 그 물체는 그리지 않는다. 맵 빌더의 풀 개수를 늘리라는 경고.
                Debug.LogWarning("[HallucinationView] " + sighting.kind + " 풀이 모자랍니다. 맵 빌더의 풀 크기를 늘리세요.");
                continue;
            }
            phantom.Show(sighting.id, sighting.position, sighting.yawDegrees);
            // 가짜 함정은 흔들지 않는다: 흔들리면 진짜와 바로 구분돼 함정 환각이 의미가 없다 (테스트 지적).
            // 옵션의 "환각 흔들림"·F7과 상관없이 함정만 뺀다. 보물·울타리는 그대로 은은하게 흔들린다.
            if (sighting.kind != SightingKind.Trap)
            {
                wobble.Add(phantom.Visual);
            }
        }
        if (data.deepenLevel > 0)
        {
            MirageDeepened?.Invoke(data.deepenLevel);
        }
    }

    private PhantomObject[] PoolFor(SightingKind kind)
    {
        switch (kind)
        {
            case SightingKind.Trap:
                return trapPool;
            case SightingKind.Fence:
                return fencePool;
            default:
                return treasurePool;
        }
    }

    /// <summary>
    /// 추가 물체를 플레이어가 만졌을 때 부른다 (몸이 닿거나 E키로 잡거나).
    /// 서버 역할에 번호만 알리고, 돌아온 결과대로 연출만 한다. 피해 같은 실제 결과도 판정 결과대로만 준다.
    /// toucher: 만진 플레이어의 아무 컴포넌트 (PlayerMovement, PlayerInteractor 등). 여기서 체력과 이동을 꺼낸다.
    /// </summary>
    public void ReportTouch(PhantomObject phantom, Component toucher)
    {
        if (toucher != null)
        {
            // 만질 때 한 번만 불리므로 TryGetComponent를 써도 괜찮다.
            // 참가자는 결과가 나중에 오므로, 그때 쓰려고 기억해 둔다 (이 PC의 플레이어는 한 명뿐이다).
            toucher.TryGetComponent(out lastToucherHealth);
            toucher.TryGetComponent(out lastToucherMovement);
        }

        // 참가자: 정답이 방장 PC에 있으므로 번호만 보내고, 결과는 ApplyNetworkTouchResult로 받는다.
        if (networkChannel != null && networkChannel.IsRemoteClient)
        {
            networkChannel.RequestTouch(phantom.SightingId);
            return;
        }

        // 혼자 하기·방장: 같은 PC의 서버 역할에 바로 묻는다.
        SightingTouchResult result = authority.ResolveSightingTouch(phantom.SightingId, lastToucherHealth, lastToucherMovement);
        PlayTouchResult(phantom, result);
    }

    /// <summary>참가자 PC: 방장이 보낸 판정 결과를 받았을 때. 신기루 함정이면 이 PC의 내 캐릭터가 다친다.</summary>
    public void ApplyNetworkTouchResult(int sightingId, SightingTouchResult result)
    {
        PhantomObject phantom = FindInUse(sightingId);
        if (phantom == null || result == SightingTouchResult.Nothing)
        {
            return;
        }
        if (result == SightingTouchResult.MirageTrap)
        {
            authority.ApplyMirageTrapEffect(lastToucherHealth, lastToucherMovement, phantom.Visual.position);
        }
        PlayTouchResult(phantom, result);
    }

    // ---------------------------------------------------------------- 랜턴으로 비춰 보기

    /// <summary>랜턴으로 비춘 결과가 도착했을 때 (0 없음, 1~3 가짜, 4 진짜 숨은 보물). 안내 글을 띄우는 쪽(ItemUser)이 듣는다.</summary>
    public event System.Action<byte> InspectResolved;

    /// <summary>랜턴 불빛을 이 물체에 비췄다고 판정을 요청한다 (닿지 않고 확인만 하므로 피해가 없다).</summary>
    public void RequestInspect(PhantomObject phantom)
    {
        if (networkChannel != null && networkChannel.IsRemoteClient)
        {
            networkChannel.RequestInspect(phantom.SightingId);
            return;
        }
        ApplyInspectResult(phantom.SightingId, authority.ResolveInspect(LocalPlayerKeyForInspect, phantom.SightingId));
    }

    private const ulong LocalPlayerKeyForInspect = HallucinationAuthority.LocalPlayerKey;

    /// <summary>판정 결과대로 연출한다: 가짜는 불빛 속에서 흩어지고, 진짜는 그대로 남는다.</summary>
    public void ApplyInspectResult(int sightingId, byte result)
    {
        if (result >= 1 && result <= 3)
        {
            PhantomObject phantom = FindInUse(sightingId);
            if (phantom != null)
            {
                phantom.BeginDispel();
            }
        }
        InspectResolved?.Invoke(result);
    }

    // ---------------------------------------------------------------- 야영지 지도 탁자

    /// <summary>지도 탁자 결과가 도착했을 때 (결과, 알게 된 가짜의 종류). 화면 안내(토스트)가 듣는다.</summary>
    public event System.Action<CampRevealOutcome, SightingKind> CampRevealResult;

    /// <summary>
    /// 지도 탁자를 쓴다. 참가자는 방장에게 묻고(결과는 ApplyCampRevealResult로 도착), 혼자 하기·방장은 바로 판정한다.
    /// 어떤 물체가 가짜인지는 서버 역할만 알아서, 여기서는 결과만 받아 보여 준다.
    /// </summary>
    public void RequestCampReveal()
    {
        if (networkChannel != null && networkChannel.IsRemoteClient)
        {
            networkChannel.RequestCampReveal();
            return;
        }
        CampRevealOutcome outcome = authority.ResolveCampReveal(HallucinationAuthority.LocalPlayerKey, out int sightingId, out SightingKind kind);
        ApplyCampRevealResult((byte)outcome, sightingId, (byte)kind);
    }

    /// <summary>판정 결과를 화면에 적용한다: 알게 된 가짜는 사라지게 하고, 안내에 알린다.</summary>
    public void ApplyCampRevealResult(byte outcomeValue, int sightingId, byte kindValue)
    {
        CampRevealOutcome outcome = (CampRevealOutcome)outcomeValue;
        if (outcome == CampRevealOutcome.Revealed)
        {
            // 이미 있는 "신기루가 걷히는" 연출을 그대로 쓴다. 멀리 있는 물체라 눈에 안 띄어도 서버 쪽 정리는 끝났다.
            ApplyNetworkTouchResult(sightingId, SightingTouchResult.Dispel);
        }
        CampRevealResult?.Invoke(outcome, (SightingKind)kindValue);
    }

    /// <summary>이 PC 플레이어의 네트워크 통로를 연결한다 (대원이 생길 때 연결, 사라질 때 null).</summary>
    public void SetNetworkChannel(HallucinationNetworkChannel channel)
    {
        networkChannel = channel;
    }

    /// <summary>내가 만진 신기루의 판정이 이 화면에 나왔을 때 (첫 구간 안내 FirstTimeHints가 듣는다). 내 손으로 만진 결과만 온다.</summary>
    public event System.Action<SightingTouchResult> LocalTouchResolved;

    private void PlayTouchResult(PhantomObject phantom, SightingTouchResult result)
    {
        if (result == SightingTouchResult.Nothing)
        {
            return;
        }
        LocalTouchResolved?.Invoke(result);
        // 흔들림을 먼저 멈춰야 사라지는 연출과 크기 조절이 부딪히지 않는다.
        wobble.Remove(phantom.Visual);
        if (result == SightingTouchResult.MirageTrap)
        {
            // 가짜 보물: 피해는 서버 역할이 이미 줬다. 사라지는 모습은 모든 환각이 같다 (흐려지고 일렁이며 연기처럼).
            // 예전의 모래 무너짐(PlayCrumbleEffects)은 "환각 같지 않다"는 테스트 지적으로 쓰지 않는다 (코드는 남겨 둠).
            phantom.BeginDispel();
        }
        else if (result == SightingTouchResult.SecretTreasure)
        {
            // 진짜였다! 나만 본 숨은 보물. 줍는 소리와 함께 사라지고, 나에게만 안내가 뜬다 (골드는 서버가 이미 줬다)
            AudioDirector.PlaySfx(SfxNames.Coin, phantom.Visual.position, 0.9f);
            phantom.BeginDispel();
            if (PlayerInventory.Local != null)
            {
                PlayerInventory.Local.ShowNotice("hallucination.secretTreasure");
            }
        }
        else if (IsInPool(trapPool, phantom))
        {
            // 가짜 함정: 밟은 사람이 "가짜였구나"를 알 수 있게 안개 속으로 흐려지며 일렁이다 사라진다.
            // 번쩍임·화면 흔들림 없이 은은하게. 이 PC에서만 일어난다 (다른 사람에게는 이 함정이 없다)
            // 예전의 모래 녹음(PlayMeltEffects/BeginMelt)은 쓰지 않는다 (코드는 남겨 둠).
            phantom.BeginDispel();
        }
        else
        {
            phantom.BeginDispel();
        }
    }

    private static bool IsInPool(PhantomObject[] pool, PhantomObject phantom)
    {
        for (int i = 0; i < pool.Length; i++)
        {
            if (pool[i] == phantom)
            {
                return true;
            }
        }
        return false;
    }

    private void PlayMeltEffects(Vector3 position)
    {
        TrapImpactEffects effects = TrapImpactEffects.Instance;
        if (effects == null)
        {
            return;
        }
        Vector3 ground = position + Vector3.up * 0.05f;
        effects.PlayDust(ground, meltDustSize, 4);
        // 알갱이는 튀어 오르지 않고 땅 가까이 밟은 사람 반대쪽으로 날린다 (가짜 보물과 같은 "모래였다" 신호)
        effects.PlaySandDrift(ground, 0.4f, WindAwayFromToucher(ground), sandColor, meltGrainCount * 2);
        if (meltSound != null && meltSoundVolume > 0f)
        {
            effects.PlaySound(meltSound, ground, meltSoundVolume);
        }
    }

    private PhantomObject FindInUse(int sightingId)
    {
        // 풀은 몇 개뿐이라 순서대로 찾아도 비용이 거의 없다.
        for (int i = 0; i < trapPool.Length; i++)
        {
            if (trapPool[i].IsInUse && trapPool[i].SightingId == sightingId)
            {
                return trapPool[i];
            }
        }
        for (int i = 0; i < treasurePool.Length; i++)
        {
            if (treasurePool[i].IsInUse && treasurePool[i].SightingId == sightingId)
            {
                return treasurePool[i];
            }
        }
        // 울타리 풀도 찾는다 (참가자가 환각 울타리에 닿았을 때 결과를 받아 사라지게)
        for (int i = 0; fencePool != null && i < fencePool.Length; i++)
        {
            if (fencePool[i].IsInUse && fencePool[i].SightingId == sightingId)
            {
                return fencePool[i];
            }
        }
        return null;
    }

    // 가짜 보물이 위에서부터 모래로 무너져 낮은 모래 더미가 되고, 알갱이는 땅 가까이 바람에 날린다.
    // 옅은 모래 먼지 + 사르르 소리 + 약한 흔들림. 번쩍임은 없다. 모래가 위로 솟거나 만진 사람 쪽으로 오지 않는다.
    // 이 연출은 환각에 걸린 사람 화면에만 나온다 (다른 사람에게는 보물 자체가 없다).
    private void PlayCrumbleEffects(PhantomObject phantom)
    {
        Vector3 basePoint = phantom.VisualBasePoint;
        Vector3 wind = WindAwayFromToucher(basePoint);
        TrapImpactEffects effects = TrapImpactEffects.Instance;
        if (effects != null)
        {
            // 먼지는 밑동에서 낮게만 (예전처럼 보물 한가운데서 터지면 위로 솟아 보인다)
            effects.PlayDust(basePoint + Vector3.up * 0.1f, sandDustSize, 4);
            if (meltSound != null && meltSoundVolume > 0f)
            {
                effects.PlaySound(meltSound, basePoint, meltSoundVolume);
            }
        }
        phantom.BeginCrumble(wind, sandColor, driftGrainsPerBurst);
        PlaceSandMound(phantom, phantom.CrumbleDuration);
        CameraShake.Shake(basePoint, crumbleShake);
    }

    private void ClearView()
    {
        wobble.Clear();
        for (int i = 0; i < worldTraps.Length; i++)
        {
            SetTrapVisible(i, true);
        }
        HideAll(trapPool);
        HideAll(treasurePool);
        HideAll(fencePool);
        HideSandMounds();
    }

    private void SetTrapVisible(int trapId, bool visible)
    {
        if (trapId < 0 || trapId >= trapRenderers.Length)
        {
            return;
        }
        trapHidden[trapId] = !visible;
        Renderer[] renderers = trapRenderers[trapId];
        for (int i = 0; i < renderers.Length; i++)
        {
            renderers[i].enabled = visible;
        }
    }

    private void InitPool(PhantomObject[] pool)
    {
        if (pool == null)
        {
            return;
        }
        for (int i = 0; i < pool.Length; i++)
        {
            pool[i].Init(this);
            pool[i].Hide();
        }
    }

    private static PhantomObject TakeFreeFromPool(PhantomObject[] pool)
    {
        if (pool == null)
        {
            return null;
        }
        for (int i = 0; i < pool.Length; i++)
        {
            if (!pool[i].IsInUse)
            {
                return pool[i];
            }
        }
        return null;
    }

    private static void HideAll(PhantomObject[] pool)
    {
        if (pool == null)
        {
            return;
        }
        for (int i = 0; i < pool.Length; i++)
        {
            pool[i].Hide();
        }
    }

    // ---------------------------------------------------------------- 디버그 도구 전용

    public Renderer[] DebugGetTrapRenderers(int trapId)
    {
        return trapId >= 0 && trapId < trapRenderers.Length ? trapRenderers[trapId] : null;
    }

    /// <summary>정답 보기를 끌 때: 디버그가 켜 둔 그림을 지금 숨김 상태대로 되돌린다.</summary>
    public void DebugRestoreTrapVisibility()
    {
        for (int i = 0; i < trapRenderers.Length; i++)
        {
            Renderer[] renderers = trapRenderers[i];
            for (int r = 0; r < renderers.Length; r++)
            {
                renderers[r].enabled = !trapHidden[i];
            }
        }
    }

    /// <summary>이 함정이 지금 이 화면에서 숨겨져 있는지 (발동해서 드러났으면 false).</summary>
    public bool DebugIsTrapHidden(int trapId)
    {
        return trapId >= 0 && trapId < trapHidden.Length && trapHidden[trapId];
    }

    public PhantomObject[] DebugTrapPool => trapPool;
    public PhantomObject[] DebugTreasurePool => treasurePool;
}
