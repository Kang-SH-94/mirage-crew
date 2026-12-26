// =============================================================================
// PhantomObject.cs
// 역할: 환각 화면에만 추가로 그려지는 물체 하나 (함정 모양 또는 보물 모양).
//       플레이어가 닿으면 HallucinationView에 알리고, 서버가 "신기루"라고 하면 천천히 사라진다.
// 붙이는 곳: 풀(pool)에 미리 만들어 둔 물체. Trigger Collider와 겉모습 자식(Visual)이 있어야 한다.
//
// 이 스크립트에는 "나는 가짜다"라는 값이 없다. 만졌을 때 무슨 일이 일어날지는 서버가 정한다.
// 겉모습은 진짜 함정·보물과 똑같이 맵 빌더가 같은 함수로 만든다.
//
// 성능: 평소에는 이 컴포넌트를 꺼 둬서(enabled = false) Update가 아예 불리지 않는다.
//       사라지는 연출 중에만 켠다. (꺼진 컴포넌트에도 OnTriggerEnter는 유니티가 불러 준다)
// =============================================================================
using UnityEngine;

[RequireComponent(typeof(Collider))]
public class PhantomObject : MonoBehaviour
{
    [SerializeField, Tooltip("겉모습 자식. 흔들림과 사라짐 연출은 이것만 움직인다 (밟는 범위는 그대로)")]
    private Transform visual;

    [SerializeField, Tooltip("나타날 때 발밑 비탈에 맞춰 기울일지 (땅에 깔리는 가짜 함정 판). 보물은 끈다")]
    private bool alignToGround;

    [SerializeField, Tooltip("야외용 겉모습 묶음 (풀·흙 덮개). 비워 두면 겉모습을 바꾸지 않는다")]
    private GameObject outdoorLook;

    [SerializeField, Tooltip("실내용 겉모습 묶음 (돌판 덮개). 머리 위에 천장이 있는 자리(동굴·던전)에 나타나면 이것을 켠다")]
    private GameObject indoorLook;

    [SerializeField, Tooltip("실내용 돌판. 나타날 때 발밑 바닥의 재질을 그대로 입는다 (던전 벽돌, 동굴 돌 등)")]
    private MeshRenderer indoorFloorSlab;

    [SerializeField, Tooltip("천장이 있는지 위로 찾아보는 거리 (미터). 동굴·던전 천장보다 높게")]
    private float ceilingCheckDistance = 15f;

    [Header("신기루가 걷힐 때 (흐려지고 일렁이며 연기처럼 사라진다)")]
    [SerializeField, Tooltip("사라지는 데 걸리는 시간 (초). 번쩍임 없이 천천히")]
    private float dispelDuration = 1.6f;

    [SerializeField, Tooltip("사라지면서 위로 떠오르는 높이 (미터). 아지랑이가 흩어지는 느낌")]
    private float dispelRise = 0.4f;

    [SerializeField, Tooltip("흐려질 때 물체 색이 섞여 들어가는 안개 색. 옅고 채도 낮게 (저녁 노을 안개)")]
    private Color hazeColor = new Color(0.85f, 0.76f, 0.74f, 1f);

    [SerializeField, Range(0f, 1f), Tooltip("가장 흐릿할 때 안개 색이 섞이는 정도. 1이면 완전히 안개 색")]
    private float hazeBlendMax = 0.9f;

    [SerializeField, Range(0f, 0.15f), Tooltip("일렁임 크기. 0.05 = 폭이 5%쯤 출렁인다. 눈이 편하게 작게, 느리게")]
    private float shimmerAmount = 0.05f;

    [SerializeField, Tooltip("일렁임 빠르기 (1초에 몇 번). 번쩍이지 않게 느리게")]
    private float shimmerFrequency = 3f;

    [SerializeField, Range(0, 8), Tooltip("사라지는 동안 피어오르는 연기 덩이 수 (세 번에 나눠)")]
    private int hazePuffsPerBurst = 2;

    [SerializeField, Tooltip("신기루 함정(가짜 보물)이 위에서부터 모래로 무너져 내리는 시간 (초). 무너지는 모양이 보일 만큼, 너무 길지 않게")]
    private float crumbleDuration = 0.9f;

    [SerializeField, Tooltip("무너지며 마지막에 땅 쪽으로 더 내려앉는 깊이 (미터). 모래 더미 속으로 묻히는 느낌")]
    private float crumbleSink = 0.06f;

