// =============================================================================
// ExplorerJournal.cs
// 역할: 앞서 협곡에 들어온 탐험가가 남긴 기록(일지, 쪽지). E를 누르면 손을 뻗어 집어 들고, 화면에 그 글을 펼친다.
//       이야기(왜 가면을 쓰나, 태양의 가면, 협곡이 보여 주는 것)는 시작 화면이 아니라 이런 기록으로 조금씩 알게 된다.
// 붙이는 곳: 탐험가 자리(펼친 일지 + 떨어진 가면 + 짐) 오브젝트의 맨 위. 이야기 소품 만들기 도구(StoryPropBuilder)가 놓는다.
//
// 기록은 사람마다 자기 화면에서만 펼친다 (숨긴 정보가 아니라서 서버를 거치지 않는다).
// 한 번 읽은 기록은 진행 파일(progress.json)에 남아, 다음 판에는 안내가 "다시 읽기"로 바뀐다.
// =============================================================================
using UnityEngine;

public class ExplorerJournal : Interactable
{
    [Header("연결 (이야기 소품 만들기 도구가 채움)")]
    [SerializeField, Tooltip("기록 번호. 번역표 키 journal.<번호>.title / journal.<번호>.body 를 쓴다. 한 번 정하면 바꾸지 않는다 (저장 파일이 기억한다)")]
    private string journalId = "haran1";

    [SerializeField, Tooltip("글을 펼쳐 보여 줄 화면")]
    private JournalNoteView noteView;

    [SerializeField, Tooltip("손이 닿는 곳 (펼친 일지 위)")]
    private Transform pageSpot;

    [Header("동작")]
    [SerializeField, Min(0.1f), Tooltip("손을 뻗어 집어 드는 시간 (초). 이 동안 제자리에 선다")]
    private float pickUpSeconds = 0.55f;

    private PlayerInteractor user;
    private float finishTime;

    public string JournalId => journalId;

    private void Awake()
    {
        enabled = false; // 집어 드는 동안만 Update가 돈다
    }

    public override string GetPromptKey(PlayerInteractor who)
    {
        return ExpeditionProgressStore.Current.HasReadJournal(journalId) ? "interact.journal.reread" : "interact.journal.read";
    }

    public override bool CanInteract(PlayerInteractor who)
    {
        // 짐을 안고 있으면 손이 없다. 글을 펼쳐 둔 동안(또는 막 닫은 순간)에는 다시 집지 않는다
        // (닫는 E와 여는 E가 같은 키라, 닫자마자 다시 열리지 않게).
        // 추방 투표 중에는 펼치지 않는다: 기록 종이가 화면 위쪽 투표 띠를 가린다 (투표에 집중할 시간이기도 하다).
        return who.CarriedRelic == null && (noteView == null || !noteView.BlocksReopen) && !ExileVoteAuthority.IsAnyVoteOpen;
    }

    public override void BeginInteraction(PlayerInteractor who)
    {
        user = who;
        finishTime = Time.time + pickUpSeconds;
        Transform target = pageSpot != null ? pageSpot : transform;
        who.BeginAction(false, Vector3.zero, target.position);
        if (who.Pose != null)
        {
            who.Pose.SetPose(ActionPoseKind.OneHandReach, target); // 몸을 숙여 한 손으로 일지를 집는다
        }
        enabled = true;
    }

    private void Update()
    {
        if (user == null || Time.time < finishTime)
        {
            return;
        }
        PlayerInteractor reader = user;
        Finish();
        if (noteView != null)
        {
            noteView.Open(this, reader);
        }
    }

    public override void Interrupt(PlayerInteractor who)
    {
        Finish(); // 맞으면 집다 말고 손을 거둔다 (글은 펼치지 않는다)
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
}
