// =============================================================================
// FirstTimeHints.cs
// 역할: "해 보며 배우는" 첫 구간의 상황 안내. 조작법을 처음부터 하나하나 설명하지 않고,
//       그 일이 처음 생긴 순간에만 한 줄을 띄운다. 한 번 띄운 안내는 다시 나오지 않는다 (진행 저장 seenHintIds).
//   - 걷기: 첫 장면이 끝나고 10초 동안 거의 움직이지 않았을 때만
//   - 점프: 앞으로 가려는데 낮은 턱에 막혀 서 있을 때
//   - 달리기: 12초쯤 걷기만 했을 때
//   - 가방: 처음 무언가를 주웠을 때
//   - 사다리: 처음 사다리에 붙었을 때
//   - 유물: 처음 유물을 안았을 때
//   - 함정: 처음 함정에 걸렸을 때 (숨은 함정을 알아보는 법)
//   - 신기루: 처음 신기루(가짜)가 내 손에서 흩어졌을 때 ("다른 사람 눈에는 없었을지도" = 서로 확인하게)
//   - 빛먹이 무리: 처음 무리가 가까이에서 몰려오기 시작할 때 (랜턴 키로 랜턴을 넣으면 숨을 수 있다)
//     테스트 지적 (2026-12-13): "돌에서 튀어나오는 파리는 대처 방법이 뭐야". 물리고 랜턴이 꺼진 뒤에야 안내가 떠서
//     (monster.lanternOut) 처음엔 무엇을 해야 할지 몰랐다. 닿기 전에 한 번 알려 준다.
//   (어두운 곳의 랜턴 안내, 상자·울타리의 E 안내는 이미 그 물체가 띄운다)
// 붙이는 곳: 플레이어 오브젝트 (이야기 소품 만들기 도구가 붙이고 칸을 채운다).
//
// 성능: 매 프레임 숫자 몇 개만 본다. 광선은 "막힌 것 같을 때"만 0.25초마다 두 번 쏜다. 글은 띄울 때만 만든다.
// 멀티: 각자 자기 화면의 안내다. 숨긴 정보는 쓰지 않는다 (신기루 안내도 내가 직접 만진 결과일 때만).
// =============================================================================
using UnityEngine;
using UnityEngine.InputSystem;

public class FirstTimeHints : MonoBehaviour
{
    [Header("연결 (만들기 도구가 채움)")]
    [SerializeField, Tooltip("안내를 띄울 화면")]
    private TutorialHintView view;
    [SerializeField, Tooltip("처음 신기루가 흩어진 순간을 알려 주는 환각 화면")]
    private HallucinationView hallucinationView;
    [SerializeField, Tooltip("씬의 모든 진짜 함정 (내가 걸렸는지 본다)")]
    private Trap[] traps = new Trap[0];

    [Header("조건")]
    [SerializeField, Tooltip("첫 장면이 끝난 뒤 이 시간(초) 동안 1m도 안 움직이면 걷기 안내")]
    private float idleSecondsForMoveHint = 10f;
    [SerializeField, Tooltip("앞으로 가려는데 이 시간(초) 넘게 막혀 있으면 점프 안내")]
    private float blockedSecondsForJumpHint = 0.8f;
    [SerializeField, Tooltip("이 시간(초) 동안 걷기만 하면 달리기 안내")]
    private float walkSecondsForSprintHint = 12f;
    [SerializeField, Tooltip("함정이 이 거리(미터) 안에서 터지면 '내가 걸렸다'로 본다")]
    private float trapVictimRadius = 2f;

    [SerializeField, Tooltip("포자 구름 안내를 띄우는 거리 (미터). 포자 구름 반지름보다 조금 크게")]
    private float sporeHintRadius = 3f;
    [SerializeField, Tooltip("빛먹이 무리가 이 거리(미터) 안에서 몰려오기 시작하면 랜턴 들기 안내")]
    private float swarmHintRadius = 18f;

    private PlayerMovement movement;
    private PlayerHealth health;
    private PlayerInteractor interactor;
    private PlayerInventory inventory;
    private CharacterController body;
    private InputAction moveAction;
    private InputAction sprintAction;
    private string jumpKey = "Space";
    private string sprintKey = "Shift";

    private bool started;
    private float startTime;
    private Vector3 startPosition;
    private float blockedSince = -1f;
    private float nextBlockProbe;
    private float walkedSeconds;

    private void Start()
    {
        movement = GetComponent<PlayerMovement>();
        health = GetComponent<PlayerHealth>();
        interactor = GetComponent<PlayerInteractor>();
        inventory = GetComponent<PlayerInventory>();
        body = GetComponent<CharacterController>();
        InputActionAsset actions = InputSystem.actions;
        if (actions != null)
        {
            moveAction = actions.FindAction("Player/Move");
            sprintAction = actions.FindAction("Player/Sprint");
            InputAction jump = actions.FindAction("Player/Jump");
            if (jump != null) jumpKey = jump.GetBindingDisplayString(InputBinding.MaskByGroup("Keyboard&Mouse"));
            if (sprintAction != null) sprintKey = sprintAction.GetBindingDisplayString(InputBinding.MaskByGroup("Keyboard&Mouse"));
        }
        if (inventory != null) inventory.PickupCardRaised += OnPickupCard;
        if (hallucinationView != null) hallucinationView.LocalTouchResolved += OnPhantomTouched;
        for (int i = 0; i < traps.Length; i++)
        {
            if (traps[i] != null) traps[i].Triggered += OnTrapTriggered;
        }
        MonsterView.LocalActStarted += OnMonsterActStarted;
    }