    [SerializeField, Tooltip("가짜 함정이 땅으로 녹아드는 시간 (초). 밟는 순간 '어? 없네'가 느껴질 만큼 짧고, 번쩍임 없이")]
    private float meltDuration = 0.7f;

    [SerializeField, Tooltip("녹아들며 가라앉는 깊이 (미터)")]
    private float meltSink = 0.08f;

    public int SightingId { get; private set; }
    public Transform Visual => visual;
    public bool IsInUse => gameObject.activeSelf;

    private HallucinationView owner;
    private Collider touchCollider;
    private Vector3 visualBaseScale;
    private Vector3 visualBasePosition;
    // 걸어서 닿는 것만으로는 반응하지 않고 E로 만져야 하는지 (보물). 몸이 스치기만 해도 골드가 들어오던 문제 (테스트 지적).
    private bool interactOnly;
    // 흐려지는 연출용: 겉모습 메시의 원래 색 (Init에서 한 번 읽어 둔다). 재질은 건드리지 않고 MaterialPropertyBlock으로만 색을 덮어쓴다.
    private Renderer[] hazeRenderers;
    private Color[] hazeBaseColors;
    private int[] hazeColorIds;
    private MaterialPropertyBlock hazeBlock;
    private bool hazeVanish;           // 이번 사라짐이 흐려지는 방식인지
    private int hazePuffsDone;
    private static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");
    private static readonly int LegacyColorId = Shader.PropertyToID("_Color");
    private float dispelElapsed;
    private bool isDispelling;
    // 이번 사라짐의 시간과 위아래 이동. 신기루면 천천히 떠오르고, 신기루 함정이면 빠르게 내려앉는다.
    private float currentDuration;
    private float currentRise;
    // 납작해지며 녹는지 (가짜 함정). 아니면 고르게 줄어든다.
    private bool flattenWhileVanishing;
    // 진짜 보물과 똑같이 땅속으로 가라앉는지 (오래 머문 지역). TreasureFadeLook 모양을 그대로 쓴다.
    private bool sinkLikeTreasure;
    // 위에서부터 무너져 내리는지 (신기루 함정 = 가짜 보물). 밑동은 땅에 붙인 채 높이만 꺼진다.
    private bool crumbleFromTop;
    // 무너지는 동안 모래 알갱이를 몇 번 날렸는지 (0~3). 한 번에 다 날리지 않고 무너지는 동안 나눠 날린다.
    private int driftBurstsDone;
    private Vector3 crumbleWind;
    private Color crumbleSandColor;
    private int crumbleGrainsPerBurst;

    // 겉모습의 크기 정보 (Init에서 한 번 잰다). 무너질 때 밑동을 땅에 붙여 두고, 모래 더미 크기를 정하는 데 쓴다.
    // visualBottomOffset: 겉모습 기준점에서 맨 아래까지의 높이 차 (음수면 기준점보다 아래)
    private float visualBottomOffset;
    /// <summary>겉모습을 위에서 봤을 때 반지름 (미터). 모래 더미 크기에 쓴다.</summary>
    public float FootprintRadius { get; private set; }
    /// <summary>겉모습 높이 (미터).</summary>
    public float VisualHeight { get; private set; }

    public void Init(HallucinationView view)
    {
        owner = view;
        touchCollider = GetComponent<Collider>();
        visualBaseScale = visual.localScale;
        visualBasePosition = visual.localPosition;
        MeasureVisual();
        // 보물(TreasurePickup이 붙은 물체)은 E로 잡을 때만 동작한다. 걸어 지나가기만 해서는 가짜도 진짜도 반응하지 않는다.
        // 진짜 보물도 E로만 줍기 때문에, 몸이 닿아 반응하면 그것만으로 환각임이 드러난다.
        interactOnly = GetComponent<TreasurePickup>() != null;
        CollectHazeRenderers();
        enabled = false;
    }

