// =============================================================================
// TraderNpc.cs
// 역할: 야영지의 보물 상인 "저울지기". E를 누르면 팔기 창(TraderSellMenu)이 열린다.
//       가만히 서 있지 않고 숨 쉬듯 몸이 오르내리고, 가까이 온 대원 쪽으로 고개를 돌리며,
//       지팡이 끝에 매단 저울이 바람에 흔들린다. 창을 열면 고개를 살짝 숙여 인사한다.
// 붙이는 곳: 저울지기 오브젝트 (야영지 활동 만들기 도구 TraderNpcBuilder가 중간 야영지마다 하나씩 놓는다).
//
// 이 스크립트는 창을 여는 일과 몸짓만 한다. 매입가와 잔액 계산은 서버 역할(RewardAuthority)이 하고, 팔기 창이 요청을 보낸다.
// 몸짓은 PC마다 따로 돈다 (누구를 보는지는 화면 연출일 뿐이라 서로 맞출 필요가 없다).
//
// 성능: 내 대원이 animateRange 밖이면 Update에서 거리만 재고 바로 끝낸다 (Transform 몇 개 회전이 전부라 가볍다).
// =============================================================================
using UnityEngine;

public class TraderNpc : Interactable
{
    [Header("연결 (저울지기 만들기 도구가 채움)")]
    [SerializeField, Tooltip("열 팔기 창")]
    private TraderSellMenu menu;

    [SerializeField, Tooltip("몸통 묶음 (숨 쉬듯 오르내린다)")]
    private Transform body;

    [SerializeField, Tooltip("머리 묶음 (가면·후드·삿갓). 가까운 대원 쪽으로 돈다")]
    private Transform head;

    [SerializeField, Tooltip("지팡이 끝에 매달린 저울 묶음 (매단 점이 기준점). 천천히 흔들린다")]
    private Transform scale;

    [Header("몸짓")]
    [SerializeField, Tooltip("이 거리(m) 안에 내 대원이 있을 때만 몸짓을 계산한다")]
    private float animateRange = 30f;

    [SerializeField, Tooltip("이 거리(m) 안에 들어온 대원 쪽으로 고개를 돌린다")]
    private float lookRange = 7f;

    // 최대값은 TraderBodyLayout.MaxHeadYaw: 더 돌리면 삿갓 방울이 등 뒤 지게를 뚫는다 (2026-12-13 테스트 지적, 자동 테스트가 확인)
    [SerializeField, Range(0f, TraderBodyLayout.MaxHeadYaw), Tooltip("고개를 좌우로 돌리는 최대 각도 (도). 더 크게는 못 한다: 삿갓 방울이 등짐을 뚫는다")]
    private float maxHeadYaw = TraderBodyLayout.MaxHeadYaw;

    [SerializeField, Tooltip("고개가 따라 도는 빠르기 (클수록 빨리)")]
    private float headTurnSpeed = 2.5f;

    [SerializeField, Tooltip("숨 쉴 때 몸이 오르내리는 높이 (m)")]
    private float breatheHeight = TraderBodyLayout.BreatheHeight;

    [SerializeField, Tooltip("숨 한 번 걸리는 시간 (초)")]
    private float breathePeriod = 4.2f;

    [SerializeField, Range(0f, 15f), Tooltip("저울이 흔들리는 각도 (도)")]
    private float scaleSwingAngle = 4f;

    [SerializeField, Tooltip("저울 흔들림 한 번 걸리는 시간 (초)")]
    private float scaleSwingPeriod = 2.8f;

    // 최대값은 TraderBodyLayout.MaxNodAngle: 더 숙이면 가면 아래 끝이 숄(어깨 천)을 뚫는다
    [SerializeField, Range(0f, TraderBodyLayout.MaxNodAngle), Tooltip("창을 열 때 고개를 숙이는 각도 (도, 인사). 더 크게는 못 한다: 가면이 숄을 뚫는다")]
    private float nodAngle = TraderBodyLayout.MaxNodAngle;

    [SerializeField, Tooltip("인사 한 번 걸리는 시간 (초)")]
    private float nodDuration = 0.7f;

    private Vector3 bodyRestPosition;
    private Quaternion headRestRotation;
    private Quaternion scaleRestRotation;
    private float headYaw;        // 지금 고개 각도 (부드럽게 따라간다)
    private float nodTimer = -1f; // 0 이상이면 인사하는 중
    private float timeOffset;     // 야영지마다 흔들림 박자가 같지 않게

