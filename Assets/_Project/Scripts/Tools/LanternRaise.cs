// =============================================================================
// LanternRaise.cs
// 역할: 손에 든 랜턴. 오른쪽 마우스 버튼(게임패드 왼쪽 트리거)을 누르고 있는 동안 랜턴을 머리 위로 들어 올린다.
//       들어 올리면 불빛이 넓어진다 (벽화가 잘 보인다). 대신 걸음이 느려지고, 빛먹이 무리가 더 멀리서 알아챈다.
//       빛먹이 무리가 닿으면 나방들이 유리에 달라붙어(LanternSmotherView) 불꽃을 덮고, 불이 잠깐 꺼진다 (몇 초 뒤 저절로 다시 켜진다).
// 붙이는 곳: 플레이어 오브젝트 (몬스터 시스템 만들기 도구가 붙인다). 랜턴 모양은 카메라 자식 "HeldLantern".
//
// 1인칭 랜턴 모양 (테스트 지적 2026-12-12 "1인칭 랜턴이 이상하다"를 고친 방식):
//   - 랜턴은 장비다 (2026-12-12 사용자 결정): 기본은 맨손이고, 랜턴 키(기본 R)나 가방 창에서 꺼내 들면 아래에서 올라온다.
//     넣으면 화면 아래로 내려가 사라지고 불빛도 꺼진다. 손에 든 동안에만 오른쪽 클릭으로 들어 올릴 수 있다.
//   - 랜턴은 늘 왼손에 하나만 든다. 밝은 곳·어두운 곳 모두 같은 모양 (예전에는 지역에 따라 오른쪽/왼쪽, 모양도 두 가지였다).
//   - 랜턴 몸통이 화면 안에 다 보이는 높이에 든다 (예전에는 화면 아래에 잘려 고리와 주먹만 보였다).
//   - 쥔 손은 어깨 → 손 방향으로 매 프레임 돌린다. 소매가 늘 어깨 쪽(화면 밖)으로 이어진다.
//   - 랜턴 몸통은 손잡이에 매달려 늘 땅 쪽으로 늘어지고 살짝 흔들린다 (HeldLanternSwing).
//   - 두 손을 쓰는 동작(상자 열기, 사다리 등) 동안은 화면 아래로 내린다. 왼손이 둘로 보이지 않게.
//
// 멀티: "들어 올렸는지"는 숨길 정보가 아니라서 내 통로(MonsterNetworkChannel)가 모두에게 알린다.
//       방장 PC의 빛먹이 두뇌가 그 값을 보고 물러날지 정한다. 이 스크립트는 판단하지 않는다.
// 성능: 키 입력은 미리 만든 InputAction 하나를 읽는다. 매 프레임 할당 없음. 그림자 없는 점 조명 하나.
// 눈 보호 (CLAUDE.md 11번): 불빛 세기는 천천히 바뀌고, 깜빡임·일렁임은 넣지 않는다.
// 쓰러지면: 랜턴은 몸과 함께 땅에 남는다. 그래서 화면 앞 랜턴(쥔 손 포함)과 불빛을 끈다.
//   테스트 지적 (2026-12-12): "유령도 왜 랜턴을 들고 있어?" 유령은 지역 불빛 대신 옅은 푸른 빛을 두른다 (CrewLantern.SetGhostGlow).
// =============================================================================
using System;
using UnityEngine;
using UnityEngine.InputSystem;

public class LanternRaise : MonoBehaviour
{
    [Header("연결 (만들기 도구가 채움)")]
    [SerializeField, Tooltip("화면 아래에 보이는 랜턴 모양 (카메라 자식)")]
    private Transform heldLantern;

    [SerializeField, Tooltip("랜턴 불빛 (Point Light, 그림자 없음)")]
    private Light lanternLight;

    [SerializeField, Tooltip("불꽃 모양 (불이 꺼지면 숨긴다)")]
    private Renderer flameRenderer;

