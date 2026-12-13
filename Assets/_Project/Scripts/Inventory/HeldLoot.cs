// =============================================================================
// HeldLoot.cs
// 역할: 주운 보물(원석, 우상 조각)을 두 손으로 "손에 든다". 들고 있는 동안:
//         - 보물은 두 손바닥 사이에 가만히 잡혀 있다 (1인칭 손 FirstPersonHands + 몸 동작 CharacterActionPose)
//           테스트 지적 (2026-12-13): "손에 쥐고 있는 아이템이 계속 돌고 있어 이상해". 예전에는 손 없이 허공에서 빙글빙글 돌았다.
//           그래서 돌리기를 없애고, 얼굴이 보이는 각도로 고정한 채 두 손으로 양옆을 쥔다 (유물 안기와 같은 방식).
//         - 무거운 것(우상)은 걸음이 느려진다 (LootHoldInfo 표)
//         - 마우스 왼쪽 클릭: 던진다 (ThrownLoot가 되어 날아가 땅에 눕는다. 다시 E로 주울 수 있다)
//         - Q: 발 앞에 살며시 내려놓는다
//         - E: 가방에 넣는다 (손에서만 치운다. 보물은 줍는 순간 이미 가방에 들어 있다)
//         - 맞거나 쓰러지면 그 자리에 떨어뜨린다
//       던지거나 내려놓으면 그만큼 가방에서 빠지고, 다시 주우면 가방에 돌아온다 (야영지에서 팔려면 가방에 있어야 한다).
// 붙이는 곳: 플레이어 오브젝트 (보상 시스템 빌더 SetupPlayer가 붙인다). 같은 오브젝트에 PlayerInteractor가 있어야 한다.
//
// 멀티: 손에 든 모습과 던진 보물은 이 PC 화면에서만 보인다 (돈은 이미 서버 장부에 들어간 상태라 숨길 정보가 없다).
//       다른 사람에게 던진 보물이 보이게 하는 것은 LATER.md에 적어 두었다.
// 성능: 손이 비었을 때 Update는 null 확인 한 번뿐이다. 보물 모양은 줍는 순간 한 번 복사한다 (가끔 있는 일이라 풀 없이 Instantiate).
// =============================================================================
using UnityEngine;
using UnityEngine.InputSystem;

public class HeldLoot : MonoBehaviour
{
    [Header("손에 든 자리 (카메라 기준, 미터. x 오른쪽, y 위, z 앞)")]
    [SerializeField, Tooltip("보물 밑바닥이 오는 자리. 화면 아래 가운데쯤에 떠서 보이고, 위쪽은 시야를 너무 가리지 않게")]
    private Vector3 holdPosition = new Vector3(0.12f, -0.36f, 0.62f);

    [SerializeField, Tooltip("들고 있는 보물의 기울기 (도). 얼굴(앞면)이 나를 향하고 살짝 기울여 모양이 잘 보이게 한다. 들고 있는 동안 돌지 않는다")]
    private Vector3 holdEuler = new Vector3(-12f, 200f, 0f);

    [Header("던지기")]
    [SerializeField, Tooltip("던지는 기본 속도 (초당 미터). 보물 무게에 따라 줄어든다")]
    private float throwSpeed = 9f;

    [SerializeField, Tooltip("보는 방향보다 조금 위로 던진다")]
    private float upwardAim = 0.15f;

    [SerializeField, Tooltip("Q로 내려놓을 때 눈앞 얼마나 앞에 놓을지 (미터)")]
    private float putDownForward = 0.7f;

    [SerializeField, Tooltip("가방 처리가 늦는 접속자 PC를 위해, 주운 뒤 이 시간(초) 동안은 가방이 비었어도 손에서 치우지 않는다")]
    private float graceSeconds = 3f;

    private Transform cameraTransform;
    private PlayerInteractor interactor;
    private PlayerMovement movement;
    private PlayerHealth health;
    private PlayerInventory inventory;
    private InputAction attackAction;

