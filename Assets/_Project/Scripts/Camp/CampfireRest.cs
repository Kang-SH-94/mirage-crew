// =============================================================================
// CampfireRest.cs
// 역할: 야영지 모닥불 옆에서 쉬기. E를 누르면 불 옆에 멈춰 서서 체력이 천천히 찬다.
//       나무 조각이 가방에 있으면 쉬기 시작할 때 하나를 불에 넣어, 한동안 불이 세져서 체력이 더 빨리 찬다.
//       E를 다시 누르거나, 체력이 다 차거나, 맞으면(몬스터·함정) 쉬기가 끝난다.
// 붙이는 곳: 모닥불 자리의 빈 오브젝트 (야영지 활동 만들기 도구가 중간 야영지 두 곳에 놓는다).
//
// 체력은 각자 PC에 있어서 쉬기도 내 PC에서 계산한다 (PlayerHealth.Heal). 남에게 보낼 값이 없다.
// 불이 세졌을 때의 불빛은 내 화면에서만 조금 밝아진다. 눈이 부시지 않게 1.3배까지만이고 깜빡이지 않는다.
// 쉬는 동안 몸 자세는 아직 서 있는 그대로다 (앉는 자세는 LATER.md에 적어 둠).
//
// 성능: 쉬는 동안만 Update가 돈다. 계산은 CampRestSession(순수 계산)이 한다.
// =============================================================================
using UnityEngine;

public class CampfireRest : Interactable
{
    [Header("연결 (야영지 활동 만들기 도구가 채움)")]
    [SerializeField, Tooltip("모닥불 빛 (불이 세졌을 때 조금 밝아진다). 비워 두면 밝기 변화 없음")]
    private Light fireLight;

    [Header("쉬기")]
    [SerializeField, Min(0.1f), Tooltip("쉬는 동안 1초에 차는 체력. 최대 체력 100 기준으로 1.5면 약 1분 10초에 가득")]
    private float healPerSecond = 1.5f;

    [SerializeField, Min(1f), Tooltip("나무 조각을 넣었을 때 체력이 차는 속도 배율 (2면 2배)")]
    private float woodBoostMultiplier = 2f;

    [SerializeField, Min(0f), Tooltip("나무 조각 하나로 불이 센 채로 있는 시간 (초). 연달아 넣으면 쌓인다")]
    private float woodBoostSeconds = 10f;

    [SerializeField, Min(0f), Tooltip("나무 조각 하나가 더해 주는 '덤' 체력의 한계. 이만큼 더 차면 시간이 남아도 센 불이 꺼진다 (0이면 한계 없음). 15면 조각 하나로 최대 15 더 찬다")]
    private float woodBonusHealLimit = 15f;

    [SerializeField, Range(1f, 1.6f), Tooltip("불이 센 동안 모닥불 빛 밝기 배율. 눈이 부시지 않게 낮게 둔다")]
    private float boostedLightScale = 1.3f;

    [Header("나무 조각 넣기 동작")]
    [SerializeField, Tooltip("손이 불 쪽으로 뻗는 목표 점 (불 위 약 0.5m). 만들기 도구가 채움")]
    private Transform tossTarget;

    [SerializeField, Tooltip("불에 던져 넣는 나무 조각 모양 (평소엔 꺼져 있다). 만들기 도구가 채움")]
    private Transform tossedWood;

    [SerializeField, Min(0.1f), Tooltip("손을 뻗어 나무를 쥐고 던지기까지의 시간 (초)")]
    private float reachSeconds = 0.45f;

    [SerializeField, Min(0.1f), Tooltip("나무 조각이 손에서 불까지 날아가는 시간 (초)")]
    private float flightSeconds = 0.3f;

    [SerializeField, Min(0f), Tooltip("나무가 불에 들어간 뒤 손을 거두기까지의 시간 (초)")]
    private float settleSeconds = 0.25f;

    private PlayerInteractor user;
    private enum TossPhase { None, Reach, Flight, Settle }
    private TossPhase tossPhase;
    private float tossPhaseStart;
    private Vector3 tossFrom;
    private PlayerHealth userHealth;
    private CampRestSession session;
    private int startFrame;
    private float baseLightIntensity;
    private bool lightScaled;