    [SerializeField, Tooltip("동굴·던전에서 켜지는 지역 랜턴 불빛 (있으면). 불이 꺼질 때 같이 끈다")]
    private CrewLantern regionLantern;

    [SerializeField, Tooltip("1인칭 손 (있으면). 어두운 지역에서는 왼손에 든 랜턴이 보이므로, 이 랜턴 모양은 숨기고 왼손을 들어 올린다")]
    private FirstPersonHands hands;

    [SerializeField, Tooltip("느려지게 할 이동 스크립트")]
    private PlayerMovement movement;

    [SerializeField, Tooltip("두 손 동작 중인지 알려 주는 스크립트. 두 손 동작 중에는 랜턴이 허리띠에 걸려 빛이 약해진다")]
    private TwoHandState twoHand;

    [SerializeField, Range(0.1f, 1f), Tooltip("허리띠에 걸렸을 때 불빛 세기 배율 (낮게 걸려 바닥만 은은하게 비춘다). 번쩍이지 않게 천천히 바뀐다")]
    private float beltLightFactor = 0.35f;

    [SerializeField, Tooltip("쓰러졌을 때 들기를 막으려고 읽는 체력")]
    private PlayerHealth health;

    [SerializeField, Tooltip("랜턴 손잡이를 쥔 손 (HeldLantern의 자식). 어깨 쪽을 보게 매 프레임 돌린다")]
    private Transform gripHand;

    [SerializeField, Tooltip("유리 (불이 켜지면 따뜻하게 비치는 머티리얼, 꺼지면 어두운 머티리얼로 바꾼다)")]
    private Renderer glassRenderer;

    [SerializeField, Tooltip("불 켜진 유리 머티리얼")]
    private Material litGlass;

    [SerializeField, Tooltip("불 꺼진 유리 머티리얼")]
    private Material unlitGlass;

    [Header("자세 (카메라 기준, 미터. x 오른쪽, y 위, z 앞)")]
    [SerializeField, Tooltip("평소 랜턴 손잡이 자리: 화면 왼쪽 아래. 랜턴 몸통까지 화면 안에 보이는 높이")]
    private Vector3 loweredOffset = new Vector3(-0.2f, -0.26f, 0.62f);

    [SerializeField, Tooltip("들어 올린 랜턴 손잡이 자리 (머리 위 앞)")]
    private Vector3 raisedOffset = new Vector3(-0.1f, 0.13f, 0.6f);

    [SerializeField, Tooltip("왼손이 다른 일을 할 때 랜턴을 내려 두는 자리 (화면 아래 밖)")]
    private Vector3 stowedOffset = new Vector3(-0.26f, -0.75f, 0.3f);

    [SerializeField, Tooltip("팔이 시작하는 곳(왼쪽 어깨 바깥). 쥔 손이 여기 → 손 방향을 보게 해서 소매가 화면 왼쪽 아래 밖으로 빠진다. FirstPersonHands보다 바깥이라 팔이 랜턴을 가리지 않는다")]
    private Vector3 shoulderPosition = new Vector3(-0.45f, -0.45f, -0.05f);

    [SerializeField, Tooltip("HeldLantern 기준 손잡이 꼭대기 (손이 쥐는 곳)")]
    private Vector3 handleTop = new Vector3(0f, 0.155f, 0f);

    [SerializeField, Tooltip("쥔 손 기준점(손바닥 가운데)이 손잡이에서 떨어진 거리 (손 기준: y 위, z 손끝). 손가락이 손잡이를 감싸게")]
    private Vector3 palmFromHandle = new Vector3(0f, 0.012f, -0.02f);

    [SerializeField, Tooltip("올리고 내리는 빠르기")]
    private float raiseSharpness = 10f;

