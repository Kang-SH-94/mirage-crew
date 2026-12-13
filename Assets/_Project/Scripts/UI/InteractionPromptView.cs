// =============================================================================
// InteractionPromptView.cs
// 역할: 화면 아래 가운데에 "[E] 줍기" 같은 안내(E는 옵션에서 바꾼 키 이름)와, 길게 누르는 행동의 진행 막대를 보여 준다.
// 붙이는 곳: HUD 캔버스 오브젝트. 플레이어의 PlayerInteractor와 글자, 막대 이미지를 연결한다 (맵 빌더가 만든다).
//
// 성능: 안내 글자는 고른 물체나 안내 종류가 바뀔 때만 새로 넣는다. 막대는 가로 크기 숫자만 바꿔서 가볍다.
// 눈 피로: 막대는 차분한 색이고 깜빡이지 않는다.
//
// 키 그림 안내 (2026-12-13 테스트 지적: "조작에 대해서도 너무 텍스트 기반이야"):
//   글 한 줄 대신 키 모양 그림 + 짧은 동작 글 칸(KeyPromptChip)으로 보여 준다. 번역표 글의 대괄호 부분이 키 그림이 되고
//   (PromptTextParts), 길게 누르는 행동은 키 둘레 고리가 누르는 동안 찬다. 보물을 들었을 때는 세 칸
//   ([E] 가방에 넣기 / 마우스 던지기 / [Q] 내려놓기), 돌을 가지고 있으면 다른 안내가 없을 때 "마우스 던지기·길게 멀리" 칸을 띄운다.
//   기능 스위치 useKeyIcons를 끄면 예전 글 한 줄로 돌아간다.
// =============================================================================
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

public class InteractionPromptView : MonoBehaviour
{
    [SerializeField, Tooltip("안내를 띄울 플레이어")]
    private PlayerInteractor interactor;

    [SerializeField, Tooltip("안내 글자")]
    private Text promptText;

    [SerializeField, Tooltip("진행 막대 바탕 (보일 때만 켠다)")]
    private GameObject progressRoot;

    [SerializeField, Tooltip("진행 막대 채우기. 왼쪽이 기준점(Pivot x = 0)이라 가로 크기(Scale X)를 0→1로 늘리면 채워진다")]
    private RectTransform progressFill;

    [Header("키 그림 안내")]
    [SerializeField, Tooltip("켜면 글 한 줄 대신 키 그림 칸으로 보여 준다 (기능 스위치). 칸이 연결되지 않았으면 글 한 줄")]
    private bool useKeyIcons = true;

    [SerializeField, Tooltip("키 그림 칸들 (최대 3칸, 왼쪽부터)")]
    private KeyPromptChip[] chips = new KeyPromptChip[0];

    [SerializeField, Tooltip("돌 던지기 (돌을 가지고 있는 동안 '마우스 = 던지기' 칸을 띄운다). 없으면 플레이어에서 찾는다")]
    private StoneThrower thrower;

    [SerializeField, Tooltip("(예전 값, 쓰지 않음) 처음 돌을 주운 뒤 던지기 칸을 보여 주던 시간. 이제 돌이 있는 동안 늘 보인다")]
    private float stoneHintSeconds = 5f;

    [SerializeField, Tooltip("돌 던지기 칸 옆의 낮은 호 그림 (만들기 도구가 채움)")]
    private Sprite nearArcSprite;

    [SerializeField, Tooltip("멀리 던지기 칸 옆의 높고 긴 호 그림 (만들기 도구가 채움)")]
    private Sprite farArcSprite;

    [SerializeField, Tooltip("켜면 돌을 가지고 있는 동안 다른 안내가 없을 때 던지기 칸을 늘 띄운다 (기능 스위치). 끄면 처음 주웠을 때만 잠깐")]
    private bool alwaysShowStoneThrow = true;

    private const string HeldKey = "interact.held";
    private const string StoneHintKey = "hint.stoneThrow";  // 화면 상태 이름 (번역표 키가 아니다)
    private const string StoneHintId = "stoneThrow";         // 진행 저장의 "본 안내" 번호

    private string shownKey;
    private float stoneHintUntil = -1f;
    private int lastStoneCount;

    // 상호작용 키 이름 (기본 "E"). 옵션에서 키를 바꾸면 안내 글자의 {0} 자리에 새 키 이름이 들어간다.
    private InputAction interactAction;
    private string interactKeyName;