    private void OnDestroy()
    {
        if (inventory != null) inventory.PickupCardRaised -= OnPickupCard;
        if (hallucinationView != null) hallucinationView.LocalTouchResolved -= OnPhantomTouched;
        for (int i = 0; i < traps.Length; i++)
        {
            if (traps[i] != null) traps[i].Triggered -= OnTrapTriggered;
        }
        MonsterView.LocalActStarted -= OnMonsterActStarted; // 정적 알림이라 꼭 끊는다 (씬을 다시 열면 죽은 대상을 부른다)
    }

    private void Update()
    {
        // 첫 장면(가면 쓰기)이 도는 동안에는 아무 안내도 띄우지 않는다. 장면이 끝나면 openingSeen이 켜진다
        if (!ExpeditionProgressStore.Current.openingSeen || movement == null || (health != null && health.IsDead))
        {
            return;
        }
        if (!started)
        {
            started = true;
            startTime = Time.time;
            startPosition = transform.position;
        }

        Vector2 input = moveAction != null ? moveAction.ReadValue<Vector2>() : Vector2.zero;
        bool wantsToMove = input.sqrMagnitude > 0.25f;

        // 걷기: 오래 가만히 서 있을 때만 (대부분은 알아서 움직여서 이 안내를 볼 일이 없다)
        if (Time.time - startTime > idleSecondsForMoveHint && (transform.position - startPosition).sqrMagnitude < 1f)
        {
            Try("move", "tutorial.move", null);
        }

        // 점프: 앞으로 가려는데 거의 못 움직이고, 앞 무릎 높이에 턱이 있고 머리 높이는 비었을 때
        if (wantsToMove && movement.IsGrounded && !movement.IsClimbing && movement.HorizontalSpeed < movement.WalkSpeed * 0.25f)
        {
            if (blockedSince < 0f)
            {
                blockedSince = Time.time;
            }
            else if (Time.time - blockedSince > blockedSecondsForJumpHint && Time.time >= nextBlockProbe)
            {
                nextBlockProbe = Time.time + 0.25f;
                if (IsLowLedgeAhead())
                {
                    Try("jump", "tutorial.jump", jumpKey);
                }
            }
        }
        else
        {
            blockedSince = -1f;
        }

        // 달리기: 땅에서 걷기만 한 시간을 모은다
        bool sprinting = sprintAction != null && sprintAction.IsPressed();
        if (wantsToMove && movement.IsGrounded && !sprinting)
        {
            walkedSeconds += Time.deltaTime;
            if (walkedSeconds > walkSecondsForSprintHint)
            {
                Try("sprint", "tutorial.sprint", sprintKey);
            }
        }

        if (movement.IsClimbing)
        {
            Try("ladder", "tutorial.ladder", jumpKey);
        }
        if (interactor != null && interactor.CarriedRelic != null)
        {
            Try("relic", "tutorial.relic", null);
        }
    }

    // 무릎 높이(발 + 0.35m)에 0.9m 안쪽으로 무언가 있고, 머리 높이(발 + 1.7m)는 비었으면 "넘을 수 있는 턱"
    private bool IsLowLedgeAhead()
    {
        Vector3 forward = transform.forward;
        float feet = body != null ? body.bounds.min.y : transform.position.y - 1f;
        Vector3 knee = new Vector3(transform.position.x, feet + 0.35f, transform.position.z);
        Vector3 head = new Vector3(transform.position.x, feet + 1.7f, transform.position.z);
        float reach = (body != null ? body.radius : 0.5f) + 0.9f;
        return Physics.Raycast(knee, forward, reach, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore)
            && !Physics.Raycast(head, forward, reach, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
    }

    private void OnPickupCard(string title, string description, Color color)
    {
        Try("inventory", "tutorial.inventory", null);
    }

    private void OnPhantomTouched(SightingTouchResult result)
    {
        if (result == SightingTouchResult.Dispel || result == SightingTouchResult.MirageTrap)
        {
            Try("phantom", "tutorial.phantom", null);
        }
    }

    private void OnTrapTriggered(Trap trap, Vector3 victimPosition)
    {
        // 포자 버섯: 밟은 사람이 아니어도 구름 안에 있으면 느려진다. 구름 반지름(2.4m)보다 조금 넓게 본다.
        // 무슨 일이 일어났는지(느려지고 시야가 가려진다)만 알리고, 어떻게 이용하는지는 적지 않는다 (직접 알아내게)
        if (trap.Kind == TrapKind.SporePuff)
        {
            if ((trap.transform.position - transform.position).sqrMagnitude < sporeHintRadius * sporeHintRadius)
            {
                Try("spore", "tutorial.spore", null);
            }
            return;
        }
        if ((victimPosition - transform.position).sqrMagnitude < trapVictimRadius * trapVictimRadius)
        {
            Try("trap", "tutorial.trap", null);
        }
    }

    private void OnMonsterActStarted(MonsterKind kind, Vector3 position)
    {
        if (kind != MonsterKind.LightEaters || (health != null && health.IsDead))
        {
            return;
        }
        if ((position - transform.position).sqrMagnitude < swarmHintRadius * swarmHintRadius)
        {
            Try("swarm", "tutorial.swarm", null); // 무엇이 오는지만 알린다. 피하는 법은 적지 않는다 (직접 알아내게)
        }
    }

    // 처음이면 저장하고 띄운다. 이미 본 안내는 아무 일도 하지 않는다
    private void Try(string hintId, string key, string keyName)
    {
        ExpeditionProgressSave progress = ExpeditionProgressStore.Current;
        if (progress.HasSeenHint(hintId) || view == null)
        {
            return;
        }
        progress.MarkHintSeen(hintId);
        ExpeditionProgressStore.Save(); // 안내 한 줄에 한 번, 판 전체에서 몇 번뿐이라 바로 저장한다
        string text = Localization.Get(key);
        view.Show(keyName != null ? string.Format(text, keyName) : text);
    }
}
