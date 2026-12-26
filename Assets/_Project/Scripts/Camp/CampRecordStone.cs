// =============================================================================
// CampRecordStone.cs
// 역할: 야영지 기록 돌. E를 누를 때마다 돌에 표시를 하나 새긴다 (동그라미 → 세모 → 가위표 → 마름모 → 지움 → …).
//       표시는 파일(camp-marks.json)에 저장되어, 판이 끝난 뒤 다음 판에 같은 야영지에 오면 그대로 보인다.
//       "이 길은 위험했다", "여기 보물이 있었다" 같은 내 기록을 남기는 용도다 (뜻은 내가 정한다).
// 붙이는 곳: 기록 돌 오브젝트 (야영지 활동 만들기 도구가 중간 야영지 두 곳에 놓는다).
//
// 표시는 내 PC 파일에만 있다. 멀티에서 친구의 돌에는 친구 자신의 기록이 보인다 (남의 기록과 섞이지 않는다).
// 표시 모양 오브젝트는 만들기 도구가 돌 앞면에 네 가지를 미리 만들어 두고, 여기서는 켜고 끄기만 한다 (새로 만들지 않는다).
// =============================================================================
using UnityEngine;

public class CampRecordStone : Interactable
{
    [Header("연결 (야영지 활동 만들기 도구가 채움)")]
    [SerializeField, Tooltip("이 돌의 번호. 저장 파일에서 돌을 구분한다. 야영지마다 달라야 하고 한 번 정하면 바꾸지 않는다")]
    private int stoneId;

    [SerializeField, Tooltip("새긴 표시 모양들. 순서대로 1번(동그라미), 2번(세모), 3번(가위표), 4번(마름모)")]
    private GameObject[] markShapes;

    [SerializeField, Tooltip("새기는 손이 닿는 곳 (돌 앞면)")]
    private Transform carveSpot;

    [Header("동작")]
    [SerializeField, Min(0.1f), Tooltip("표시를 새기는 시간 (초). 이 동안 제자리에 선다")]
    private float carveSeconds = 0.9f;

    private int currentMark;
    private PlayerInteractor user;
    private float finishTime;

    public int StoneId => stoneId;

    private void Awake()
    {
    }

    private void Start()
    {
        // Update는 필요할 때만 돈다. 꺼 두는 일은 Awake가 아니라 여기서 한다:
        // Awake에서 끄면 Unity가 Start를 켜질 때까지 부르지 않아, 아래 알림 등록·번호 등록이 영영 안 됐다 (2026-12-13 테스트: 획득 카드·상자 금액 안 뜸).
        enabled = false;
        // 지난 판에 새긴 표시를 보여 준다
        currentMark = CampMarkStore.GetMark(stoneId);
        ShowMark(currentMark);
    }

    public override string GetPromptKey(PlayerInteractor who)
    {
        // 표시가 없으면 "새기기", 있으면 "바꾸기"로 안내한다 (마지막 순서에서는 지워진다)
        return currentMark == 0 ? "interact.camp.markNew" : "interact.camp.markChange";
    }

    public override bool CanInteract(PlayerInteractor who)
    {
        return who.CarriedRelic == null;
    }

    public override void BeginInteraction(PlayerInteractor who)
    {
        user = who;
        finishTime = Time.time + carveSeconds;
        Transform target = carveSpot != null ? carveSpot : transform;
        who.BeginAction(false, Vector3.zero, target.position);
        if (who.Pose != null)
        {
            who.Pose.SetPose(ActionPoseKind.OneHandReach, target); // 돌 앞면에 손을 뻗어 긁는다
        }
        enabled = true;
    }

    private void Update()
    {
        if (user == null || Time.time < finishTime)
        {
            return;
        }
        // 다 새겼다: 다음 표시로 바꾸고 파일에 저장한다. 도중에 맞아서 끊기면(Interrupt) 바뀌지 않는다.
        currentMark = CampMarkRules.NextMark(currentMark);
        CampMarkStore.SetMark(stoneId, currentMark);
        ShowMark(currentMark);

        PlayerInventory inventory = PlayerInventory.Local;
        if (inventory != null)
        {
            inventory.ShowNotice(currentMark == 0 ? "camp.mark.erased" : "camp.mark.carved");
        }
        Finish();
    }

    public override void Interrupt(PlayerInteractor who)
    {
        Finish();
    }

    private void Finish()
    {
        PlayerInteractor finished = user;
        user = null;
        enabled = false;
        if (finished != null)
        {
            if (finished.Pose != null)
            {
                finished.Pose.ClearPose();
            }
            finished.FinishInteraction(this);
        }
    }

    private void ShowMark(int mark)
    {
        if (markShapes == null)
        {
            return;
        }
        for (int i = 0; i < markShapes.Length; i++)
        {
            if (markShapes[i] != null)
            {
                markShapes[i].SetActive(i + 1 == mark);
            }
        }
    }
}
