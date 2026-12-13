// =============================================================================
// JournalNoteView.cs
// 역할: 탐험가 기록(ExplorerJournal)을 읽을 때 화면 가운데 위쪽에 낡은 종이 한 장을 펼쳐 제목과 글을 보여 준다.
//       처음 읽은 기록이면 "새 탐험가 기록 (3/6)"을 알린다.
// 붙이는 곳: HUD 캔버스 오브젝트. 종이 판과 글자들을 연결한다 (이야기 소품 만들기 도구가 만든다).
//
// 닫는 법 (조작을 따로 가르치지 않아도 되게): E를 다시 누르거나, 그냥 걸어가거나(몇 걸음), 맞거나 쓰러지면 닫힌다.
// 읽는 동안에도 움직일 수 있다. 협동 게임이라 글을 읽는 동안 몸이 묶이면 친구를 기다리게 한다.
//
// 글자 겹침 (CLAUDE.md 9번): 종이는 화면 가운데 위(바닥에서 500~900)라서 아래쪽 획득 카드(390~500)·안내 글(320)과,
//   위쪽 목표 줄(화면 위 8~48)과 겹치지 않는다. 글은 칸 안에서 크기가 자동으로 줄어든다.
// 눈 피로: 종이는 바랜 누런색, 글은 진한 갈색 (대비를 낮게). 천천히 나타나고 깜빡이지 않는다.
// 성능: 종이가 펼쳐져 있는 동안만 Update가 돈다. 매 프레임 새 메모리를 만들지 않는다.
// =============================================================================
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

public class JournalNoteView : MonoBehaviour
{
    [Header("연결 (만들기 도구가 채움)")]
    [SerializeField, Tooltip("종이 판 전체. 안 쓸 때는 꺼 둔다")]
    private GameObject paperRoot;
    [SerializeField, Tooltip("종이 판의 CanvasGroup (나타날 때 투명도를 바꾼다)")]
    private CanvasGroup paperGroup;
    [SerializeField, Tooltip("제목 글자 (누가 언제 쓴 기록인지)")]
    private Text titleText;
    [SerializeField, Tooltip("본문 글자")]
    private Text bodyText;
    [SerializeField, Tooltip("아래 작은 글자: [E] 닫기")]
    private Text footerText;
    [SerializeField, Tooltip("이 맵에 있는 모든 기록 번호. 몇 개를 읽었는지 세는 데 쓴다")]
    private string[] journalIdsInMap = new string[0];

    [Header("동작")]
    [SerializeField, Min(0.5f), Tooltip("펼친 자리에서 이만큼(미터) 걸어가면 종이를 접는다")]
    private float closeDistance = 2.5f;
    [SerializeField, Min(0.05f), Tooltip("종이가 나타나는 시간 (초)")]
    private float fadeInSeconds = 0.25f;

    private PlayerInteractor reader;
    private PlayerHealth readerHealth;
    private Vector3 openPosition;
    private float openTime;
    private int openFrame;
    private int closedFrame = -10;
    private InputAction interactAction;

    /// <summary>펼쳐져 있거나 방금 닫혔으면 true. 닫는 E에 기록이 다시 열리지 않게 ExplorerJournal이 읽는다.</summary>
    public bool BlocksReopen => paperRoot.activeSelf || Time.frameCount <= closedFrame + 1;

    private void Awake()
    {
        interactAction = InputSystem.actions != null ? InputSystem.actions.FindAction("Player/Interact") : null;
        paperRoot.SetActive(false);
        enabled = false;
    }

    /// <summary>기록을 펼친다. 처음 읽은 기록이면 진행 파일에 적고 "새 기록"을 알린다.</summary>
    public void Open(ExplorerJournal journal, PlayerInteractor who)
    {
        string id = journal.JournalId;
        titleText.text = Localization.Get("journal." + id + ".title");
        bodyText.text = Localization.Get("journal." + id + ".body");
        string keyName = interactAction != null
            ? interactAction.GetBindingDisplayString(InputBinding.MaskByGroup("Keyboard&Mouse"))
            : "E";
        footerText.text = string.Format(Localization.Get("journal.close"), keyName);

        CloseHealthLink();
        reader = who;
        readerHealth = who != null ? who.GetComponent<PlayerHealth>() : null;
        if (readerHealth != null)
        {
            readerHealth.Damaged += OnReaderDamaged;
        }
        openPosition = who != null ? who.transform.position : Vector3.zero;
        openTime = Time.time;
        openFrame = Time.frameCount;
        if (paperGroup != null)
        {
            paperGroup.alpha = 0f;
        }
        paperRoot.SetActive(true);
        enabled = true;

        ExpeditionProgressSave progress = ExpeditionProgressStore.Current;
        if (progress.MarkJournalRead(id))
        {
            ExpeditionProgressStore.Save(); // 작은 파일이고 기록을 처음 읽을 때 한 번뿐이라 바로 저장한다
            PlayerInventory inventory = PlayerInventory.Local;
            if (inventory != null)
            {
                inventory.ShowNotice("journal.new", CountReadInMap(progress), journalIdsInMap.Length);
            }
        }
    }

    private void Update()
    {
        if (paperGroup != null && paperGroup.alpha < 1f)
        {
            paperGroup.alpha = Mathf.Clamp01((Time.time - openTime) / fadeInSeconds);
        }
        if (reader == null)
        {
            Close();
            return;
        }
        // 연 프레임의 E는 여는 E라서 건너뛴다
        bool pressedAgain = Time.frameCount > openFrame && interactAction != null && interactAction.WasPressedThisFrame();
        Vector3 moved = reader.transform.position - openPosition;
        moved.y = 0f;
        bool walkedAway = moved.sqrMagnitude > closeDistance * closeDistance;
        bool down = readerHealth != null && readerHealth.IsDead;
        // 읽는 중에 추방 투표가 열리면 접는다 (종이가 위쪽 투표 띠를 가리지 않게)
        if (pressedAgain || walkedAway || down || ExileVoteAuthority.IsAnyVoteOpen)
        {
            Close();
        }
    }

    private void OnReaderDamaged(DamageInfo info)
    {
        Close();
    }

    private void Close()
    {
        CloseHealthLink();
        reader = null;
        paperRoot.SetActive(false);
        closedFrame = Time.frameCount;
        enabled = false;
    }

    private void CloseHealthLink()
    {
        if (readerHealth != null)
        {
            readerHealth.Damaged -= OnReaderDamaged;
            readerHealth = null;
        }
    }

    private void OnDestroy()
    {
        CloseHealthLink();
    }

    // 이 맵의 기록 중 지금까지(지난 판 포함) 읽은 수
    private int CountReadInMap(ExpeditionProgressSave progress)
    {
        int count = 0;
        for (int i = 0; i < journalIdsInMap.Length; i++)
        {
            if (progress.HasReadJournal(journalIdsInMap[i]))
            {
                count++;
            }
        }
        return count;
    }
}