    // 흐려지는 연출에 쓸 메시와 원래 색을 한 번만 모은다 (게임 중에는 새로 만들지 않는다).
    // 재질이 둘 이상인 메시는 한 색으로 덮으면 무늬가 뭉개지므로 뺀다 (그런 메시는 크기·일렁임만 따른다).
    private void CollectHazeRenderers()
    {
        MeshRenderer[] all = visual.GetComponentsInChildren<MeshRenderer>(true);
        int count = 0;
        Renderer[] renderers = new Renderer[all.Length];
        Color[] colors = new Color[all.Length];
        int[] ids = new int[all.Length];
        for (int i = 0; i < all.Length; i++)
        {
            Material material = all[i].sharedMaterial;
            if (material == null || all[i].sharedMaterials.Length != 1)
            {
                continue;
            }
            int id = material.HasProperty(BaseColorId) ? BaseColorId : (material.HasProperty(LegacyColorId) ? LegacyColorId : -1);
            if (id < 0)
            {
                continue;
            }
            renderers[count] = all[i];
            colors[count] = material.GetColor(id);
            ids[count] = id;
            count++;
        }
        hazeRenderers = new Renderer[count];
        hazeBaseColors = new Color[count];
        hazeColorIds = new int[count];
        System.Array.Copy(renderers, hazeRenderers, count);
        System.Array.Copy(colors, hazeBaseColors, count);
        System.Array.Copy(ids, hazeColorIds, count);
        hazeBlock = new MaterialPropertyBlock();
    }

    // t(0~1)만큼 겉모습 색을 안개 색 쪽으로 섞는다. 0이면 원래 색으로 되돌린다.
    private void ApplyHazeBlend(float t)
    {
        if (hazeRenderers == null)
        {
            return; // 아직 Init 전
        }
        for (int i = 0; i < hazeRenderers.Length; i++)
        {
            if (t <= 0f)
            {
                hazeRenderers[i].SetPropertyBlock(null); // 원래 재질 색으로
                continue;
            }
            hazeBlock.Clear();
            hazeBlock.SetColor(hazeColorIds[i], Color.Lerp(hazeBaseColors[i], hazeColor, t * hazeBlendMax));
            hazeRenderers[i].SetPropertyBlock(hazeBlock);
        }
    }

    /// <summary>
    /// 겉모습 메시들의 크기를 잰다. 꺼진 물체에서도 맞게 나오도록 Renderer.bounds 대신 메시 크기를 직접 옮겨 잰다.
    /// 시작할 때 한 번만 부르므로 GetComponentsInChildren을 써도 괜찮다.
    /// </summary>
    private void MeasureVisual()
    {
        MeshFilter[] filters = visual.GetComponentsInChildren<MeshFilter>(true);
        bool any = false;
        Bounds world = new Bounds(visual.position, Vector3.zero);
        for (int i = 0; i < filters.Length; i++)
        {
            Mesh mesh = filters[i].sharedMesh;
            if (mesh == null)
            {
                continue;
            }
            Bounds local = mesh.bounds;
            Matrix4x4 toWorld = filters[i].transform.localToWorldMatrix;
            // 상자의 꼭짓점 8개를 월드로 옮겨 감싼다
            for (int corner = 0; corner < 8; corner++)
            {
                Vector3 c = local.center + Vector3.Scale(local.extents, new Vector3(
                    (corner & 1) == 0 ? -1f : 1f, (corner & 2) == 0 ? -1f : 1f, (corner & 4) == 0 ? -1f : 1f));
                Vector3 w = toWorld.MultiplyPoint3x4(c);
                if (!any)
                {
                    world = new Bounds(w, Vector3.zero);
                    any = true;
                }
                else
                {
                    world.Encapsulate(w);
                }
            }
        }
        if (!any)
        {
            visualBottomOffset = 0f;
            FootprintRadius = 0.3f;
            VisualHeight = 0.3f;
            return;
        }
        visualBottomOffset = world.min.y - visual.position.y;
        FootprintRadius = Mathf.Max(world.extents.x, world.extents.z);
        VisualHeight = world.size.y;
    }

    private GravityDrop gravityDrop; // 가짜 보물에만 있다 (처음 나타날 때 한 번 찾아 둔다)

