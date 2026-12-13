// =============================================================================
// PlayerInteractor.cs
// 역할: 플레이어가 E키로 주변 물체(보석, 상자, 유물)와 상호작용하게 한다.
//       가까운 물체를 골라 안내를 띄우고, 행동 중에는 제자리에 세우고 그 물체 쪽을 보게 한다.
// 붙이는 곳: 플레이어 오브젝트 (PlayerMovement, PlayerHealth와 같이). 연결 칸은 맵 빌더가 채운다.
//
// 성능:
//   - 가까운 물체 찾기는 매 프레임이 아니라 0.1초마다 한다. 물체 목록은 맵 빌더가 미리 넣어 준 배열이라
//     물리 검사(OverlapSphere)나 GetComponent가 필요 없다.
//   - 목록이 수백 개로 늘면 지역별로 나누거나 칸(grid)으로 묶는다.
//
// 맞으면(Damaged) 하던 행동이 끊기고, 들고 있던 짐을 떨어뜨린다. 쓰러지면(Died) 마찬가지.
// =============================================================================
using UnityEngine;
using UnityEngine.InputSystem;

[RequireComponent(typeof(PlayerMovement))]
public class PlayerInteractor : MonoBehaviour
{
    [Header("연결 (맵 빌더가 채움)")]
    [SerializeField, Tooltip("이 지역에서 상호작용할 수 있는 물체들. 꺼진 물체는 건너뛴다")]
    private Interactable[] candidates;

    [SerializeField, Tooltip("손 자세를 만드는 스크립트 (Visual에 붙어 있다)")]
    private CharacterActionPose actionPose;

    [SerializeField, Tooltip("무거운 짐을 안는 자리 (플레이어 가슴 앞의 빈 오브젝트)")]
    private Transform carryAnchor;

    [Header("고르기")]
    [SerializeField, Tooltip("가까운 물체를 다시 고르는 간격 (초). 작을수록 반응이 빠르지만 조금 더 계산한다")]
    private float scanInterval = 0.1f;

    [SerializeField, Tooltip("등 뒤에 있는 물체를 덜 고르게 하는 정도. 클수록 바라보는 쪽을 우선한다 (조준 고르기를 끈 때만 쓴다)")]
    private float facingPreference = 0.6f;

    [SerializeField, Tooltip("켜면 손이 닿는 물체 중 화면 가운데(조준점)로 보고 있는 것만 고른다. 끄면 예전처럼 몸 앞 가까운 것을 고른다 (기능 스위치)")]
    private bool useAimSelection = true;

    [SerializeField, Tooltip("멀수록 조준을 조금 너그럽게 봐주는 각도 (도). 시선이 물체 조준 범위에서 이 각도만큼 벗어나도 고른다")]
    private float aimSlackDegrees = 6f;

    private Transform aimCamera;
    private float aimSlackTan;

    [Header("행동 중")]
    [SerializeField, Tooltip("행동 위치로 발을 옮기는 빠르기 (초당 미터)")]
    private float approachSpeed = 2.5f;

    [SerializeField, Tooltip("물체 쪽으로 몸을 돌리는 빠르기")]
    private float faceTurnSpeed = 10f;

    [SerializeField, Tooltip("플레이어 번호. 혼자 하는 프로토타입은 0. 멀티에서는 서버가 정해 준다")]
    private int playerId = 0;

    private PlayerMovement movement;
    private PlayerHealth health;
    private CharacterController controller;
    private InputAction interactAction;

    private Interactable focused;     // 안내가 떠 있는 물체
    private Interactable active;      // 지금 행동 중인 물체
    private float nextScanTime;

    // 행동 위치로 발 옮기기 / 바라보기
    private bool hasStandPoint;
    private Vector3 standPoint;
    private bool hasLookPoint;
    private Vector3 lookPoint;

    public int PlayerId => playerId;
    public PlayerMovement Movement => movement;
    public CharacterActionPose Pose => actionPose;
    public Transform CarryAnchor => carryAnchor;
    public Interactable Focused => focused;
    public Interactable Active => active;