    private void Awake()
    {
        interactAction = InputSystem.actions != null ? InputSystem.actions.FindAction("Player/Interact") : null;
    }

    private void Start()
    {
        if (thrower == null && interactor != null)
        {
            thrower = interactor.GetComponent<StoneThrower>(); // 시작할 때 한 번만 찾는다
        }
        if (thrower != null)
        {
            lastStoneCount = thrower.StoneCount;
            thrower.StonesChanged += OnStonesChanged;
        }
    }

    private void OnDestroy()
    {
        if (thrower != null)
        {
            thrower.StonesChanged -= OnStonesChanged;
        }
    }

    // 돌이 0개에서 처음 생긴 순간 (판 전체에서 한 번): 클릭하면 던진다는 것을 그림 칸으로 잠깐 알린다.
    // 글로 "왼쪽 클릭으로 던져요"를 적지 않고 마우스 그림만 보여 준다 (해 보며 알게).
    // alwaysShowStoneThrow가 켜져 있으면 이 한 번짜리 안내 대신 돌이 있는 동안 늘 보인다 (Update).
    private void OnStonesChanged(int count, int max)
    {
        if (lastStoneCount <= 0 && count > 0)
        {
            ExpeditionProgressSave progress = ExpeditionProgressStore.Current;
            if (!progress.HasSeenHint(StoneHintId))
            {
                progress.MarkHintSeen(StoneHintId);
                ExpeditionProgressStore.Save(); // 판 전체에서 한 번뿐이라 바로 저장한다
                stoneHintUntil = Time.time + stoneHintSeconds;
            }
        }
        lastStoneCount = count;
    }

    private bool UsesChips => useKeyIcons && chips != null && chips.Length >= 3;

    private void OnEnable()
    {
        Localization.LanguageChanged += ForceRefresh;
        GameSettingsStore.Changed += ForceRefresh; // 키를 바꾸고 적용했을 때
        ForceRefresh();
    }

    private void OnDisable()
    {
        Localization.LanguageChanged -= ForceRefresh;
        GameSettingsStore.Changed -= ForceRefresh;
    }

    private void ForceRefresh()
    {
        shownKey = null;
        // 키보드·마우스 쪽 키 이름만 보여 준다 (게임패드 키는 나중에)
        // DontIncludeInteractions: 키에 붙은 "Hold" 설정 이름을 빼고 키 이름만 ("Hold E" → "E").
        // 예전엔 "[Hold E] 나무 조각 줍기"처럼 한 번 누르면 되는 행동에도 Hold가 붙어 보였다.
        // 길게 누르는 행동인지는 번역표 글(대괄호 안 "길게/Hold")이 정한다.
        interactKeyName = interactAction != null
            ? interactAction.GetBindingDisplayString(InputBinding.MaskByGroup("Keyboard&Mouse"), InputBinding.DisplayStringOptions.DontIncludeInteractions)
            : "E";
    }

    private void LateUpdate()
    {
        if (interactor == null)
        {
            return;
        }

        Interactable active = interactor.Active;
        Interactable focused = interactor.Focused;

        float progress = active != null ? active.Progress01 : -1f;

        // 행동 중에는 안내 대신 진행 막대만 (막대가 없는 행동이면 아무것도 안 보인다).
        // 키 그림 칸을 쓰면 길게 누르는 동안 그 칸을 그대로 두고 키 둘레 고리를 채운다.
        string key = null;
        if (active == null && focused != null && focused.CanInteract(interactor))
        {
            key = focused.GetPromptKey(interactor);
        }
        else if (active != null && progress >= 0f && UsesChips)
        {
            // 행동 중인 물체의 안내 키를 먼저 쓴다 (달리다 누르면 보이던 칸이 없거나 달라 고리가 사라지던 버그)
            key = HoldPromptKeyRule.Choose(active.GetPromptKey(interactor), shownKey);
        }
        // 보물을 손에 들고 있으면 조작 안내를 항상 보여 준다 (E 가방에 넣기 / 클릭 던지기 / Q 내려놓기)
        if (active == null && interactor.HeldLoot != null && interactor.HeldLoot.IsHolding)
        {
            key = HeldKey;
        }
        // 돌을 가지고 있으면(또는 처음 주운 직후): 다른 안내가 없을 때만 "마우스 = 던지기" 칸.
        // 테스트 지적 (2026-12-13): "한 번 던진 이후에 창이 표시가 안 돼" — 예전에는 판 전체에서 처음 한 번만 떴다.
        // 돌을 손에 들었을 때(단축키 칸 2)만 던지기 안내를 띄운다 (테스트 지적 2026-12-13: 돌만 주워도 늘 떠서 거슬렸다)
        bool hasStones = thrower != null && (thrower.IsEquipped || thrower.IsCharging);
        bool stoneHint = alwaysShowStoneThrow ? hasStones : Time.time < stoneHintUntil;
        if (key == null && active == null && stoneHint && UsesChips)
        {
            key = StoneHintKey;
        }
        SetPrompt(key);

        if (UsesChips)
        {
            chips[0].SetHoldProgress(progress);
            if (shownKey == StoneHintKey && thrower != null)
            {
                // "멀리 던지기" 칸의 고리가 힘 모으기만큼 찬다 (누르고 있는 동안)
                chips[1].SetHoldProgress(thrower.IsCharging ? thrower.Charge01 : 0f);
            }
        }
        // 고리가 진행을 보여 주면 막대는 숨긴다. 고리가 없는 행동(대괄호에 "길게"가 없는데 진행이 있는 것)은 막대로
        bool showBar = progress >= 0f && !(UsesChips && chips[0].ShowsHoldRing);
        if (progressRoot.activeSelf != showBar)
        {
            progressRoot.SetActive(showBar);
        }
        if (showBar)
        {
            // Vector3는 struct라 new를 써도 가비지가 생기지 않는다
            progressFill.localScale = new Vector3(progress, 1f, 1f);
        }
    }