    [Header("불빛")]
    [SerializeField, Tooltip("평소 불빛 세기")]
    private float baseIntensity = 3.6f; // 1.6은 동굴에서 3m 밖 바닥이 안 보였다 (2026-12-13 테스트: "랜턴불을 켜도 너무 어두워")

    [SerializeField, Tooltip("평소 불빛이 닿는 거리 (미터)")]
    private float baseRange = 11f;

    [SerializeField, Tooltip("들어 올렸을 때 불빛 세기")]
    private float raisedIntensity = 5.5f;

    [SerializeField, Tooltip("들어 올렸을 때 불빛이 닿는 거리 (미터)")]
    private float raisedRange = 16f;

    [SerializeField, Range(0.3f, 1f), Tooltip("들어 올린 동안 걷는 속도 배율. 0.65 = 65%")]
    private float raisedSpeedMultiplier = 0.65f;

    [Header("빛먹이 무리가 덮을 때")]
    [SerializeField, Tooltip("켜면: 빛먹이가 불을 먹으면 사람이 다시 켜기 전까지 꺼진 채로 있는다 (랜턴 키). 끄면 서버가 정한 시간만큼 꺼졌다가 저절로 켜진다")]
    private bool needsRelight = true;

    [SerializeField, Tooltip("나방이 유리에 달라붙는 동안 불이 버티는 시간 (초). 이 뒤에 꺼진다. 꺼진 이유(덮음)가 눈에 보이게")]
    private float smotherSeconds = 0.9f;

    /// <summary>들어 올렸는지 바뀔 때 (true = 들어 올림). 내 통로가 듣고 다른 사람에게 알린다.</summary>
    public event Action<bool> RaisedChanged;

    /// <summary>불이 꺼지거나(false) 다시 켜질 때(true). 안내 글자가 듣는다.</summary>
    public event Action<bool> LitChanged;

    /// <summary>빛먹이 무리가 랜턴을 덮기 시작했다 (덮는 시간 초, 꺼져 있는 시간 초). LanternSmotherView가 나방을 붙인다.</summary>
    public event Action<float, float> SmotherStarted;

    public Transform HeldLanternModel => heldLantern;
    public Renderer GlassRenderer => glassRenderer;
    public bool IsViewModelHidden => viewModelHidden;

    public bool IsRaised { get; private set; }
    // 덮이는 중(snuffFrom 전)에는 아직 켜져 있다. 나방이 다 덮은 뒤에 꺼진다.
    public bool IsLit => Time.time < snuffFrom || Time.time >= snuffedUntil;

    private InputAction raiseAction;
    private Renderer[] viewModelRenderers;   // 랜턴 모양 + 쥔 손 (개발용 3인칭 보기에서 숨긴다)
    private bool viewModelHidden;       // 지금 실제로 숨겼는지
    private bool hiddenByDebugView;     // 개발용 3인칭 보기(F1)가 숨기라고 했는지
    private bool hiddenByDeath;         // 쓰러져서(유령) 숨겼는지
    private float raise01;          // 0 = 내림, 1 = 다 올림 (모양이 부드럽게 따라간다)
    private float stow01;           // 0 = 들고 있음, 1 = 화면 아래로 내려 둠 (왼손이 바쁠 때)
    private bool hiddenByStow;      // 다 내려 두어서 그리지 않는지
    private float snuffedUntil;
    private float snuffFrom;
    private bool wasLit = true;
    private bool wasShownLit = true;

    // 랜턴을 손에 들었는지 (장비, 랜턴 키). 기본은 맨손이라 랜턴 모양도 손도 화면에 없다.
    // 넣어 두면 화면 아래로 내려가 사라지고, 들면 아래에서 올라온다 (왼손이 바쁠 때 내려 두는 것과 같은 움직임).
    public bool IsEquipped => regionLantern == null || regionLantern.IsPlayerOn;

    /// <summary>랜턴을 손에 들거나(true) 넣을 때(false). 내 통로(MonsterNetworkChannel)가 듣고 다른 사람에게 알린다.</summary>
    public event Action<bool> EquippedChanged;
    private bool lastEquipped;