    public void Show(int sightingId, Vector3 position, float yawDegrees)
    {
        SightingId = sightingId;
        transform.SetPositionAndRotation(position, Quaternion.Euler(0f, yawDegrees, 0f));
        ChooseLook(position);
        if (alignToGround)
        {
            GroundAlign.Align(transform, 0.5f, 0.012f); // 가짜 함정 판도 진짜처럼 비탈에 맞춰 눕힌다 (튀어나오면 티가 난다)
        }
        else
        {
            // 가짜 보물: 진짜 보물(GravityDrop이 시작할 때 땅으로 내려앉음)과 똑같이 바로 아래 땅에 앉힌다.
            // 자리 높이가 땅과 어긋나 가짜만 떠 있으면 "떠 있는 게 가짜"라는 정답 표시가 된다. 나타날 때 한 번뿐이라 비용은 작다.
            if (gravityDrop == null)
            {
                gravityDrop = GetComponent<GravityDrop>();
            }
            if (gravityDrop != null)
            {
                gravityDrop.SettleNow();
            }
        }
        visual.localScale = visualBaseScale;
        visual.localPosition = visualBasePosition;
        visual.gameObject.SetActive(true); // 지난번에 가라앉아 꺼졌을 수 있다
        ApplyHazeBlend(0f); // 지난번 안개 색이 남아 있으면 지운다
        isDispelling = false;
        sinkLikeTreasure = false;
        touchCollider.enabled = true;
        enabled = false;
        // 자리를 먼저 옮긴 뒤 켠다. 보물의 FloatingSpin이 켜질 때(OnEnable) 이 위치를 기준으로 잡는다.
        gameObject.SetActive(true);
    }

    /// <summary>
    /// 실내(머리 위에 천장)면 돌판 겉모습, 아니면 풀·흙 겉모습을 켠다.
    /// 가짜 함정 풀은 모든 지역이 같이 쓰기 때문에, 던전에서 풀 덮개가 나오면 바로 가짜인 티가 난다 (테스트 지적).
    /// 나타날 때 한 번만 부르므로 Raycast 두 번은 성능에 문제없다.
    /// </summary>
    private void ChooseLook(Vector3 position)
    {
        if (outdoorLook == null || indoorLook == null)
        {
            return;
        }
        bool indoor = Physics.Raycast(position + Vector3.up * 0.3f, Vector3.up, ceilingCheckDistance, ~0, QueryTriggerInteraction.Ignore);
        outdoorLook.SetActive(!indoor);
        indoorLook.SetActive(indoor);
        // 실내면 발밑 바닥과 같은 재질을 입혀서 바닥 타일처럼 보이게 한다.
        if (!indoor || indoorFloorSlab == null)
        {
            return;
        }
        if (Physics.Raycast(position + Vector3.up * 0.5f, Vector3.down, out RaycastHit hit, 1.5f, ~0, QueryTriggerInteraction.Ignore)
            && hit.collider.TryGetComponent(out MeshRenderer floorRenderer))
        {
            indoorFloorSlab.sharedMaterial = floorRenderer.sharedMaterial; // 동굴 바닥 메시는 첫 재질이 바닥 돌이다
        }
    }

    public void Hide()
    {
        ApplyHazeBlend(0f);
        isDispelling = false;
        enabled = false;
        gameObject.SetActive(false);
    }

    /// <summary>
    /// 신기루가 걷힌다: 색이 안개 속으로 흐려지고, 물체가 아지랑이처럼 일렁이며 위로 피어오르다가, 연기가 흩어지듯 사라진다.
    /// 처음엔 크기를 거의 그대로 둔 채 흐려지고 끝에서야 가늘어진다 (줄어들어 사라지면 환각이 아니라 장난감처럼 보인다는 지적).
    /// 번쩍임 없이 천천히. 모든 가짜(함정·보물·울타리)가 같은 모습으로 사라져서 사라지는 모양만으로 종류를 알 수 없다.
    /// </summary>
    public void BeginDispel()
    {
        AudioDirector.PlaySfx(SfxNames.PhantomVanish, transform.position, 0.8f);
        StartVanish(dispelDuration, dispelRise);
        hazeVanish = true;
        hazePuffsDone = 0;
    }

    /// <summary>
    /// 땅으로 녹아들며 사라진다 (가짜 함정을 밟았을 때). 높이가 먼저 납작해지고 폭은 조금만 줄어,
    /// 아지랑이가 땅에 스며들듯 보인다. 모래 먼지는 HallucinationView가 같이 낸다.
    /// </summary>
    public void BeginMelt()
    {
        StartVanish(meltDuration, -meltSink);
        flattenWhileVanishing = true;
    }

    /// <summary>
    /// 위에서부터 모래로 무너져 내리며 사라진다 (가짜 보물 = 신기루 함정).
    /// 꼭대기가 먼저 꺼지고, 옆으로 조금 퍼졌다가 낮은 모래 더미 속으로 묻힌다 (더미는 HallucinationView가 만든다).
    /// wind: 모래 알갱이가 날아갈 땅과 나란한 방향 (만진 사람 반대쪽). 만진 사람 쪽으로 빨려 오지 않게 한다.
    /// </summary>
    public void BeginCrumble(Vector3 wind, Color sandColor, int grainsPerBurst)
    {
        AudioDirector.PlaySfx(SfxNames.PhantomCrumble, transform.position, 0.9f);
        StartVanish(crumbleDuration, -crumbleSink);
        crumbleFromTop = true;
        driftBurstsDone = 0;
        crumbleWind = wind;
        crumbleSandColor = sandColor;
        crumbleGrainsPerBurst = grainsPerBurst;
    }