    private void SetPrompt(string key)
    {
        // 문자열 비교는 같은 상수 문자열이면 바로 같다고 나와서 가볍다. 바뀔 때만 번역표를 찾는다.
        if (key == shownKey)
        {
            return;
        }
        shownKey = key;
        bool show = key != null;
        if (UsesChips)
        {
            promptText.enabled = false;
            ShowChips(key);
            return;
        }
        promptText.enabled = show;
        if (show)
        {
            // 번역표 글자의 {0} 자리에 지금 상호작용 키 이름을 넣는다 (예: "[{0}] 줍기" → "[E] 줍기")
            promptText.text = string.Format(Localization.Get(key), interactKeyName);
        }
    }

    // 바뀔 때만 불린다 (문자열 나누기·번역표 찾기는 이때만).
    private void ShowChips(string key)
    {
        for (int i = 0; i < chips.Length; i++)
        {
            chips[i].Hide();
            chips[i].SetThrowArc(null); // 던지기 호 그림은 돌 던지기 안내에서만 켠다
        }
        if (key == null)
        {
            return;
        }
        if (key == HeldKey)
        {
            // 가방에 넣기는 E를 한 번 누르면 바로 된다 (HeldLoot). 고리(hold=true)를 켜면 "길게 눌러야 하나" 싶은데 진행이 없어 보인다
            // (테스트 지적 2026-12-13: "게이지 표시가 있는데 진행은 없고 바로 넣어져"). 그래서 고리 없이 보여 준다.
            chips[0].Show(interactKeyName, false, false, Localization.Get("interact.held.bag"));
            chips[1].Show(null, true, false, Localization.Get("interact.held.throw"));
            chips[2].Show("Q", false, false, Localization.Get("interact.held.drop"));
            return;
        }
        if (key == StoneHintKey)
        {
            chips[0].Show(null, true, false, Localization.Get("interact.stone.throw"));
            // 길게 누르면 멀리 던진다 (StoneThrower 힘 모으기). 누르는 동안 고리가 찬다.
            chips[1].Show(null, true, true, Localization.Get("interact.stone.throwFar"));
            // 테스트 지적: "멀리 던지기와 그냥 던지기의 아이콘이 여전히 똑같아" — 낮은 호와 높고 긴 호로 그림 자체를 다르게
            chips[0].SetThrowArc(nearArcSprite);
            chips[1].SetThrowArc(farArcSprite);
            return;
        }
        PromptTextParts.Split(Localization.Get(key), out bool hasKey, out bool isHold, out string verb);
        if (hasKey)
        {
            chips[0].Show(interactKeyName, false, isHold, verb);
        }
        else
        {
            // 대괄호가 없는 안내(상태 알림 등)는 키 그림 없이 글만: 키 칸을 끄고 동작 글 자리에 쓴다
            chips[0].Show(string.Empty, false, false, verb);
            chips[0].HideKey();
        }
    }
}