    // 불꽃이 보여야 하는지: 빛먹이에게 꺼지지 않았고, 랜턴을 손에 들었다
    private bool ShowsFlame => IsLit && IsEquipped && !IsOutOfFuel;

    /// <summary>손에 든 랜턴에 불꽃이 있는지 (들었고, 덮여 꺼지지 않았고, 연료가 있다). 빛먹이 무리가 노리는 불빛, 화로에 옮겨 붙일 불.</summary>
    public bool HasFlame => ShowsFlame;

    // 연료가 거의 없으면(불씨만) 불꽃 모양을 끄고 유리를 어둡게 한다. 불빛은 아주 약하게 남는다 (FuelFactor).
    private const float EmberFuelFactor = 0.2f;
    private bool IsOutOfFuel => regionLantern != null && regionLantern.FuelFactor < EmberFuelFactor;
    private float FuelFactor => regionLantern != null ? regionLantern.FuelFactor : 1f;

    private void Awake()
    {
        // 프로젝트 입력 설정에 "랜턴 들기"가 없어서 여기서 만든다. 키 바꾸기 기능에 넣는 일은 LATER.md에 적었다.
        raiseAction = new InputAction("LanternRaise", InputActionType.Button);
        raiseAction.AddBinding("<Mouse>/rightButton");
        raiseAction.AddBinding("<Gamepad>/leftTrigger");
    }

    private void OnEnable()
    {
        raiseAction.Enable();
    }

    private void OnDisable()
    {
        raiseAction.Disable();
        SetRaised(false);
    }

    /// <summary>
    /// 화면 앞 랜턴 모양(쥔 손 포함)을 숨기거나 다시 보인다. 개발용 3인칭 보기(F1)가 부른다.
    /// 오브젝트를 끄지 않고 그림만 끈다: 불빛(Point Light)은 그대로 비춰서 3인칭에서도 밝기가 같게 보인다.
    /// </summary>
    public void SetViewModelHidden(bool hidden)
    {
        hiddenByDebugView = hidden;
        ApplyViewModelVisibility();
    }

    // F1 보기 또는 쓰러짐 중 하나라도 숨기라고 하면 숨긴다.
    private void ApplyViewModelVisibility()
    {
        bool hidden = hiddenByDebugView || hiddenByDeath || hiddenByStow;
        if (heldLantern == null || hidden == viewModelHidden)
        {
            return;
        }
        viewModelHidden = hidden;
        if (viewModelRenderers == null)
        {
            viewModelRenderers = heldLantern.GetComponentsInChildren<Renderer>(true);
        }
        for (int i = 0; i < viewModelRenderers.Length; i++)
        {
            Renderer part = viewModelRenderers[i];
            // 불꽃은 불이 꺼졌을 때 따로 숨기므로, 다시 보일 때는 지금 불 상태를 따른다
            part.enabled = !hidden && (part != flameRenderer || ShowsFlame);
        }
    }

    private void Start()
    {
        // 나방이 유리를 덮는 모습. 씬 만들기 도구를 바꾸지 않아도 되게 여기서 붙인다 (시작할 때 한 번).
        gameObject.AddComponent<LanternSmotherView>().Bind(this);

        // 랜턴은 이 스크립트가 왼손과 함께 보여 준다. 1인칭 손은 랜턴을 따로 들지 않는다 (랜턴이 두 개로 보이지 않게).
        if (hands != null)
        {
            hands.SetLanternShownElsewhere(true);
        }
        if (glassRenderer != null && litGlass != null)
        {
            glassRenderer.sharedMaterial = litGlass;
        }
        // 처음부터 맨손이면 내려 둔 채로 시작한다 (시작하자마자 랜턴이 내려가는 움직임이 보이지 않게)
        lastEquipped = IsEquipped;
        if (!lastEquipped)
        {
            stow01 = 1f;
        }
    }