    /// <summary>무너지는 데 걸리는 시간 (초). 모래 더미가 이 시간에 맞춰 자란다.</summary>
    public float CrumbleDuration => crumbleDuration;

    /// <summary>모래 더미를 놓을 밑동 위치 (겉모습 맨 아래 높이).</summary>
    public Vector3 VisualBasePoint
    {
        get
        {
            Vector3 p = visual.position;
            p.y += visualBottomOffset;
            return p;
        }
    }

    /// <summary>
    /// 오래 머문 지역에서 가짜 보물도 진짜 보물과 "똑같이" 땅속으로 가라앉는다.
    /// 진짜만 가라앉으면 "끝까지 남은 보물 = 가짜"라는 판별법이 생겨서 같이 가라앉게 한다 (CLAUDE.md 0번).
    /// </summary>
    public void BeginSinkLikeTreasure()
    {
        TreasureFadeLook.PlayStartEffects(transform.position);
        StartVanish(TreasureFadeLook.Duration, 0f);
        sinkLikeTreasure = true;
    }

    private void StartVanish(float duration, float rise)
    {
        sinkLikeTreasure = false;
        hazeVanish = false;
        currentDuration = Mathf.Max(0.05f, duration);
        currentRise = rise;
        flattenWhileVanishing = false;
        crumbleFromTop = false;
        isDispelling = true;
        dispelElapsed = 0f;
        touchCollider.enabled = false; // 사라지는 중에 다시 닿아도 신호를 보내지 않게
        enabled = true;                // 이때만 Update를 돌린다
    }

    private void OnTriggerEnter(Collider other)
    {
        if (isDispelling || interactOnly)
        {
            return; // 보물은 E로 잡을 때만 반응한다 (TreasurePickup이 알린다)
        }
        // 플레이어(이 컴퓨터의 캐릭터)가 닿았을 때만 알린다. out _ = 꺼낸 값은 쓰지 않는다는 뜻.
        if (!other.TryGetComponent(out PlayerMovement movement))
        {
            return;
        }
        owner.ReportTouch(this, movement);
    }

    private void Update()
    {
        dispelElapsed += Time.deltaTime;
        float t = Mathf.Clamp01(dispelElapsed / currentDuration);
        // SmoothStep: 처음과 끝이 부드러운 0→1 곡선. 툭 끊기지 않고 스르르 줄어든다.
        if (sinkLikeTreasure)
        {
            TreasureFadeLook.Apply(visual, visualBasePosition, visualBaseScale, t);
            if (t >= 1f)
            {
                // 진짜 보물처럼 보물만 사라지고 곁의 물건(Setting: 쓰러진 항아리 등)은 남긴다.
                // 물체 전체는 지역이 바뀔 때 화면 정리(ClearView)에서 숨긴다.
                visual.gameObject.SetActive(false);
                isDispelling = false;
                enabled = false;
            }
            return;
        }
        if (crumbleFromTop)
        {
            UpdateCrumble(t);
            return;
        }
        float eased = Mathf.SmoothStep(0f, 1f, t);
        if (hazeVanish)
        {
            UpdateHaze(t, eased);
            return;
        }
        if (flattenWhileVanishing)
        {
            // 높이는 끝까지 0으로, 폭은 30%만 줄인다 (땅에 녹아드는 모양)
            float width = 1f - 0.3f * eased;
            visual.localScale = new Vector3(visualBaseScale.x * width, visualBaseScale.y * (1f - eased), visualBaseScale.z * width);
        }
        else
        {
            visual.localScale = visualBaseScale * (1f - eased);
        }
        visual.localPosition = visualBasePosition + Vector3.up * (currentRise * eased);

        if (t >= 1f)
        {
            Hide();
        }
    }

    // 연기 덩이를 피우는 시점 (진행 0~1). 시작·중간·끝에 나눠 "계속 피어오르며 흩어진다"가 보이게 한다.
    private static readonly float[] HazePuffTimes = { 0.05f, 0.4f, 0.7f };