    /// <summary>지금 안고 있는 무거운 유물. 없으면 null. HeavyRelic이 직접 넣고 뺀다.</summary>
    public HeavyRelic CarriedRelic { get; set; }

    /// <summary>지금 동료와 함께 들고 있는 협동 석상 (CoopStatue가 넣고 뺀다). 없으면 null. 들고 있는 동안 E는 "내려놓기"다.</summary>
    public CoopStatue CarriedStatue { get; set; }

    /// <summary>지금 손에 들고 있는 보물 (HeldLoot가 같은 플레이어 오브젝트에 있으면). 없으면 null. 들고 있는 동안 E는 "가방에 넣기"다.</summary>
    public HeldLoot HeldLoot { get; set; }

    /// <summary>던지는 돌 (같은 플레이어 오브젝트에 있으면). 돌무더기가 돌을 채워 줄 때 쓴다. 없으면 null.</summary>
    public StoneThrower Thrower { get; private set; }

    /// <summary>E키를 누르고 있는지. 상자처럼 "누르고 있어야" 하는 행동이 매 프레임 확인한다.</summary>
    public bool IsInteractHeld => interactAction != null && interactAction.IsPressed();

    /// <summary>이번 프레임에 E키를 새로 눌렀는지.</summary>
    public bool WasInteractPressedThisFrame => interactAction != null && interactAction.WasPressedThisFrame();

    private void Awake()
    {
        movement = GetComponent<PlayerMovement>();
        health = GetComponent<PlayerHealth>();
        controller = GetComponent<CharacterController>();
        Thrower = GetComponent<StoneThrower>();

        InputActionAsset actions = InputSystem.actions;
        if (actions != null)
        {
            // 프로젝트 기본 입력 설정의 Interact(E키, 게임패드 Y). Hold 설정이 붙어 있지만
            // IsPressed/WasPressedThisFrame은 그 설정과 상관없이 "키가 눌렸는지"만 본다.
            interactAction = actions.FindAction("Player/Interact", true);
        }
    }

    private void OnEnable()
    {
        if (health != null)
        {
            health.Damaged += OnDamaged;
            health.Died += OnDied;
        }
    }

    private void OnDisable()
    {
        if (health != null)
        {
            health.Damaged -= OnDamaged;
            health.Died -= OnDied;
        }
    }

    private void Update()
    {
        if (active != null)
        {
            UpdateActiveMovement(Time.deltaTime);
            return; // 행동 중에는 다른 물체를 고르지 않는다. 진행은 물체가 스스로 한다.
        }

        if (health != null && health.IsDead)
        {
            focused = null;
            return;
        }

        // 보물을 손에 들고 있으면 E는 HeldLoot가 쓴다 ("가방에 넣기"). 다른 물체는 고르지 않는다.
        if (HeldLoot != null && HeldLoot.IsHolding)
        {
            focused = null;
            return;
        }

        // 짐을 안고 있으면 E는 "내려놓기"다. 다른 물체는 고르지 않는다 (두 손이 바쁘다).
        if (CarriedRelic != null)
        {
            focused = CarriedRelic;
        }
        else if (CarriedStatue != null)
        {
            focused = CarriedStatue; // 석상을 들고 있으면 E는 내려놓기 (두 손이 바쁘다)
        }
        else if (Time.time >= nextScanTime)
        {
            nextScanTime = Time.time + scanInterval;
            focused = FindBestCandidate();
        }

        // 고른 뒤 0.1초 사이에 꺼졌을 수도 있어서(누가 주워 감) 켜져 있는지 한 번 더 본다
        if (focused != null && WasInteractPressedThisFrame && focused.gameObject.activeInHierarchy && focused.CanInteract(this))
        {
            active = focused;
            active.BeginInteraction(this);
        }
    }