    private void OnDestroy()
    {
        raiseAction.Dispose(); // 코드로 만든 입력은 직접 정리해야 한다
    }

    private void Update()
    {
        // 쓰러졌는지 바뀌면 화면 앞 랜턴과 지역 불빛을 바꾼다 (바뀐 프레임에만 일한다)
        bool dead = health != null && health.IsDead;
        if (dead != hiddenByDeath)
        {
            hiddenByDeath = dead;
            ApplyViewModelVisibility();
            if (regionLantern != null)
            {
                regionLantern.SetGhostGlow(dead);
            }
        }

        // 메뉴가 열려 있거나, 쓰러졌거나, 마우스가 잠기지 않았거나(창 밖 클릭), 불이 꺼졌으면 들 수 없다.
        bool leftBusy = (hands != null && hands.LeftHandBusy) || (twoHand != null && twoHand.IsTwoHanded);
        bool equipped = IsEquipped;
        if (equipped != lastEquipped)
        {
            lastEquipped = equipped;
            EquippedChanged?.Invoke(equipped); // ?. = 듣는 곳이 없으면(혼자 하기) 부르지 않는다
        }
        bool canRaise = !GameplayInputGate.IsMenuOpen
                        && equipped
                        && !leftBusy
                        && (health == null || !health.IsDead)
                        && Cursor.lockState == CursorLockMode.Locked
                        && IsLit;
        SetRaised(canRaise && raiseAction.IsPressed());

        float blend = 1f - Mathf.Exp(-raiseSharpness * Time.deltaTime);
        raise01 = Mathf.Lerp(raise01, IsRaised ? 1f : 0f, blend);
        // 왼손이 바쁘거나(두 손 동작·사다리) 랜턴을 넣어 두었으면(맨손) 화면 아래로 내려 둔다. 다 내려가면 그리지 않는다.
        stow01 = Mathf.Lerp(stow01, (leftBusy || !equipped) ? 1f : 0f, blend);
        bool stowed = stow01 > 0.97f;
        if (stowed != hiddenByStow)
        {
            hiddenByStow = stowed;
            ApplyViewModelVisibility();
        }
        if (heldLantern != null)
        {
            Vector3 held = Vector3.Lerp(loweredOffset, raisedOffset, raise01);
            heldLantern.localPosition = Vector3.Lerp(held, stowedOffset, Mathf.SmoothStep(0f, 1f, stow01));
            PlaceGripHand();
        }

        bool lit = IsLit;
        if (lit != wasLit)
        {
            wasLit = lit;
            if (regionLantern != null)
            {
                regionLantern.SetSnuffed(!lit);
            }
            LitChanged?.Invoke(lit);
        }
        // 화면 앞 랜턴이 "불 켜진 모양"인지: 빛먹이에게 안 꺼졌고, 스위치(랜턴 키, CrewLantern)도 켜져 있을 때
        bool shownLit = ShowsFlame;
        if (shownLit != wasShownLit)
        {
            wasShownLit = shownLit;
            if (flameRenderer != null)
            {
                flameRenderer.enabled = shownLit && !viewModelHidden;
            }
            if (glassRenderer != null && litGlass != null && unlitGlass != null)
            {
                // 불이 꺼지면 유리도 어둡게 (sharedMaterial 바꾸기라 새 메모리를 만들지 않는다)
                glassRenderer.sharedMaterial = shownLit ? litGlass : unlitGlass;
            }
        }
        if (lanternLight != null)
        {
            // 연료 배율을 곱한다 (예전에는 빠져 있어서 연료 0에도 손 랜턴이 그대로 밝았다). 불씨만 남아도 약한 빛은 남는다.
            bool glowing = IsLit && IsEquipped && !hiddenByDeath;
            float targetIntensity = LanternFuelState.HeldLightIntensity(baseIntensity, raisedIntensity, raise01, glowing, FuelFactor);
            if (twoHand != null && twoHand.IsTwoHanded)
            {
                targetIntensity *= beltLightFactor; // 두 손 동작 중: 허리띠에 걸려 낮게 비춘다
            }
            // 세기는 천천히 바뀐다 (번쩍 켜지거나 꺼지지 않게)
            lanternLight.intensity = Mathf.MoveTowards(lanternLight.intensity, targetIntensity, 6f * Time.deltaTime);
            lanternLight.range = Mathf.Lerp(baseRange, raisedRange, raise01);
            lanternLight.enabled = lanternLight.intensity > 0.01f;
        }
    }