    private LootKind heldKind;
    private Transform heldVisual;       // 손에 든 모양 (카메라의 자식)
    private Quaternion heldBaseRotation;
    private Vector3 heldBaseScale;
    private Transform heldGrip;         // 두 손이 잡는 가운데 점 (보물 모양의 자식)
    private float heldGripHalfWidth;    // 두 손바닥 사이 절반 거리 = 보물 폭의 절반
    private float holdStartTime;
    private bool subscribed;

    public bool IsHolding => heldVisual != null;

    private void Awake()
    {
        interactor = GetComponent<PlayerInteractor>();
        movement = GetComponent<PlayerMovement>();
        health = GetComponent<PlayerHealth>();
        inventory = GetComponent<PlayerInventory>();
        if (interactor != null)
        {
            interactor.HeldLoot = this;
        }
        InputActionAsset actions = InputSystem.actions;
        if (actions != null)
        {
            attackAction = actions.FindAction("Player/Attack", true);
        }
    }

    // 맞았을 때 떨어뜨리려고 처음부터 듣는다 (들고 있지 않을 때는 아무 일도 안 한다)
    private void Start()
    {
        if (health != null)
        {
            health.Damaged += OnDamaged;
            health.Died += OnDied;
        }
    }

    private void OnDestroy()
    {
        if (health != null)
        {
            health.Damaged -= OnDamaged;
            health.Died -= OnDied;
        }
        UnsubscribeInventory();
    }

    // 카메라는 사용할 때 한 번만 찾는다 (Camera.main은 매번 부르면 느려서 저장해 둔다)
    private Transform GetCamera()
    {
        if (cameraTransform == null && Camera.main != null)
        {
            cameraTransform = Camera.main.transform;
        }
        return cameraTransform;
    }

    /// <summary>줍는 연출이 보물을 끌어오는 목표 지점 (월드 좌표). 카메라가 없으면 플레이어 가슴.</summary>
    public Vector3 GetHoldWorldPosition()
    {
        Transform cam = GetCamera();
        return cam != null ? cam.TransformPoint(holdPosition) : transform.position + Vector3.up;
    }

    /// <summary>
    /// 보물을 손에 든다. visualCopy는 보물 모양의 복사본 (줍기 쪽이 만들어 넘긴다). 이미 들고 있으면 먼저 치운다.
    /// </summary>
    public void BeginHolding(LootKind kind, Transform visualCopy)
    {
        Transform cam = GetCamera();
        if (cam == null || visualCopy == null)
        {
            if (visualCopy != null)
            {
                Destroy(visualCopy.gameObject);
            }
            return;
        }
        if (IsHolding)
        {
            DiscardVisual();
        }

        heldKind = kind;
        heldVisual = visualCopy;
        heldVisual.SetParent(cam, false);
        heldVisual.gameObject.SetActive(true);
        PrepareCopy(heldVisual.gameObject);

        // 맵 크기 → 손 크기. 원래 크기(맵 빌더가 키운 값)에 "손에서 보일 비율"을 곱한다.
        heldBaseScale = heldVisual.localScale * LootHoldInfo.GetHeldScale(kind);
        heldVisual.localScale = heldBaseScale;
        heldVisual.localPosition = holdPosition;
        heldBaseRotation = Quaternion.Euler(holdEuler); // 얼굴이 보는 사람 쪽을 향하게 고정
        heldVisual.localRotation = heldBaseRotation;
        CreateGrip();
        ApplyHoldPose();
        holdStartTime = Time.time;

        if (movement != null)
        {
            movement.SetCarryLimits(LootHoldInfo.GetCarrySpeedMultiplier(kind), false);
        }
        SubscribeInventory();
        AudioDirector.PlaySfx(SfxNames.Pickup, transform.position, 0.6f);
    }

    // 복사본에서 충돌체를 없애고 그림자를 끈다 (카메라 앞에서 몸을 밀거나 이상한 그림자가 생기지 않게).
    // 줍는 순간 한 번만 돌므로 GetComponentsInChildren이 만드는 배열은 문제없다.
    private static void PrepareCopy(GameObject copy)
    {
        Collider[] colliders = copy.GetComponentsInChildren<Collider>(true);
        for (int i = 0; i < colliders.Length; i++)
        {
            Destroy(colliders[i]);
        }
        Renderer[] renderers = copy.GetComponentsInChildren<Renderer>(true);
        for (int i = 0; i < renderers.Length; i++)
        {
            renderers[i].shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        }
    }