    /// <summary>
    /// 상호작용 후보를 하나 더한다 (던진 보물처럼 게임 중에 생기는 물체용). 비어 있는(지워진) 칸이 있으면 거기 넣어
    /// 배열이 계속 늘어나지 않게 한다. 가끔 부르는 함수라 배열을 새로 만들어도 괜찮다.
    /// </summary>
    public void AddCandidate(Interactable candidate)
    {
        if (candidates == null)
        {
            candidates = new Interactable[] { candidate };
            return;
        }
        for (int i = 0; i < candidates.Length; i++)
        {
            if (candidates[i] == null) // Unity 오브젝트는 지워지면 == null이 true가 된다
            {
                candidates[i] = candidate;
                return;
            }
        }
        System.Array.Resize(ref candidates, candidates.Length + 1);
        candidates[candidates.Length - 1] = candidate;
    }

    // 손이 닿는 물체 중 하나를 고른다.
    // 조준 고르기(기본): 화면 가운데 시선이 그 물체의 조준 기둥을 지나는 것만, 시선에 가장 가까운 것을 고른다.
    //   예전에는 몸 방향(좌우)만 봐서, 내려다보는 물체 대신 옆 물체가 골리거나 정면으로 봐도 손 아이콘이 안 뜨곤 했다
    //   (테스트 지적: "상호작용이 바라보는 방향에 따라 활성화가 안 된다"). 1인칭 게임들은 가까운 후보를 먼저 거르고
    //   화면 가운데 시선으로 하나를 고른다. 물리 광선 없이 선분 거리 계산만 하므로 0.1초마다 돌려도 싸다.
    private Interactable FindBestCandidate()
    {
        if (candidates == null)
        {
            return null;
        }
        if (useAimSelection)
        {
            Transform cam = GetAimCamera();
            if (cam != null)
            {
                return FindAimedCandidate(cam);
            }
        }
        Vector3 position = transform.position;
        Vector3 forward = transform.forward;
        Interactable best = null;
        float bestScore = float.MaxValue;

        for (int i = 0; i < candidates.Length; i++)
        {
            Interactable candidate = candidates[i];
            // activeInHierarchy: 꺼진(주워 간, 숨겨진) 물체는 건너뛴다.
            if (candidate == null || !candidate.gameObject.activeInHierarchy)
            {
                continue;
            }
            Vector3 offset = candidate.transform.position - position;
            offset.y = 0f;
            float distance = offset.magnitude;
            if (distance > candidate.InteractRange || !candidate.CanInteract(this))
            {
                continue;
            }
            // 앞에 있으면 점수가 줄어든다 (dot: 정면 1, 옆 0, 뒤 -1).
            float facing = distance > 0.01f ? Vector3.Dot(forward, offset / distance) : 1f;
            float score = distance - facing * facingPreference;
            if (score < bestScore)
            {
                bestScore = score;
                best = candidate;
            }
        }
        return best;
    }

    private Interactable FindAimedCandidate(Transform cam)
    {
        Vector3 position = transform.position;
        Vector3 eye = cam.position;
        Vector3 look = cam.forward;
        Interactable best = null;
        float bestScore = float.MaxValue;

        for (int i = 0; i < candidates.Length; i++)
        {
            Interactable candidate = candidates[i];
            if (candidate == null || !candidate.gameObject.activeInHierarchy)
            {
                continue;
            }
            Vector3 point = candidate.transform.position;
            Vector3 offset = point - position;
            offset.y = 0f;
            if (offset.sqrMagnitude > candidate.InteractRange * candidate.InteractRange || !candidate.CanInteract(this))
            {
                continue;
            }
            candidate.EnsureAimMeasured();
            float along;
            float miss = InteractAimMath.RayToVerticalSegment(eye.x, eye.y, eye.z, look.x, look.y, look.z,
                point.x, point.y + candidate.AimBottom, point.y + candidate.AimTop, point.z, out along);
            if (along <= 0f)
            {
                continue; // 등 뒤
            }
            float allowed = candidate.AimRadius + along * aimSlackTan;
            if (miss > allowed)
            {
                continue;
            }
            // 시선이 조준 범위 가운데를 지날수록 좋다 (0 = 정중앙). 같으면 가까운 것
            float score = miss / allowed + along * 0.01f;
            if (score < bestScore)
            {
                bestScore = score;
                best = candidate;
            }
        }
        return best;
    }

