// =============================================================================
// CrewLantern.cs
// 역할: 대원이 배낭에 단 랜턴의 불빛. 동굴·던전처럼 어두운 지역에 들어가면 천천히 켜지고, 밖으로 나오면 꺼진다.
//       켤지 말지는 RegionLookSwitcher가 지역 분위기를 바꿀 때 알려 준다 (LanternNeeded).
// 붙이는 곳: 플레이어 아래 "Lantern" 오브젝트 (Point Light가 같이 붙어 있다). 지역 테스트 씬 만들기 도구가 붙인다.
//
// 성능 (CLAUDE.md 1번):
//   - 그림자를 만들지 않는다. 점 조명 그림자는 방향 6개를 따로 그려서 저사양 PC에서 비싸다.
//   - 켜지거나 꺼지는 중(0.6초)에만 Update가 돈다. 다 바뀌면 enabled = false로 매 프레임 비용 0.
//   - 깜빡임(일렁임)은 넣지 않는다. 눈 피로 방지 규칙 (CLAUDE.md 11번).
// =============================================================================
using UnityEngine;

public class CrewLantern : MonoBehaviour
{
    [SerializeField, Tooltip("랜턴 불빛 (Point Light). 비워 두면 같은 오브젝트의 Light를 쓴다")]
    private Light lanternLight;

    [SerializeField, Tooltip("다 켜졌을 때 밝기. 높이면 주변이 넓게 밝아진다")]
    private float litIntensity = 5f; // 2.4는 동굴·던전에서 너무 어두웠다. 점 조명은 거리 제곱에 반비례로 줄어 세기를 올려야 먼 바닥·벽이 읽힌다

    [SerializeField, Tooltip("켜지고 꺼지는 데 걸리는 시간 (초). 갑자기 번쩍이지 않게 천천히")]
    private float fadeSeconds = 0.6f;

    [Header("유령")]
    [SerializeField, Tooltip("유령일 때 몸에 두르는 옅은 빛의 밝기 (어두운 지역에서만). 랜턴은 몸과 함께 땅에 남지만, 유령도 길은 보여야 한다")]
    private float ghostGlowIntensity = 0.9f;

    [SerializeField, Tooltip("유령 빛 색 (옅은 푸른 회색, 눈이 편하게 채도 낮게)")]
    private Color ghostGlowColor = new Color(0.62f, 0.72f, 0.85f);

    private bool isGhost;
    private Color lanternColor; // 원래 랜턴 불빛 색 (유령에서 돌아올 때 되돌린다)

    private float targetIntensity;

    // 빛먹이 무리가 불을 꺼뜨린 동안 true. 지역이 어두워도 불을 켜지 않는다 (LanternRaise가 알려 준다).
    private bool isSnuffed;

    // 연료 배율 (0~1). 연료가 있으면 1. LanternFuel이 SetFuelFactor로 바꾼다.
    private float fuelFactor = 1f;

    // 랜턴을 손에 들었는지 (장비). 기본은 맨손(false)이다: 아이템 창이 생겨서 랜턴도 랜턴 키(기본 R)·가방 창으로 꺼내 드는 장비가 됐다.
    // 넣어 두면 어두운 지역에서도 불빛이 없고, 연료도 줄지 않는다 (기름을 아끼는 선택). 들면 켜진다.
    // (사용자 결정 2026-12-12: "기본은 맨손, 랜턴은 장비하는 식으로")
    private bool isPlayerOn = false;

    /// <summary>랜턴을 손에 들었는지(장비 = 켜짐). 연료는 든 동안에만 준다 (LanternFuel이 읽는다).</summary>
    public bool IsPlayerOn => isPlayerOn;

    /// <summary>연료에 따른 밝기 배율 (0~1). 손에 든 랜턴 모양(LanternRaise)도 같은 배율로 어두워진다.</summary>
    public float FuelFactor => fuelFactor;

    /// <summary>빛먹이 무리가 불을 꺼뜨린 상태인지 (꺼진 동안은 연료도 줄지 않는다).</summary>
    public bool IsSnuffed => isSnuffed;

    // 지금 다가가야 할 밝기: 꺼뜨려졌거나 스위치가 꺼져 있으면 0, 아니면 지역이 정한 밝기 x 연료 배율.
    // 유령이면 랜턴 대신 옅은 빛 (꺼뜨림·스위치·연료와 상관없다. 랜턴은 몸과 함께 땅에 남았다)
    private float EffectiveTarget => isGhost
        ? (targetIntensity > 0f ? ghostGlowIntensity : 0f)
        : ((isSnuffed || !isPlayerOn) ? 0f : targetIntensity * fuelFactor);