    // 쥔 손을 손잡이 꼭대기에 두고, 어깨 → 손 방향을 보게 돌린다 (FirstPersonHands.PlaceHand와 같은 방식).
    // HeldLantern은 카메라 기준으로 돌지 않으므로 HeldLantern 안의 방향 = 카메라 기준 방향이다.
    private void PlaceGripHand()
    {
        if (gripHand == null)
        {
            return;
        }
        Vector3 handleInCamera = heldLantern.localPosition + handleTop;
        Vector3 forward = handleInCamera - shoulderPosition;
        if (forward.sqrMagnitude < 0.0001f)
        {
            return;
        }
        // 왼손이라 손등을 바깥(왼쪽)·위로 살짝 비튼다 (+12도)
        Quaternion rotation = Quaternion.LookRotation(forward, Vector3.up) * Quaternion.Euler(0f, 0f, 12f);
        gripHand.localRotation = rotation;
        gripHand.localPosition = handleTop + rotation * palmFromHandle;
    }

    private void SetRaised(bool raised)
    {
        if (raised == IsRaised)
        {
            return;
        }
        IsRaised = raised;
        if (movement != null)
        {
            movement.SetToolSpeedMultiplier(raised ? raisedSpeedMultiplier : 1f);
        }
        RaisedChanged?.Invoke(raised);
    }

    /// <summary>
    /// 빛먹이 무리가 덮어 불이 seconds초 동안 꺼진다. 서버가 정해서 보내 준 결과를 보여 주기만 한다.
    /// 바로 끄지 않고 smotherSeconds 동안 나방이 유리에 달라붙는 모습을 보인 뒤 끈다 (왜 꺼졌는지 보이게).
    /// </summary>
    public void Snuff(float seconds)
    {
        if (needsRelight)
        {
            seconds = DarkUntilRelitSeconds; // 직접 다시 켜야 한다 (Relight)
        }
        if (IsLit)
        {
            snuffFrom = Time.time + smotherSeconds;
            snuffedUntil = snuffFrom + seconds;
            SmotherStarted?.Invoke(smotherSeconds, seconds);
        }
        else
        {
            snuffedUntil = Mathf.Max(snuffedUntil, Time.time + seconds); // 이미 꺼져 있으면 꺼진 시간만 늘린다
        }
    }

    // 사람이 켜 줄 때까지 꺼져 있는 것으로 보는 아주 긴 시간 (초)
    private const float DarkUntilRelitSeconds = 3600f;

    /// <summary>빛먹이에게 불을 먹혀 꺼져 있는지 (덮이는 중이 아니라 이미 꺼진 상태). 연료·장착과는 상관없다.</summary>
    public bool IsDarkFromSwarm => !IsLit;

    /// <summary>
    /// 빛먹이가 먹어 꺼진 불을 다시 켠다 (랜턴 키). 켰으면 true.
    /// 불은 클라이언트 화면 쪽 상태라 방장에게 따로 알릴 일이 없다 (방장은 랜턴을 든 것으로 보고, 먹은 무리는 빛나며 쉬는 중이다).
    /// </summary>
    public bool Relight()
    {
        if (IsLit)
        {
            return false;
        }
        snuffedUntil = Time.time;
        return true;
    }
}