    public override string GetPromptKey(PlayerInteractor who)
    {
        if (ExileVoteAuthority.IsLocalPlayerExiled)
        {
            return "interact.camp.exiled"; // 추방된 대원은 거래할 수 없다 (이유를 안내 글자로)
        }
        return "interact.camp.trader";
    }

    public override bool CanInteract(PlayerInteractor who)
    {
        // 큰 유물을 안고 있으면 손이 없다 (보급 상자와 같다)
        return who.CarriedRelic == null && menu != null;
    }

    private void Awake()
    {
        if (body != null) bodyRestPosition = body.localPosition;
        if (head != null) headRestRotation = head.localRotation;
        if (scale != null) scaleRestRotation = scale.localRotation;
        // 자리(위치)로 박자를 정해서 PC마다 같고, 야영지마다는 다르게 한다 (Random을 쓰지 않는다)
        timeOffset = Mathf.Abs(transform.position.x * 0.37f + transform.position.z * 0.61f) % 10f;
    }

    public override void BeginInteraction(PlayerInteractor who)
    {
        // 창을 열면 캐릭터 조작이 잠기므로 상호작용 자체는 바로 끝낸다 (창이 열린 동안 E가 다시 눌리지 않는다)
        who.FinishInteraction(this);
        if (ExileVoteAuthority.IsLocalPlayerExiled)
        {
            // 추방된 "길 잃은 자"는 야영지 시설을 쓸 수 없다 (안내만 하고 끝낸다)
            if (PlayerInventory.Local != null)
            {
                PlayerInventory.Local.ShowNotice("exile.camp.denied");
            }
            return;
        }
        if (menu.Open())
        {
            nodTimer = 0f; // 고개 숙여 인사
            AudioDirector.PlaySfx(SfxNames.Coin, transform.position, 0.45f); // 허리춤 추가 짤랑인다
        }
    }

    private void Update()
    {
        PlayerInventory local = PlayerInventory.Local;
        if (local == null)
        {
            return;
        }
        Vector3 toPlayer = local.transform.position - transform.position;
        float sqrDistance = toPlayer.sqrMagnitude;
        if (sqrDistance > animateRange * animateRange)
        {
            return; // 멀리 있으면 아무도 안 본다: 계산하지 않는다
        }
        float time = Time.time + timeOffset;

        // 숨쉬기: 몸통이 아주 조금 오르내린다
        if (body != null)
        {
            float breathe = Mathf.Sin(time * (2f * Mathf.PI / breathePeriod)) * breatheHeight;
            body.localPosition = bodyRestPosition + new Vector3(0f, breathe, 0f);
        }

        // 저울: 매단 점을 축으로 천천히 흔들린다 (두 박자를 섞어 기계처럼 똑같이 흔들리지 않게)
        if (scale != null)
        {
            float phase = time * (2f * Mathf.PI / scaleSwingPeriod);
            float swing = (Mathf.Sin(phase) + 0.35f * Mathf.Sin(phase * 1.7f + 1.3f)) * scaleSwingAngle / 1.35f;
            scale.localRotation = scaleRestRotation * Quaternion.Euler(0f, 0f, swing);
        }

        if (head != null)
        {
            UpdateHead(toPlayer, sqrDistance);
        }
    }

    // 고개: 가까운 대원 쪽으로 돌린다 (몸 정면 기준 좌우 각도만, 최대 maxHeadYaw). 인사 중에는 앞으로 숙인다.
    private void UpdateHead(Vector3 toPlayer, float sqrDistance)
    {
        float targetYaw = 0f;
        if (sqrDistance < lookRange * lookRange)
        {
            Vector3 local = transform.InverseTransformDirection(toPlayer);
            targetYaw = Mathf.Clamp(Mathf.Atan2(local.x, local.z) * Mathf.Rad2Deg, -maxHeadYaw, maxHeadYaw);
        }
        // 지수 따라가기: 프레임 속도와 상관없이 같은 빠르기로 다가간다
        headYaw = Mathf.Lerp(headYaw, targetYaw, 1f - Mathf.Exp(-headTurnSpeed * Time.deltaTime));

        float nod = 0f;
        if (nodTimer >= 0f)
        {
            nodTimer += Time.deltaTime;
            float t = nodTimer / nodDuration;
            nod = Mathf.Sin(Mathf.Clamp01(t) * Mathf.PI) * nodAngle; // 숙였다가 돌아온다
            if (t >= 1f)
            {
                nodTimer = -1f;
            }
        }
        head.localRotation = headRestRotation * Quaternion.Euler(nod, headYaw, 0f);
    }
}