    private void Update()
    {
        if (!IsHolding)
        {
            return; // 손이 비었으면 할 일 없음 (null 확인 한 번뿐이라 가볍다)
        }

        if (health != null && health.IsDead)
        {
            return;
        }
        // 행동 중(상자 열기 등)에는 조작을 받지 않는다 (겹치는 키 방지)
        if (interactor != null && interactor.Active != null)
        {
            return;
        }
        // 다른 동작(줍기 마무리, 투표 손짓 등)이 손 자세를 지우거나 바꿨으면 다시 보물을 쥔다. 비교 몇 번이라 가볍다.
        if (interactor != null && interactor.Pose != null
            && (!interactor.Pose.IsActive || interactor.Pose.CurrentKind != ActionPoseKind.TwoHandCarry))
        {
            ApplyHoldPose();
        }

        if (interactor != null && interactor.WasInteractPressedThisFrame)
        {
            PutAwayToBag();
        }
        else if (Keyboard.current != null && Keyboard.current.qKey.wasPressedThisFrame)
        {
            PutDown();
        }
        else if (attackAction != null && attackAction.WasPressedThisFrame() && Cursor.lockState == CursorLockMode.Locked)
        {
            Throw();
        }
    }

    // 야영지에서 보물을 팔면 가방이 비워진다: 손에 든 것도 같이 사라져야 한다.
    private void OnInventoryChanged()
    {
        if (!IsHolding || Time.time < holdStartTime + graceSeconds)
        {
            return;
        }
        if (inventory == null || inventory.Data == null || inventory.Data.GetCount(LootKindInfo.ToItemKind(heldKind)) <= 0)
        {
            DiscardVisual();
        }
    }

    private void SubscribeInventory()
    {
        if (!subscribed && inventory != null && inventory.Data != null)
        {
            inventory.Data.Changed += OnInventoryChanged;
            subscribed = true;
        }
    }

    private void UnsubscribeInventory()
    {
        if (subscribed && inventory != null && inventory.Data != null)
        {
            inventory.Data.Changed -= OnInventoryChanged;
        }
        subscribed = false;
    }

    // ---------------------------------------------------------------- 손에서 내보내는 세 가지 방법

    /// <summary>E: 손에서만 치운다. 보물은 가방에 그대로 있다.</summary>
    public void PutAwayToBag()
    {
        DiscardVisual();
        AudioDirector.PlaySfx(SfxNames.Pickup, transform.position, 0.4f);
    }

    /// <summary>Q: 발 앞에 살며시 내려놓는다.</summary>
    public void PutDown()
    {
        Transform cam = GetCamera();
        if (cam == null)
        {
            return;
        }
        Vector3 flatForward = cam.forward;
        flatForward.y = 0f;
        flatForward = flatForward.sqrMagnitude > 0.001f ? flatForward.normalized : transform.forward;
        Vector3 start = cam.position + flatForward * putDownForward;
        Release(start, flatForward * 1.2f, 0.5f);
    }

    private void Throw()
    {
        Transform cam = GetCamera();
        if (cam == null)
        {
            return;
        }
        Vector3 start = cam.position + cam.forward * 0.5f + cam.right * 0.15f - cam.up * 0.2f;
        Vector3 direction = (cam.forward + Vector3.up * upwardAim).normalized;
        Release(start, direction * (throwSpeed * LootHoldInfo.GetThrowPower(heldKind)), 1f);
        AudioDirector.PlaySfx(SfxNames.StoneThrow, start, 0.6f);
    }

    /// <summary>맞았을 때: 그 자리에 툭 떨어뜨린다.</summary>
    private void OnDamaged(DamageInfo info)
    {
        DropWhereStanding();
    }

    private void OnDied(DeathCause cause)
    {
        DropWhereStanding();
    }

    private void DropWhereStanding()
    {
        if (!IsHolding)
        {
            return;
        }
        Release(transform.position + Vector3.up * 1.2f + transform.forward * 0.3f, Vector3.zero, 0f);
    }

