// =============================================================================
// DarkUnease.cs
// 역할: "어둠 불안". 어두운 지역(동굴·던전)에서 랜턴 불이 없으면 시간이 갈수록 시야 가장자리가 어두워지고(터널 시야)
//       불안해진다. 불을 들면 빨리 가라앉는다. 그래서 랜턴·연료·기름병이 "있으면 좋은 물건"이 아니라 "없으면 못 버티는 물건"이 된다.
//       (다른 게임 참고: Phasmophobia는 어둠 속에서 정신력이 빨리 닳고 밝은 곳에서 느리게 닳는다.)
// 붙이는 곳: 붙이지 않는다. ItemUser가 시작할 때 자기 오브젝트에 만들어 붙인다 (씬 만들기 도구를 안 건드리려고).
//
// 심리전: 불을 끄고 다니는 사람은 눈에 띄게 수상하고, 기름을 누가 쥐고 있는지가 중요해진다. 이 효과는 내 화면에만 보이고
//         남에게 정보를 주지 않는다 (환각 여부와도 무관).
// 성능: 어두운 지역이 아니고 불안이 0이면 Update가 꺼진다. 오버레이는 화면 전체 이미지 하나, 질감은 64x64 한 장.
// 눈 피로(CLAUDE.md 11번): 깜빡임·번쩍임 없음. 가장자리만 아주 천천히 숨 쉬듯 변한다. 옵션 키 "mirage.darkUnease"(1=켬, 기본)로 끌 수 있다.
// =============================================================================
using UnityEngine;
using UnityEngine.UI;

public class DarkUnease : MonoBehaviour
{
    private const string OptionKey = "mirage.darkUnease";

    [SerializeField, Min(5f), Tooltip("불이 없을 때 불안이 가득 차는 데 걸리는 시간 (초)")]
    private float secondsToFull = 45f;

    [SerializeField, Min(1f), Tooltip("불을 들었을 때 불안이 0으로 가라앉는 데 걸리는 시간 (초)")]
    private float secondsToCalm = 10f;

    [SerializeField, Range(0.1f, 1f), Tooltip("연료가 다 떨어져 불이 희미할 때 불안이 차오르는 속도 배율")]
    private float dimLightRate = 0.4f;

    [SerializeField, Range(0.3f, 1f), Tooltip("불안이 가득일 때 화면 가장자리가 얼마나 어두워지는지 (1이면 새까맣게)")]
    private float maxDarkness = 0.85f;

    private LanternFuel fuel;
    private PlayerHealth health;
    private PlayerInventory inventory;

    private float unease;          // 0~1
    private int shownStage;        // 0, 1(눈이 흐려진다), 2(불안이 극에 달함): 안내 글을 한 번씩만 띄우려고
    private Image overlay;
    private Texture2D vignetteTexture;
    private Sprite vignetteSprite;
    private bool optionOn = true;

    public void Bind(LanternFuel fuel, PlayerHealth health, PlayerInventory inventory)
    {
        this.fuel = fuel;
        this.health = health;
        this.inventory = inventory;
    }

    private void Awake()
    {
        optionOn = PlayerPrefs.GetInt(OptionKey, 1) == 1;
        BuildOverlay();
        RegionLookSwitcher.LanternNeedChanged += OnLanternNeedChanged;
    }

    private void OnDestroy()
    {
        RegionLookSwitcher.LanternNeedChanged -= OnLanternNeedChanged;
        if (vignetteSprite != null) { Destroy(vignetteSprite); }
        if (vignetteTexture != null) { Destroy(vignetteTexture); }
    }

    private void Start()
    {
        enabled = RegionLookSwitcher.LanternNeeded;
    }

    private void OnLanternNeedChanged(bool needed)
    {
        enabled = true; // 어두운 지역에 들어가거나 나올 때 Update를 깨운다 (나올 때는 서서히 가라앉은 뒤 다시 잠든다)
    }