    public override string GetPromptKey(PlayerInteractor who)
    {
        if (ExileVoteAuthority.IsLocalPlayerExiled)
        {
            return "interact.camp.exiled"; // 추방된 대원은 모닥불에서 쉴 수 없다
        }
        // 나무 조각이 있으면 "나무 조각을 넣고 쉬기"로 알려 줘서 불이 세진다는 것을 미리 알게 한다
        PlayerInventory inventory = PlayerInventory.Local;
        bool hasWood = inventory != null && inventory.Data.GetCount(ItemKind.WoodPiece) > 0;
        return hasWood ? "interact.camp.restWood" : "interact.camp.rest";
    }

    public override bool CanInteract(PlayerInteractor who)
    {
        return who.CarriedRelic == null; // 두 손으로 유물을 안고 있으면 앉을 수 없다
    }

    private void Awake()
    {
        session = new CampRestSession(healPerSecond, woodBoostMultiplier, woodBoostSeconds, woodBonusHealLimit);
        if (fireLight != null)
        {
            baseLightIntensity = fireLight.intensity;
        }
        enabled = false; // 쉬는 동안만 Update를 돌린다
    }

    public override void BeginInteraction(PlayerInteractor who)
    {
        if (ExileVoteAuthority.IsLocalPlayerExiled)
        {
            // 추방된 "길 잃은 자"는 야영지 시설을 쓸 수 없다 (안내만 하고 끝낸다)
            if (PlayerInventory.Local != null)
            {
                PlayerInventory.Local.ShowNotice("exile.camp.denied");
            }
            who.FinishInteraction(this);
            return;
        }
        PlayerHealth health = who.GetComponent<PlayerHealth>(); // 쉬기를 시작하는 순간 한 번이라 괜찮다
        PlayerInventory inventory = PlayerInventory.Local;
        if (health == null || health.CurrentHealth >= health.MaxHealth)
        {
            if (inventory != null)
            {
                inventory.ShowNotice("camp.rest.full");
            }
            who.FinishInteraction(this);
            return;
        }

        user = who;
        userHealth = health;
        startFrame = Time.frameCount;
        session.Reset();
        who.BeginAction(false, Vector3.zero, transform.position); // 제자리에 서서 불을 본다

        if (inventory != null)
        {
            if (inventory.Data.TryRemove(ItemKind.WoodPiece, 1))
            {
                // 나무를 불에 던져 넣는 동작을 먼저 보여 주고, 불에 들어간 순간 불이 세진다 (EndToss)
                BeginToss(who);
                inventory.ShowNotice("camp.rest.wood");
            }
            else
            {
                inventory.ShowNotice("camp.rest.start");
            }
        }
        enabled = true;
    }

    // 나무 조각 넣기 1단계: 한 손을 불 쪽으로 뻗는다 (몸 CharacterActionPose, 1인칭 손 FirstPersonHands가 같은 자세를 보여 준다)
    private void BeginToss(PlayerInteractor who)
    {
        tossPhase = TossPhase.Reach;
        tossPhaseStart = Time.time;
        if (who.Pose != null)
        {
            who.Pose.SetPose(ActionPoseKind.OneHandReach, tossTarget != null ? tossTarget : transform);
        }
        if (tossedWood != null)
        {
            // 손 앞에서 시작 (카메라 기준: 오른쪽 아래 앞). 쓸 때 한 번만 계산한다
            Camera view = Camera.main;
            Transform eye = view != null ? view.transform : who.transform;
            tossFrom = eye.position + eye.forward * 0.45f + eye.right * 0.25f - eye.up * 0.3f;
            tossedWood.position = tossFrom;
            tossedWood.gameObject.SetActive(true);
        }
    }

