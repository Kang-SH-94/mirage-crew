// =============================================================================
// MonsterNoticeView.cs
// 역할: 몬스터와 도구에 관한 화면 글자 두 가지.
//   1) 잠깐 뜨는 안내 (나만 보임): "여우가 12 골드를 물고 달아났다!", "떨어진 돈 주머니에서 12 골드를 되찾았다",
//      "상자에 물렸다! …", "빛먹이 무리가 랜턴 불을 덮었다", "빛먹이 무리가 화로 불에 타 버렸다"
//   2) 오른쪽 아래 돌 개수: "돌 2/3"
// 붙이는 곳: HUD 캔버스 아래 "MonsterNotice" 오브젝트 (몬스터 시스템 만들기 도구가 만든다).
//
// 값이 바뀔 때만 글자를 고친다 (이벤트). 금액은 서버 역할이 나에게만 보낸 값이다 (CLAUDE.md 7번).
// 성능: 안내가 떠 있는 동안만 Update가 돈다.
// =============================================================================
using UnityEngine;
using UnityEngine.UI;

public class MonsterNoticeView : MonoBehaviour
{
    [SerializeField, Tooltip("몬스터 효과를 받는 곳 (털림, 되찾음, 붙잡힘)")]
    private MonsterEffectReceiver receiver;

    [SerializeField, Tooltip("돌 개수를 읽을 곳")]
    private StoneThrower thrower;

    [SerializeField, Tooltip("랜턴 (꺼짐 안내)")]
    private LanternRaise lantern;

    [SerializeField, Tooltip("잠깐 뜨는 안내 글자 (화면 가운데 조금 아래)")]
    private Text noticeText;

    [SerializeField, Tooltip("돌 개수 글자 (오른쪽 아래)")]
    private Text stoneText;

    [SerializeField, Tooltip("골드 숫자 강조 (털렸을 때 붉게 깜빡이고 \"-N 골드\"). 없으면 글자 안내만")]
    private MoneyGainFeedback moneyFeedback;

    [SerializeField, Tooltip("안내가 떠 있는 시간 (초)")]
    private float showSeconds = 4f;

    private float hideTime;
    private bool grabbed;
    private int stoneCount;
    private int stoneMax;

    private void Awake()
    {
        noticeText.enabled = false;
    }

    // 꺼진 컴포넌트도 이벤트는 받아야 해서 Start/OnDestroy에서 구독 짝을 맞춘다.
    private void Start()
    {
        // Update는 필요할 때만 돈다. 꺼 두는 일은 Awake가 아니라 여기서 한다:
        // Awake에서 끄면 Unity가 Start를 켜질 때까지 부르지 않아, 아래 알림 등록·번호 등록이 영영 안 됐다 (2026-12-13 테스트: 획득 카드·상자 금액 안 뜸).
        enabled = false;
        if (receiver != null)
        {
            receiver.Stolen += OnStolen;
            receiver.Hit += OnHit;
            receiver.Recovered += OnRecovered;
            receiver.GrabbedChanged += OnGrabbedChanged;
        }
        if (thrower != null)
        {
            thrower.StonesChanged += OnStonesChanged;
            OnStonesChanged(thrower.StoneCount, thrower.MaxStones);
        }
        if (lantern != null)
        {
            lantern.LitChanged += OnLitChanged;
        }
        Localization.LanguageChanged += RefreshStones;
        MonsterView.LocalSwarmBurned += OnSwarmBurned;
    }

    private void OnDestroy()
    {
        if (receiver != null)
        {
            receiver.Stolen -= OnStolen;
            receiver.Hit -= OnHit;
            receiver.Recovered -= OnRecovered;
            receiver.GrabbedChanged -= OnGrabbedChanged;
        }
        if (thrower != null)
        {
            thrower.StonesChanged -= OnStonesChanged;
        }
        if (lantern != null)
        {
            lantern.LitChanged -= OnLitChanged;
        }
        Localization.LanguageChanged -= RefreshStones;
        MonsterView.LocalSwarmBurned -= OnSwarmBurned;
    }

    // 내 화면의 빛먹이 무리가 화로 불에 타 버렸다 (영원히 사라짐). 화로에 불을 붙인 게 효과가 있었다는 걸 알려 준다.
    private void OnSwarmBurned(Vector3 position)
    {
        Show(Localization.Get("notice.swarmBurned"));
    }

    private void OnStolen(int amount)
    {
        if (moneyFeedback != null)
        {
            moneyFeedback.ShowLoss(amount);
        }
        Show(amount > 0 ? string.Format(Localization.Get("monster.stolen"), amount) : Localization.Get("monster.stolen.empty"));
    }

    // 어떤 몬스터에게 무엇을 당했는지 + 줄어든 체력. 테스트에서 "뭘 당한지 모르겠다"는 지적에 넣었다.
    private void OnHit(MonsterKind attacker, int damage)
    {
        if (grabbed)
        {
            return; // 물려 있는 동안은 "상자에 물렸다" 안내가 더 중요하다
        }
        // 체력이 얼마나 줄었는지는 적지 않는다 (체력 막대로 보인다). 대처법도 적지 않는다: 직접 겪으며 알아낸다 (2026-12 사용자)
        Show(Localization.Get(HitKeyOf(attacker)));
    }

    private static string HitKeyOf(MonsterKind attacker)
    {
        switch (attacker)
        {
            case MonsterKind.HornGoat: return "monster.hit.goat";
            case MonsterKind.LightEaters: return "monster.hit.swarm";
            case MonsterKind.WatcherStatue: return "monster.hit.statue";
            case MonsterKind.MimicChest: return "monster.hit.mimic";
            default: return "monster.hit.other";
        }
    }

    private void OnRecovered(int amount)
    {
        Show(string.Format(Localization.Get("monster.recovered"), amount));
    }

    private void OnGrabbedChanged(bool isGrabbed)
    {
        grabbed = isGrabbed;
        if (isGrabbed)
        {
            Show(Localization.Get("monster.grabbed"));
        }
        else
        {
            hideTime = 0f; // 풀려나면 바로 지운다
        }
    }

    private void OnLitChanged(bool lit)
    {
        if (!lit)
        {
            Show(Localization.Get("monster.lanternOut"));
        }
    }

    private void OnStonesChanged(int count, int max)
    {
        stoneCount = count;
        stoneMax = max;
        RefreshStones();
    }

    private void RefreshStones()
    {
        if (stoneText != null)
        {
            // 돌이 없으면 글자를 숨긴다 (화면을 덜 어지럽게)
            stoneText.enabled = stoneCount > 0;
            stoneText.text = string.Format(Localization.Get("hud.stones"), stoneCount, stoneMax);
        }
    }

    private void Show(string message)
    {
        noticeText.text = message;
        noticeText.enabled = true;
        hideTime = Time.time + showSeconds;
        enabled = true;
    }

    private void Update()
    {
        // 물려 있는 동안은 안내를 계속 띄운다 (무엇을 해야 하는지 잊지 않게)
        if (Time.time >= hideTime && !grabbed)
        {
            noticeText.enabled = false;
            enabled = false;
        }
    }
}
