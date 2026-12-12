// =============================================================================
// BreakableFence.cs
// 역할: 낡아서 썩은 나무 울타리. E를 길게 눌러(약 2초) 발로 차고 비틀어 부순다.
//       부순 사람은 나무 조각을 얻는다 (가방에 들어가고, 캠프 모닥불에서 쓴다: 아이템 창 작업).
// 붙이는 곳: 울타리 가운데의 오브젝트 (맵 빌더가 만든다).
//
// 부서졌는지와 나무 조각 개수는 FenceDirector(혼자 하기·방장 PC)가 정한다. 이 PC는 "다 부쉈어요"만 알린다.
// =============================================================================
using UnityEngine;

public class BreakableFence : FenceGimmick
{
    [SerializeField, Tooltip("부수는 데 걸리는 초 (E를 누르고 있는 시간)")]
    private float breakSeconds = 2f;

    [SerializeField, Tooltip("부수는 동안 울타리가 흔들리는 세기 (도). 0이면 흔들리지 않는다")]
    private float shakeAngle = 3f;

    [SerializeField, Tooltip("흔들리는 판 (닫힌 모양의 울타리 판)")]
    private Transform shakingPanel;

    private Quaternion panelRestRotation;

    public override bool GivesWood => true;

    private void Start()
    {
        if (shakingPanel != null)
        {
            panelRestRotation = shakingPanel.localRotation;
        }
    }

    // 누르는 동안: 팔을 벌려 균형을 잡고 발로 걷어찬다
    protected override ActionPoseKind HoldPose => ActionPoseKind.KickBreak;

    public override string GetPromptKey(PlayerInteractor who)
    {
        return "interact.breakFence";
    }

    public override bool CanInteract(PlayerInteractor who)
    {
        return !IsOpen && who.CarriedRelic == null;
    }

    public override float Progress01 => Actor != null ? Mathf.Clamp01(HoldTime / breakSeconds) : -1f;

    public override void BeginInteraction(PlayerInteractor who)
    {
        BeginHold(who);
    }

    private void Update()
    {
        if (!TickHold(Time.deltaTime))
        {
            RestPanel();
            EndHold();
            return;
        }
        // 차고 비트는 느낌: 진행할수록 조금씩 더 크게 흔들린다 (사인 곡선, 깜빡임 없는 부드러운 움직임)
        if (shakingPanel != null && shakeAngle > 0f)
        {
            float angle = Mathf.Sin(HoldTime * 18f) * shakeAngle * Mathf.Clamp01(HoldTime / breakSeconds);
            shakingPanel.localRotation = panelRestRotation * Quaternion.Euler(angle, 0f, 0f);
        }
        if (HoldTime >= breakSeconds)
        {
            RestPanel();
            EndHold();
            Director.RequestOpen(FenceId);
        }
    }

    protected override void OnHoldCancelled()
    {
        RestPanel();
    }

    // 판을 처음부터 다시 할 때: 주워 간 나무 조각을 다시 놓는다 (부서진 모양 안에 들어 있어 울타리가 다시 부서지면 보인다).
    // 리셋 때 한 번만 도는 코드라 GetComponentsInChildren을 써도 된다 (매 프레임 아님).
    protected override void OnReset()
    {
        WoodPiecePickup[] pieces = GetComponentsInChildren<WoodPiecePickup>(true);
        for (int i = 0; i < pieces.Length; i++)
        {
            pieces[i].gameObject.SetActive(true);
        }
    }

    private void RestPanel()
    {
        if (shakingPanel != null)
        {
            shakingPanel.localRotation = panelRestRotation;
        }
    }
}