    // 나무가 손에서 불로 포물선을 그리며 날아가고, 닿으면 불티가 튀고 불이 세진다
    private void UpdateToss()
    {
        float elapsed = Time.time - tossPhaseStart;
        if (tossPhase == TossPhase.Reach)
        {
            if (tossedWood != null)
            {
                tossedWood.position = tossFrom; // 손에 쥔 채 (뻗는 동안 제자리)
            }
            if (elapsed >= reachSeconds)
            {
                tossPhase = TossPhase.Flight;
                tossPhaseStart = Time.time;
            }
        }
        else if (tossPhase == TossPhase.Flight)
        {
            float t = Mathf.Clamp01(elapsed / flightSeconds);
            Vector3 end = transform.position + Vector3.up * 0.15f;
            Vector3 position = Vector3.Lerp(tossFrom, end, t);
            position.y += Mathf.Sin(t * Mathf.PI) * 0.25f; // 살짝 솟았다 떨어지는 호
            if (tossedWood != null)
            {
                tossedWood.position = position;
                tossedWood.Rotate(0f, 0f, 540f * Time.deltaTime, Space.Self);
            }
            if (t >= 1f)
            {
                EndToss(end);
            }
        }
        else if (tossPhase == TossPhase.Settle && elapsed >= settleSeconds)
        {
            tossPhase = TossPhase.None;
            if (user != null && user.Pose != null && user.Pose.CurrentKind == ActionPoseKind.OneHandReach)
            {
                user.Pose.ClearPose(false); // 주운 게 아니라 던졌으니 등 뒤 배낭으로 손을 가져가지 않는다
            }
        }
    }

    private void EndToss(Vector3 firePoint)
    {
        if (tossedWood != null)
        {
            tossedWood.gameObject.SetActive(false);
        }
        session.AddWood(); // 불에 들어간 순간부터 센 불
        if (TrapImpactEffects.Instance != null)
        {
            TrapImpactEffects.Instance.PlayDust(firePoint, 0.2f, 4);
            TrapImpactEffects.Instance.PlayDebris(firePoint, new Color(1f, 0.62f, 0.25f), 6); // 주황 불티
        }
        AudioDirector.PlaySfx(SfxNames.Pickup, firePoint, 0.6f);
        tossPhase = TossPhase.Settle;
        tossPhaseStart = Time.time;
    }

    private void Update()
    {
        if (user == null)
        {
            Stop();
            return;
        }
        if (tossPhase != TossPhase.None)
        {
            UpdateToss();
        }

        // 시작한 프레임에는 E 누름이 이미 "쉬기 시작"으로 쓰였으니, 다음 프레임부터 "일어나기"로 본다
        if (Time.frameCount > startFrame && user.WasInteractPressedThisFrame)
        {
            Stop();
            return;
        }

        int heal = session.Tick(Time.deltaTime);
        if (heal > 0)
        {
            userHealth.Heal(heal);
        }
        UpdateFireLight();

        if (userHealth.CurrentHealth >= userHealth.MaxHealth)
        {
            PlayerInventory inventory = PlayerInventory.Local;
            if (inventory != null)
            {
                inventory.ShowNotice("camp.rest.done");
            }
            Stop();
        }
    }

    // 맞으면(Damaged) 상호작용이 끊겨서 PlayerInteractor가 불러 준다
    public override void Interrupt(PlayerInteractor who)
    {
        Stop();
    }

    private void Stop()
    {
        if (tossPhase != TossPhase.None)
        {
            // 나무를 던지는 도중에 끊겼다: 날던 나무는 지우고 자세를 푼다 (불은 세지지 않았지만 나무는 이미 가방에서 나왔다)
            tossPhase = TossPhase.None;
            if (tossedWood != null)
            {
                tossedWood.gameObject.SetActive(false);
            }
            if (user != null && user.Pose != null)
            {
                user.Pose.ClearPose(false);
            }
        }
        PlayerInteractor finished = user;
        user = null;
        userHealth = null;
        session.Reset();
        UpdateFireLight();
        enabled = false;
        if (finished != null)
        {
            finished.FinishInteraction(this);
        }
    }

    // 불이 센 동안만 조금 밝게. 켜고 끌 때 값 하나만 바꾸므로 비용이 거의 없다.
    private void UpdateFireLight()
    {
        if (fireLight == null)
        {
            return;
        }
        bool shouldScale = session.IsBoosted;
        if (shouldScale != lightScaled)
        {
            lightScaled = shouldScale;
            fireLight.intensity = shouldScale ? baseLightIntensity * boostedLightScale : baseLightIntensity;
        }
    }
}