    private void Update()
    {
        bool dark = RegionLookSwitcher.LanternNeeded && optionOn && (health == null || !health.IsDead);
        float rate = 0f; // 초당 변화량 (+ 불안 증가, - 감소)
        if (dark)
        {
            CrewLantern lantern = fuel != null ? fuel.Lantern : null;
            bool lit = lantern != null && lantern.IsPlayerOn && !lantern.IsSnuffed;
            if (!lit) { rate = 1f / secondsToFull; }
            else if (fuel.IsEmpty) { rate = dimLightRate / secondsToFull; } // 기름이 떨어져 희미한 불: 천천히 차오른다
            else { rate = -1f / secondsToCalm; }
        }
        else
        {
            rate = -1f / secondsToCalm;
        }
        unease = Mathf.Clamp01(unease + rate * Time.deltaTime);
        ShowStageNotice();

        // 가장자리만 어두워진다. 아주 느린 숨(약 6초 주기, 변화폭 4%)만 넣고 깜빡임은 없다.
        float breathing = 1f + 0.04f * Mathf.Sin(Time.time * 1.05f);
        Color color = overlay.color;
        color.a = unease * maxDarkness * breathing;
        overlay.color = color;
        overlay.enabled = unease > 0.001f;

        if (!dark && unease <= 0f) { enabled = false; } // 다 가라앉았으면 쉰다
    }

    // 불안이 어느 단계를 넘을 때 한 번씩 알린다 (왜 어두워지는지 알려 주고, 해결법을 한 줄로)
    private void ShowStageNotice()
    {
        int stage = unease >= 0.9f ? 2 : (unease >= 0.45f ? 1 : 0);
        if (stage > shownStage && inventory != null)
        {
            inventory.ShowNotice(stage == 2 ? "dark.unease2" : "dark.unease1");
        }
        if (unease < 0.2f) { shownStage = 0; } else if (stage > shownStage) { shownStage = stage; }
    }

    // 화면 전체를 덮는 이미지 하나: 가운데는 투명, 가장자리로 갈수록 어둡다 (터널 시야)
    private void BuildOverlay()
    {
        GameObject canvasObject = new GameObject("DarkUneaseCanvas");
        canvasObject.transform.SetParent(transform, false);
        Canvas canvas = canvasObject.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 4; // 체력바·안내 글보다 뒤, 메뉴창보다 뒤

        const int size = 64;
        vignetteTexture = new Texture2D(size, size, TextureFormat.RGBA32, false);
        vignetteTexture.wrapMode = TextureWrapMode.Clamp;
        Color32[] pixels = new Color32[size * size];
        for (int y = 0; y < size; y++)
        {
            for (int x = 0; x < size; x++)
            {
                float dx = (x + 0.5f) / size * 2f - 1f;
                float dy = (y + 0.5f) / size * 2f - 1f;
                float distance = Mathf.Sqrt(dx * dx + dy * dy); // 0(가운데) ~ 1.41(귀퉁이)
                float edge = Mathf.SmoothStep(0.25f, 1.15f, distance);
                byte alpha = (byte)(Mathf.Clamp01(0.12f + 0.88f * edge) * 255f); // 가운데도 살짝 흐려진다
                pixels[y * size + x] = new Color32(4, 4, 8, alpha);
            }
        }
        vignetteTexture.SetPixels32(pixels);
        vignetteTexture.Apply(false, true); // 올린 뒤 CPU 쪽 사본은 버린다
        vignetteSprite = Sprite.Create(vignetteTexture, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f));

        GameObject imageObject = new GameObject("Vignette");
        imageObject.transform.SetParent(canvasObject.transform, false);
        overlay = imageObject.AddComponent<Image>();
        overlay.sprite = vignetteSprite;
        overlay.raycastTarget = false; // 클릭을 막지 않는다
        overlay.color = new Color(1f, 1f, 1f, 0f);
        overlay.enabled = false;
        RectTransform rect = overlay.rectTransform;
        rect.anchorMin = Vector2.zero;
        rect.anchorMax = Vector2.one;
        rect.offsetMin = Vector2.zero;
        rect.offsetMax = Vector2.zero;
    }
}