    // 손에서 보물을 빼내 ThrownLoot로 날린다. 가방에서도 하나 뺀다 (다시 주우면 돌아온다).
    private void Release(Vector3 startPosition, Vector3 velocity, float spinStrength)
    {
        if (!IsHolding)
        {
            return;
        }
        ItemKind itemKind = LootKindInfo.ToItemKind(heldKind);
        // 가방에서 빼기 전에 가방 변경 알림부터 끊는다. 안 끊으면 TryRemove가 부른 OnInventoryChanged가
        // "가방에 0개 = 팔렸다"로 보고 손의 모양을 지워 버려서, 내려놓은(Q) 보물이 사라졌다
        // (줍고 3초 유예가 지난 뒤에만 생겨서 던지기는 되는 것처럼 보였다).
        UnsubscribeInventory();
        if (inventory != null && inventory.Data != null && !inventory.Data.TryRemove(itemKind, 1))
        {
            // 가방에 없다 (이미 팔았다 등): 손의 모양만 치운다
            DiscardVisual();
            return;
        }

        Transform visual = heldVisual;
        LootKind kind = heldKind;
        float scaleBack = 1f / LootHoldInfo.GetHeldScale(kind);
        ClearHeldState();
        if (visual == null)
        {
            return; // 모양이 이미 없어졌다 (씬 정리 중 등): 날릴 것이 없다
        }

        // 손에서 쓰던 축소를 되돌려 맵 크기로 날아가게 한다
        visual.SetParent(null, true);
        visual.localScale = heldBaseScale * scaleBack;
        ThrownLoot.Launch(kind, visual, startPosition, velocity, spinStrength, interactor, inventory);
    }

    private void DiscardVisual()
    {
        if (heldVisual != null)
        {
            Destroy(heldVisual.gameObject);
        }
        ClearHeldState();
    }

    // 두 손이 잡을 점을 보물 가운데에 만들고, 손 사이 거리를 보물 폭으로 정한다.
    // 줍는 순간 한 번만 돈다 (렌더러 배열 할당은 이때 한 번뿐).
    private void CreateGrip()
    {
        Renderer[] renderers = heldVisual.GetComponentsInChildren<Renderer>(true);
        Bounds bounds = new Bounds(heldVisual.position, Vector3.zero);
        for (int i = 0; i < renderers.Length; i++)
        {
            if (i == 0)
            {
                bounds = renderers[i].bounds;
            }
            else
            {
                bounds.Encapsulate(renderers[i].bounds);
            }
        }
        GameObject grip = new GameObject("HoldGrip");
        heldGrip = grip.transform;
        heldGrip.SetParent(heldVisual, false);
        heldGrip.position = bounds.center;
        heldGrip.rotation = GetCamera().rotation; // 손의 좌우가 화면 좌우와 같게
        // 카메라 오른쪽 방향으로 잰 폭의 절반. 너무 작거나 크면 팔이 꼬이거나 벌어지므로 범위를 묶는다.
        Vector3 right = GetCamera().right;
        float halfWidth = Mathf.Abs(right.x) * bounds.extents.x + Mathf.Abs(right.y) * bounds.extents.y + Mathf.Abs(right.z) * bounds.extents.z;
        heldGripHalfWidth = Mathf.Clamp(halfWidth, 0.1f, 0.35f);
    }

    // 몸과 1인칭 손이 보물 양옆을 손바닥으로 쥐게 한다 (HeavyRelic이 유물을 안을 때와 같은 자세).
    private void ApplyHoldPose()
    {
        if (interactor != null && interactor.Pose != null && heldGrip != null)
        {
            interactor.Pose.SetPose(ActionPoseKind.TwoHandCarry, heldGrip, heldGripHalfWidth, true);
        }
    }

    // 손 상태를 비우고 걸음 속도를 되돌린다
    private void ClearHeldState()
    {
        heldVisual = null;
        heldGrip = null; // 보물 모양의 자식이라 모양과 같이 없어지거나 던져진다
        if (interactor != null && interactor.Pose != null && interactor.Pose.CurrentKind == ActionPoseKind.TwoHandCarry
            && interactor.CarriedRelic == null)
        {
            interactor.Pose.ClearPose();
        }
        UnsubscribeInventory();
        if (movement != null)
        {
            movement.SetCarryLimits(1f, false);
        }
    }
}
