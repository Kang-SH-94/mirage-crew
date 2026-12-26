// =============================================================================
// MoneyGainFeedback.cs
// 역할: 내 골드가 늘어나는 순간을 확실히 알려 준다 (테스트 지적: "보상을 얻었는지 모르겠어").
//         1) 오른쪽 위 골드 숫자가 잠깐 커졌다 돌아오고 금빛으로 물든다
//         2) 그 아래 "+45 골드" 글자가 위로 살짝 떠오르며 사라진다
//         3) 짧은 동전 소리 (짤랑)
//       바닥 보물, 상자, 유물 배달 등 "어떤 방법으로 얻었든" 지갑이 늘면 똑같이 나온다. 그래서 획득마다 따로 만들 필요가 없다.
// 붙이는 곳: HUD 캔버스 오브젝트. 내 지갑(PlayerWallet), 골드 글자, "+N" 글자를 연결한다 (맵 빌더가 만든다).
//
// 숨은 정보: 내 화면에만 보인다. 남의 지갑 변화는 이 PC에 오지 않는다.
// 소리 파일은 아직 없어서, 짧은 "짤랑" 소리를 코드로 한 번 만들어 쓴다 (사운드 작업에서 진짜 소리로 바꾼다).
// 성능: 강조가 움직이는 동안만 Update가 돈다. 글자는 돈이 바뀔 때만 만든다.
// =============================================================================
using UnityEngine;
using UnityEngine.UI;

public class MoneyGainFeedback : MonoBehaviour
{
    [Header("연결")]
    [SerializeField, Tooltip("내 지갑")]
    private PlayerWallet wallet;

    [SerializeField, Tooltip("오른쪽 위 골드 숫자 글자 (잠깐 커지고 금빛으로 물든다)")]
    private Text moneyText;

    [SerializeField, Tooltip("골드 숫자 아래에 뜨는 \"+N 골드\" 글자")]
    private Text gainText;

    [Header("강조")]
    [SerializeField, Tooltip("강조가 이어지는 시간 (초)")]
    private float pulseSeconds = 0.6f;

    [SerializeField, Tooltip("골드 숫자가 커지는 배율")]
    private float pulseScale = 1.3f;

    [SerializeField, Tooltip("강조할 때 골드 숫자 색 (눈부시지 않은 금빛)")]
    private Color pulseColor = new Color(0.95f, 0.82f, 0.45f, 1f);

    [SerializeField, Tooltip("잃었을 때(여우에게 털림) 골드 숫자 색 (번쩍이지 않는 차분한 붉은색)")]
    private Color lossColor = new Color(0.88f, 0.42f, 0.34f, 1f);
    [SerializeField, Tooltip("\"+N 골드\" 글자가 떠 있는 시간 (초)")]
    private float gainShowSeconds = 1.6f;

    [SerializeField, Tooltip("\"+N 골드\" 글자가 위로 떠오르는 거리 (픽셀)")]
    private float gainRise = 18f;

    [Header("소리")]
    [SerializeField, Tooltip("획득 소리 크기 (0~1)")]
    [Range(0f, 1f)]
    private float soundVolume = 0.4f;

    private int lastMoney;
    private bool hasLastMoney;
    private float pulseStartTime = -100f;
    private Color moneyBaseColor;
    private Vector2 gainBasePosition;
    private Color gainBaseColor;
    private Color activePulseColor;
    private AudioSource audioSource;
    private AudioClip coinClip;

    private void Awake()
    {
        if (moneyText != null)
        {
            moneyBaseColor = moneyText.color;
        }
        if (gainText != null)
        {
            gainBasePosition = gainText.rectTransform.anchoredPosition;
            gainBaseColor = gainText.color;
            gainText.enabled = false;
        }
        // 화면 소리(2D): 어디서 얻었든 같은 크기로 들린다
        audioSource = gameObject.AddComponent<AudioSource>();
        audioSource.playOnAwake = false;
        audioSource.spatialBlend = 0f;
        coinClip = CreateCoinClip();
    }

    // 꺼진 컴포넌트도 돈 변화는 들어야 해서, 구독은 Start/OnDestroy에서 짝을 맞춘다.
    private void Start()
    {
        // Update는 필요할 때만 돈다. 꺼 두는 일은 Awake가 아니라 여기서 한다:
        // Awake에서 끄면 Unity가 Start를 켜질 때까지 부르지 않아, 아래 알림 등록·번호 등록이 영영 안 됐다 (2026-12-13 테스트: 획득 카드·상자 금액 안 뜸).
        enabled = false;
        if (wallet != null)
        {
            lastMoney = wallet.Money;
            hasLastMoney = true;
            wallet.MoneyChanged += OnMoneyChanged;
        }
    }