    /// <summary>
    /// 흐려지며 일렁이다 사라지는 모양. t: 0~1 진행.
    ///  - 색: 안개 색 쪽으로 서서히 섞인다 (모양은 그대로, 색만 흐려진다).
    ///  - 일렁임: 폭이 느리게 출렁이고 위아래로 살짝 늘어난다 (아지랑이). 진행 중간에 가장 크고 처음·끝은 0이라 번쩍이지 않는다.
    ///  - 끝: 마지막 30%에서만 가늘어지며 사라진다.
    /// </summary>
    private void UpdateHaze(float t, float eased)
    {
        ApplyHazeBlend(eased);

        float envelope = Mathf.Sin(Mathf.PI * t); // 중간에 가장 센 일렁임, 시작·끝은 0
        float wave = Mathf.Sin(dispelElapsed * shimmerFrequency * Mathf.PI * 2f);
        float width = 1f + wave * shimmerAmount * envelope;
        float height = 1f + 0.1f * eased - wave * shimmerAmount * 0.5f * envelope; // 위로 늘어나며 피어오르는 느낌
        float vanish = 1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.7f, 1f, t)); // 끝에서만 가늘어짐
        visual.localScale = new Vector3(visualBaseScale.x * width * vanish, visualBaseScale.y * height * vanish, visualBaseScale.z * width * vanish);
        // 옆으로도 살짝 일렁이며 위로 떠오른다
        Vector3 sway = new Vector3(wave * 0.03f * envelope, 0f, 0f);
        visual.localPosition = visualBasePosition + sway + Vector3.up * (currentRise * eased);

        while (hazePuffsDone < HazePuffTimes.Length && t >= HazePuffTimes[hazePuffsDone])
        {
            hazePuffsDone++;
            TrapImpactEffects effects = TrapImpactEffects.Instance;
            if (effects != null && hazePuffsPerBurst > 0)
            {
                Vector3 center = VisualBasePoint + Vector3.up * (VisualHeight * 0.5f);
                effects.PlayHaze(center, Mathf.Max(0.5f, FootprintRadius * 1.4f), hazePuffsPerBurst, hazeColor);
            }
        }

        if (t >= 1f)
        {
            Hide();
        }
    }

    // 알갱이를 날리는 시점 (무너지는 진행 0~1). 처음·중간·끝에 나눠 날려서 "흘러내리며 날린다"가 보인다.
    private static readonly float[] DriftBurstTimes = { 0.15f, 0.45f, 0.75f };

    /// <summary>
    /// 위에서부터 무너지는 모양. t: 0~1 진행.
    /// 높이는 끝까지 7%로 꺼지고, 폭은 무너지며 잠깐 15% 퍼졌다가(모래가 옆으로 흘러내림) 끝에 줄어 더미 속에 묻힌다.
    /// 밑동 높이는 그대로 둬서 위에서부터 꺼지는 것처럼 보인다 (가운데로 줄어들면 공중에 떠 보인다).
    /// </summary>
    private void UpdateCrumble(float t)
    {
        float heightFactor = 1f - 0.93f * Mathf.SmoothStep(0f, 1f, t);
        float spread = 0.15f * Mathf.Sin(Mathf.PI * Mathf.Min(1f, t * 1.2f));
        float shrink = 0.35f * Mathf.SmoothStep(0.6f, 1f, t);
        float width = 1f + spread - shrink;
        visual.localScale = new Vector3(visualBaseScale.x * width, visualBaseScale.y * heightFactor, visualBaseScale.z * width);
        // 밑동을 땅에 붙여 두는 보정 + 끝에 조금 더 내려앉기 (currentRise는 음수)
        float keepBottom = visualBottomOffset * (1f - heightFactor);
        visual.localPosition = visualBasePosition + Vector3.up * (keepBottom + currentRise * Mathf.SmoothStep(0.5f, 1f, t));

        while (driftBurstsDone < DriftBurstTimes.Length && t >= DriftBurstTimes[driftBurstsDone])
        {
            driftBurstsDone++;
            TrapImpactEffects effects = TrapImpactEffects.Instance;
            if (effects != null)
            {
                effects.PlaySandDrift(VisualBasePoint, FootprintRadius * 0.8f, crumbleWind, crumbleSandColor, crumbleGrainsPerBurst);
            }
        }

        if (t >= 1f)
        {
            Hide();
        }
    }
}
