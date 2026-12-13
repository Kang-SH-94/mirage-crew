// =============================================================================
// DamageVignette.cs
// 역할: 맞았을 때 화면 가장자리가 옅은 산호색으로 부드럽게 물들었다가 빠진다.
//       체력이 적으면 가장자리에 아주 옅은 색이 계속 남고, 쓰러져 있는 동안은 가장자리가 어둑해진다.
// 붙이는 곳: HUD Canvas 안에서 화면 전체를 덮는 RawImage 오브젝트. playerHealth를 연결한다.
//
// 눈 피로 (CLAUDE.md 11번):
//   - 흰 번쩍임, 빨간 화면 전체 칠하기, 깜빡임(두근두근 반복)은 넣지 않는다.
//   - 가운데는 완전히 투명하고, 가장자리만 옅게 물든다. 가장 진할 때도 반투명.
//   - 설정 메뉴가 생기면 EffectEnabled로 끌 수 있다.
//
// 가장자리 그림(그러데이션)은 파일로 넣지 않고 시작할 때 64x64 작은 텍스처로 한 번 만든다.
// 크기가 작아도 화면에 늘려 그리면 부드럽게 보이고(Bilinear), 용량은 0이다.
// =============================================================================
using UnityEngine;
using UnityEngine.UI;

[RequireComponent(typeof(RawImage))]
public class DamageVignette : MonoBehaviour
{
    [SerializeField, Tooltip("맞은 소식을 받을 플레이어 체력")]
    private PlayerHealth playerHealth;

    [SerializeField, Tooltip("켜면 맞을 때 화면 가장자리가 물든다. 설정 메뉴와 연결할 값")]
    private bool effectEnabled = true;

    [Header("맞았을 때")]
    [SerializeField, Tooltip("맞았을 때 가장자리 색 (채도 낮은 산호색)")]
    private Color hitColor = new Color(0.78f, 0.38f, 0.36f);

    [SerializeField, Tooltip("맞았을 때 가장 진한 정도 (0~1). 0.5 이하 권장")]
    private float hitPeakAlpha = 0.42f;

    [SerializeField, Tooltip("물드는 데 걸리는 시간 (초). 너무 짧으면 번쩍임처럼 보인다")]
    private float fadeInTime = 0.08f;

    [SerializeField, Tooltip("빠지는 데 걸리는 시간 (초)")]
    private float fadeOutTime = 0.7f;

    [Header("체력이 적을 때 / 쓰러졌을 때")]
    [SerializeField, Tooltip("체력이 이 비율 이하면 가장자리에 옅은 색이 계속 남는다 (0.3 = 30%)")]
    private float lowHealthRatio = 0.3f;

    [SerializeField, Tooltip("체력이 적을 때 계속 남는 진하기 (0~1). 깜빡이지 않고 그대로 유지된다")]
    private float lowHealthAlpha = 0.14f;

    [SerializeField, Tooltip("쓰러져 있는 동안 가장자리 색 (어둑한 저녁 보라)")]
    private Color downedColor = new Color(0.16f, 0.12f, 0.10f);

    [SerializeField, Tooltip("쓰러져 있는 동안 진하기 (0~1)")]
    private float downedAlpha = 0.55f;

    [SerializeField, Tooltip("유령으로 돌아다니는 동안 가장자리 색 (차가운 옅은 푸른빛. 살아 있을 때와 한눈에 구분되게)")]
    private Color ghostColor = new Color(0.55f, 0.66f, 0.78f);

    [SerializeField, Tooltip("유령인 동안 진하기 (0~1). 오래 보는 화면이라 옅게")]
    private float ghostAlpha = 0.3f;

    /// <summary>설정 메뉴에서 켜고 끈다.</summary>
    public bool EffectEnabled
    {
        get => effectEnabled;
        set
        {
            effectEnabled = value;
            Refresh(0f);
        }
    }

    private RawImage image;
    private Texture2D edgeTexture;

    private float hitTime = -100f;  // 마지막으로 맞은 시각
    private bool isLowHealth;
    private bool isDowned;
    [SerializeField, Range(1f, 2f), Tooltip("유령일 때 가장자리 효과를 화면 밖으로 밀어내는 배율. 클수록 효과가 바깥 테두리에만 남는다 (화면을 덜 가린다)")]
    private float ghostEdgeScale = 1.45f;

    private bool isGhost; // 쓰러진 뒤 몸을 떠나 유령으로 돌아다니는 중
    private float currentAlpha;
    private Color currentColor;

    private void Awake()
    {
        image = GetComponent<RawImage>();
        image.raycastTarget = false; // 클릭을 막지 않게
        edgeTexture = CreateEdgeTexture(64);
        image.texture = edgeTexture;
        SetAlpha(0f, hitColor);
    }

    private void OnDestroy()
    {
        // 코드로 만든 텍스처는 직접 지워야 메모리에서 빠진다.
        if (edgeTexture != null)
        {
            Destroy(edgeTexture);
        }
    }

    private void OnEnable()
    {
        if (playerHealth == null)
        {
            Debug.LogWarning("[DamageVignette] playerHealth 칸이 비어 있습니다. Mirage Crew → Build Test Map으로 다시 만들어 보세요.");
            enabled = false;
            return;
        }
        playerHealth.Damaged += OnDamaged;
        playerHealth.HealthChanged += OnHealthChanged;
        playerHealth.Died += OnDied;
        playerHealth.BecameGhost += OnBecameGhost;
        playerHealth.Respawned += OnRespawned;
    }