    private void Awake()
    {
        if (lanternLight == null)
        {
            lanternLight = GetComponent<Light>();
        }
        if (lanternLight != null)
        {
            lanternColor = lanternLight.color;
        }
        // Awake/OnDestroy에서 등록·해제한다. (OnEnable에서 하면, 다 켜진 뒤 enabled = false로 쉴 때 알림을 못 받는다)
        RegionLookSwitcher.LanternNeedChanged += OnLanternNeedChanged;
    }

    private void OnDestroy()
    {
        RegionLookSwitcher.LanternNeedChanged -= OnLanternNeedChanged;
    }

    private void Start()
    {
        // 처음에는 지금 지역 값으로 바로 맞춘다 (시작부터 동굴이면 켜진 채로)
        targetIntensity = RegionLookSwitcher.LanternNeeded ? litIntensity : 0f;
        SetIntensity(EffectiveTarget);
        enabled = false;
    }

    private void OnLanternNeedChanged(bool needed)
    {
        targetIntensity = needed ? litIntensity : 0f;
        AudioDirector.PlaySfx(SfxNames.LanternToggle, transform.position, 0.6f);
        enabled = true; // 바뀌는 동안만 Update를 돌린다
    }

    private void Update()
    {
        float step = litIntensity / Mathf.Max(0.01f, fadeSeconds) * Time.deltaTime;
        float next = Mathf.MoveTowards(lanternLight.intensity, EffectiveTarget, step);
        SetIntensity(next);
        if (Mathf.Approximately(next, EffectiveTarget))
        {
            enabled = false;
        }
    }

    /// <summary>랜턴 스위치를 켜거나 끈다 (ItemUser의 랜턴 키). 바뀌는 동안만 Update가 돈다.</summary>
    public void SetPlayerOn(bool on)
    {
        if (isPlayerOn == on)
        {
            return;
        }
        isPlayerOn = on;
        AudioDirector.PlaySfx(SfxNames.LanternToggle, transform.position, 0.6f);
        enabled = true;
    }

    /// <summary>
    /// 빛먹이 무리에게 불이 꺼졌을 때(true), 다시 켜질 때(false). 손에 든 랜턴(LanternRaise)이 부른다.
    /// 손 랜턴만 꺼지고 이 지역 불빛이 남아 있으면 "불이 꺼졌다"가 화면에서 안 느껴지기 때문이다.
    /// </summary>
    public void SetSnuffed(bool snuffed)
    {
        isSnuffed = snuffed;
        enabled = true; // 바뀌는 동안만 Update를 돌린다
    }

    /// <summary>
    /// 쓰러져 유령이 되면(true) 랜턴 불빛 대신 옅은 푸른 빛을 두르고, 살아나면(false) 랜턴으로 돌아간다.
    /// 랜턴은 몸과 함께 땅에 남았다는 뜻이다. LanternRaise가 쓰러짐을 보고 부른다.
    /// </summary>
    public void SetGhostGlow(bool ghost)
    {
        if (ghost == isGhost || lanternLight == null)
        {
            return;
        }
        isGhost = ghost;
        lanternLight.color = ghost ? ghostGlowColor : lanternColor;
        enabled = true; // 바뀌는 동안만 Update를 돌린다
    }

    /// <summary>
    /// 연료에 따른 밝기 배율 (0~1). 연료가 떨어지면 LanternFuel이 1보다 작게 해서 불빛이 약해진다.
    /// 지역이 정한 밝기에 곱해진다. 꺼진 불은 0이라 곱해도 0이다.
    /// </summary>
    public void SetFuelFactor(float factor)
    {
        fuelFactor = Mathf.Clamp01(factor);
        if (lanternLight != null)
        {
            // 깜빡이지 않게 천천히 맞춘다. 켜져 있을 때만 Update를 다시 돌린다.
            enabled = true;
        }
    }

    private void SetIntensity(float intensity)
    {
        if (lanternLight == null)
        {
            return;
        }
        lanternLight.intensity = intensity;
        // 밝기가 0이면 조명 자체를 꺼서 조명 계산에서 빠지게 한다
        lanternLight.enabled = intensity > 0f;
    }
}