    private void OnDestroy()
    {
        if (wallet != null)
        {
            wallet.MoneyChanged -= OnMoneyChanged;
        }
    }

    private void OnMoneyChanged(int money)
    {
        int gained = hasLastMoney ? money - lastMoney : 0;
        lastMoney = money;
        hasLastMoney = true;
        if (gained <= 0)
        {
            return; // 줄었거나(새 판) 같으면 강조하지 않는다
        }
        if (gainText != null)
        {
            gainText.text = string.Format(Localization.Get("hud.moneyGain"), gained);
            gainText.color = gainBaseColor;
            gainText.enabled = true;
        }
        if (coinClip != null)
        {
            audioSource.PlayOneShot(coinClip, soundVolume);
        }
        activePulseColor = pulseColor;
        pulseStartTime = Time.time;
        enabled = true;
    }

    /// <summary>
    /// 돈을 잃었을 때(여우에게 털림) 골드 숫자를 붉게 강조하고 "-N 골드"를 띄운다.
    /// 지갑이 줄어드는 경우는 털림 말고도 새 판·상점 구매가 있어서, 털림일 때만 몬스터 쪽에서 직접 부른다.
    /// </summary>
    public void ShowLoss(int amount)
    {
        if (amount <= 0)
        {
            return;
        }
        if (gainText != null)
        {
            gainText.text = string.Format(Localization.Get("hud.moneyLoss"), amount);
            gainText.color = lossColor;
            gainText.enabled = true;
        }
        activePulseColor = lossColor;
        pulseStartTime = Time.time;
        enabled = true;
    }

    private void Update()
    {
        float elapsed = Time.time - pulseStartTime;

        // 골드 숫자: 0.6초 동안 커졌다 돌아온다 (사인 반 바퀴 = 부드럽게 올라갔다 내려온다)
        if (moneyText != null)
        {
            float pulse = elapsed < pulseSeconds ? Mathf.Sin(elapsed / pulseSeconds * Mathf.PI) : 0f;
            moneyText.rectTransform.localScale = Vector3.one * (1f + (pulseScale - 1f) * pulse);
            moneyText.color = Color.Lerp(moneyBaseColor, activePulseColor, pulse);
        }

        // "+N 골드": 위로 살짝 떠오르며 마지막 0.4초 동안 흐려진다
        if (gainText != null)
        {
            float t = Mathf.Clamp01(elapsed / gainShowSeconds);
            gainText.rectTransform.anchoredPosition = gainBasePosition + Vector2.up * (gainRise * t);
            Color color = gainText.color; // 얻음(금빛)·잃음(붉은색) 어느 쪽이든 지금 색을 그대로 흐리게
            color.a = Mathf.Clamp01((gainShowSeconds - elapsed) / 0.4f);
            gainText.color = color;
        }

        if (elapsed >= Mathf.Max(pulseSeconds, gainShowSeconds))
        {
            if (gainText != null)
            {
                gainText.enabled = false;
            }
            if (moneyText != null)
            {
                moneyText.rectTransform.localScale = Vector3.one;
                moneyText.color = moneyBaseColor;
            }
            enabled = false;
        }
    }

    // 짧은 "짤랑" 소리를 코드로 만든다: 높은 음 두 개(동전 두 닢이 부딪힘)가 빠르게 잦아든다.
    // 소리 파일이 생기면 이 함수 대신 Inspector에서 파일을 넣도록 바꾼다.
    private static AudioClip CreateCoinClip()
    {
        const int sampleRate = 44100;
        const float length = 0.35f;
        int count = Mathf.RoundToInt(sampleRate * length);
        float[] samples = new float[count];
        for (int i = 0; i < count; i++)
        {
            float time = i / (float)sampleRate;
            // 첫 닢: 바로, 둘째 닢: 0.07초 뒤. 각자 빨리 잦아든다 (지수 감소)
            float first = Mathf.Sin(2f * Mathf.PI * 2350f * time) * Mathf.Exp(-time * 22f);
            float secondTime = time - 0.07f;
            float second = secondTime > 0f ? Mathf.Sin(2f * Mathf.PI * 3150f * secondTime) * Mathf.Exp(-secondTime * 26f) : 0f;
            samples[i] = (first * 0.5f + second * 0.4f) * 0.6f;
        }
        AudioClip clip = AudioClip.Create("CoinGain", count, 1, sampleRate, false);
        clip.SetData(samples, 0);
        return clip;
    }
}