    private void OnDisable()
    {
        if (playerHealth != null)
        {
            playerHealth.Damaged -= OnDamaged;
            playerHealth.HealthChanged -= OnHealthChanged;
            playerHealth.Died -= OnDied;
            playerHealth.BecameGhost -= OnBecameGhost;
            playerHealth.Respawned -= OnRespawned;
        }
    }

    private void OnDamaged(DamageInfo info)
    {
        hitTime = Time.time;
    }

    private void OnHealthChanged(int current, int max)
    {
        isLowHealth = max > 0 && current > 0 && (float)current / max <= lowHealthRatio;
    }

    private void OnDied(DeathCause cause)
    {
        isDowned = true;
    }

    private void OnBecameGhost()
    {
        isGhost = true;
        image.rectTransform.localScale = Vector3.one * ghostEdgeScale; // 이미지를 키우면 투명한 가운데가 넓어진다
    }

    private void OnRespawned()
    {
        isDowned = false;
        isGhost = false;
        image.rectTransform.localScale = Vector3.one;
        hitTime = -100f;
    }

    private void Update()
    {
        Refresh(Time.deltaTime);
    }

    // 지금 보여야 할 색과 진하기를 정한다. 유령 > 쓰러짐 > 맞음 > 체력 적음 순서로 우선한다.
    private void Refresh(float deltaTime)
    {
        if (!effectEnabled)
        {
            if (currentAlpha != 0f)
            {
                SetAlpha(0f, currentColor);
            }
            return;
        }

        float targetAlpha;
        Color targetColor;

        if (isGhost)
        {
            targetAlpha = ghostAlpha;
            targetColor = ghostColor;
        }
        else if (isDowned)
        {
            targetAlpha = downedAlpha;
            targetColor = downedColor;
        }
        else
        {
            float sinceHit = Time.time - hitTime;
            float hitAlpha = 0f;
            if (sinceHit < fadeInTime)
            {
                hitAlpha = hitPeakAlpha * (sinceHit / fadeInTime);
            }
            else if (sinceHit < fadeInTime + fadeOutTime)
            {
                hitAlpha = hitPeakAlpha * (1f - Mathf.SmoothStep(0f, 1f, (sinceHit - fadeInTime) / fadeOutTime));
            }

            float baseAlpha = isLowHealth ? lowHealthAlpha : 0f;
            targetAlpha = Mathf.Max(hitAlpha, baseAlpha);
            targetColor = hitColor;
        }

        // 쓰러짐 ↔ 평소 사이 색이 갑자기 바뀌지 않게 천천히 섞는다. (맞았을 때 물드는 건 위에서 이미 시간으로 계산)
        float colorStep = deltaTime * 3f;
        Color blended = deltaTime > 0f ? Color.Lerp(currentColor, targetColor, colorStep) : targetColor;
        float alpha = isDowned ? Mathf.MoveTowards(currentAlpha, targetAlpha, deltaTime * 1.2f) : targetAlpha;

        // 바뀐 게 없으면 UI를 다시 그리지 않는다. (UI 색을 바꾸면 Canvas가 다시 그려져서 비용이 든다)
        if (Mathf.Approximately(alpha, currentAlpha) && blended == currentColor)
        {
            return;
        }
        SetAlpha(alpha, blended);
    }

    private void SetAlpha(float alpha, Color color)
    {
        currentAlpha = alpha;
        currentColor = color;
        color.a = alpha;
        image.color = color;
        // 완전히 투명할 때는 그리지 않는다 (화면 전체를 덮는 이미지라 그리는 비용이 크다).
        image.enabled = alpha > 0.001f;
    }

    // 가운데는 투명(알파 0), 가장자리로 갈수록 진해지는 둥근 그러데이션을 만든다.
    private static Texture2D CreateEdgeTexture(int size)
    {
        Texture2D texture = new Texture2D(size, size, TextureFormat.RGBA32, false); // 64x64x4 = 16KB
        texture.wrapMode = TextureWrapMode.Clamp;
        texture.filterMode = FilterMode.Bilinear;

        // Color32 배열을 한 번에 채워서 넣는다 (SetPixel을 하나씩 부르는 것보다 빠르다). 시작할 때 한 번만 실행.
        Color32[] pixels = new Color32[size * size];
        float half = (size - 1) * 0.5f;
        for (int y = 0; y < size; y++)
        {
            for (int x = 0; x < size; x++)
            {
                // 가운데에서 떨어진 거리 (0 = 가운데, 1 = 변 가운데, 1.41 = 모서리)
                float dx = (x - half) / half;
                float dy = (y - half) / half;
                float distance = Mathf.Sqrt(dx * dx + dy * dy);
                // 0.55보다 안쪽은 투명, 바깥으로 부드럽게 진해진다.
                float edge = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.55f, 1.25f, distance));
                pixels[y * size + x] = new Color32(255, 255, 255, (byte)(edge * 255f));
            }
        }
        texture.SetPixels32(pixels);
        texture.Apply(false, true); // true = CPU 쪽 사본을 지워서 메모리 절약
        return texture;
    }
}