    // 1인칭 카메라는 한 번 찾아 저장한다 (Camera.main은 매번 부르면 느리다).
    // 이 스크립트는 내 대원에만 있다 (남의 대원 모습에는 없다) 그래서 화면 카메라가 곧 내 눈이다.
    private Transform GetAimCamera()
    {
        if (aimCamera == null && Camera.main != null)
        {
            aimCamera = Camera.main.transform;
            aimSlackTan = Mathf.Tan(aimSlackDegrees * Mathf.Deg2Rad);
        }
        return aimCamera;
    }

    // ---------------------------------------------------------------- 물체가 부르는 함수

    /// <summary>
    /// 행동을 시작할 때 물체가 부른다. 제자리에 세우고, standPoint로 발을 옮기고, lookAt 쪽을 본다.
    /// standPoint를 쓰지 않으려면 useStandPoint를 false로.
    /// </summary>
    public void BeginAction(bool useStandPoint, Vector3 standPointWorld, Vector3 lookAtWorld)
    {
        movement.SetActionLocked(true);
        hasStandPoint = useStandPoint;
        standPoint = standPointWorld;
        hasLookPoint = true;
        lookPoint = lookAtWorld;
    }

    /// <summary>
    /// 행동이 끝났을 때 물체가 부른다. 다시 걸을 수 있고, 다른 물체를 고를 수 있다.
    /// </summary>
    public void FinishInteraction(Interactable who)
    {
        if (active != who)
        {
            return;
        }
        active = null;
        hasStandPoint = false;
        hasLookPoint = false;
        movement.SetActionLocked(false);
        nextScanTime = 0f; // 바로 다음 물체를 고르게
    }

    // 행동 위치로 조금 옮기고 물체 쪽으로 몸을 돌린다.
    // 사람이 물건을 집기 전에 반 걸음 다가서는 것과 같다. 거리는 짧게(0.5m 이하) 되도록 물체가 standPoint를 고른다.
    private void UpdateActiveMovement(float deltaTime)
    {
        if (hasStandPoint)
        {
            Vector3 offset = standPoint - transform.position;
            offset.y = 0f;
            float distance = offset.magnitude;
            if (distance < 0.02f)
            {
                hasStandPoint = false;
            }
            else
            {
                float step = Mathf.Min(distance, approachSpeed * deltaTime);
                // controller.Move: 벽이나 다른 사람에 막히면 거기서 멈춘다 (몸이 겹치지 않는다).
                controller.Move(offset / distance * step);
            }
        }

        if (hasLookPoint)
        {
            Vector3 toLook = lookPoint - transform.position;
            toLook.y = 0f;
            if (toLook.sqrMagnitude > 0.0001f)
            {
                Quaternion targetRotation = Quaternion.LookRotation(toLook);
                transform.rotation = Quaternion.Slerp(transform.rotation, targetRotation, faceTurnSpeed * deltaTime);
            }
        }
    }

    // ---------------------------------------------------------------- 맞았을 때

    private void OnDamaged(DamageInfo info)
    {
        InterruptEverything();
    }

    private void OnDied(DeathCause cause)
    {
        InterruptEverything();
    }

    private void InterruptEverything()
    {
        if (active != null)
        {
            active.Interrupt(this);
        }
        // 협동 석상을 들고 있었다면 방장에게 "놓았다"를 알린다 (석상은 한쪽이 놓으면 둘 다 떨어진다)
        if (CarriedStatue != null)
        {
            CarriedStatue.Interrupt(this);
        }
        // 행동(예: 내려놓는 중)이 끝난 뒤에도 아직 안고 있으면 그 자리에 떨어뜨린다.
        if (CarriedRelic != null)
        {
            CarriedRelic.DropImmediately(this);
        }
    }
}
