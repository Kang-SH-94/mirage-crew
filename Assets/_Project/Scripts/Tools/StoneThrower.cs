// =============================================================================
// StoneThrower.cs
// 역할: 던지는 돌. 왼쪽 클릭(입력 설정의 Attack)을 누르고 있으면 팔을 뒤로 당기며 힘을 모으고, 떼면 보는 쪽으로 던진다.
//       오래 누를수록 멀리 날아간다 (짧게 누르면 가까이, 0.9초면 끝까지). 돌은 최대 3개까지 든다.
//       던진 돌은 깨지지 않았으면 떨어진 자리에서 다시 주울 수 있다 (ThrownStonePickup).
//       돌로 할 수 있는 일: 여우 맞히기(돈 되찾기), 산양 유인(떨어진 소리 쪽으로 돌진), 흉내 상자 확인(움찔),
//       그리고 가짜 확인: 신기루 몬스터는 돌이 그냥 통과한다.
// 붙이는 곳: 플레이어 오브젝트 (몬스터 시스템 만들기 도구가 붙인다).
//
// 판정은 하지 않는다: "여기서 이 속도로 던졌다"만 몬스터 서버 역할(MonsterDirector)에 알린다.
// 무엇에 맞았는지는 서버가 계산한다 (가짜·진짜는 서버만 알기 때문). 내 화면의 돌은 바로 날아가 반응이 빠르다.
// 돌 개수는 내 PC가 센다 (숨길 정보가 아니고, 속여 봐야 돌을 더 던질 뿐이다).
// =============================================================================
using System;
using UnityEngine;
using UnityEngine.InputSystem;

public class StoneThrower : MonoBehaviour
{
    [Header("연결 (만들기 도구가 채움)")]
    [SerializeField, Tooltip("보는 방향 (메인 카메라)")]
    private Transform aimCamera;

    [SerializeField, Tooltip("몬스터 서버 역할 (던진 것을 알린다, 규칙 숫자를 읽는다)")]
    private MonsterDirector director;

    [SerializeField, Tooltip("날아가는 돌 모양 풀")]
    private StoneProjectilePool projectiles;

    [SerializeField, Tooltip("쓰러졌는지 보려고 읽는 체력")]
    private PlayerHealth health;

    [SerializeField, Tooltip("상자 열기 같은 행동 중에는 던지지 않으려고 읽는다")]
    private PlayerInteractor interactor;

    [SerializeField, Tooltip("붙잡혔는지(흉내 상자) 보려고 읽는 이동")]
    private PlayerMovement movement;

    [SerializeField, Tooltip("가방 (있으면 돌 개수를 가방의 돌 칸으로 센다. 없으면 이 스크립트가 직접 센다)")]
    private PlayerInventory inventory;

    [SerializeField, Tooltip("두 손 동작 중인지 알려 주는 스크립트. 두 손 동작 중에는 돌이 가방에 들어가 던질 수 없다 (동작이 끝나면 다시 든다)")]
    private TwoHandState twoHand;

    [SerializeField, Tooltip("던지는 몸 자세 (Visual의 CharacterActionPose). 비워 두면 시작할 때 자식에서 찾는다. 남에게도 이 자세가 보인다")]
    private CharacterActionPose actionPose;

    [Header("던지기")]
    [SerializeField, Tooltip("손을 놓은 뒤 팔을 앞으로 뻗은 채 있는 시간 (초). 던지는 동작이 보이게")]
    private float followThroughSeconds = 0.25f;

    [SerializeField, Tooltip("몸 자세가 겨누는 점: 눈에서 앞으로 몇 m (왼팔이 이쪽을 가리킨다)")]
    private float aimPointDistance = 6f;

    [SerializeField, Tooltip("한 번 던진 뒤 다음 돌까지 기다리는 시간 (초)")]
    private float throwCooldown = 0.45f;

    [SerializeField, Tooltip("보는 방향보다 조금 위로 던진다 (포물선이 조준점 근처에 떨어지게)")]
    private float upwardAim = 0.12f;

    /// <summary>돌 개수가 바뀔 때. (지금 개수, 최대 개수). HUD가 듣는다.</summary>
    public event Action<int, int> StonesChanged;

    /// <summary>돌을 손에 들었는지(장착)가 바뀔 때. 아래쪽 단축키 칸과 조작 안내가 듣는다.</summary>
    public event Action<bool> EquippedChanged;

    // 가방이 있으면 가방의 돌 칸이 진짜 개수다 (가방 창·상점과 같은 숫자를 쓰려고). 없으면 아래 값으로 센다.
    private int ownStoneCount;

    public int StoneCount => inventory != null && inventory.Data != null ? inventory.Data.GetCount(ItemKind.Stone) : ownStoneCount;
    public int MaxStones => inventory != null && inventory.Data != null
        ? inventory.Data.GetMax(ItemKind.Stone)
        : (director != null ? director.Rules.stone.maxStones : 3);
    public bool IsFull => StoneCount >= MaxStones;

    private InputAction throwAction;
    private InputAction equipAction; // 단축키 칸 2번 (기본 키 2). 돌 들기·넣기
    private float nextThrowTime;

    // 돌을 손에 든 상태. 마인크래프트처럼 "들고 있을 때만" 던진다 (2026-12-13 테스트 지적: 돌만 있으면 늘 던지기 안내가 떠서 거슬렸다).
    private bool equipped;

    /// <summary>돌을 손에 들었는지. 들었을 때만 던질 수 있다.</summary>
    public bool IsEquipped => equipped;

    // 힘 모으기 상태. FirstPersonHands가 읽어서 손을 뒤로 당기고, 놓은 뒤 앞으로 뻗는다.
    private bool charging;
    private float chargeStartTime;
    private float releaseTime = -10f;
    private Transform aimPoint;   // 몸 자세가 겨누는 보이지 않는 점 (시작할 때 한 번 만든다)

    /// <summary>지금 힘을 모으는 중인지 (왼쪽 클릭을 누르고 있다).</summary>
    public bool IsCharging => charging;

    /// <summary>모은 힘 0~1 (누르고 있지 않으면 0).</summary>
    public float Charge01 => charging && director != null
        ? MonsterRuleMath.ThrowCharge(Time.time - chargeStartTime, director.Rules.stone.chargeSeconds)
        : 0f;

    /// <summary>방금 던졌는지 (팔을 앞으로 뻗는 동안 true).</summary>
    public bool IsFollowingThrough => Time.time - releaseTime < followThroughSeconds;

    private void Awake()
    {
        InputActionAsset actions = InputSystem.actions;
        if (actions != null)
        {
            throwAction = actions.FindAction("Player/Attack", true);
            equipAction = actions.FindAction(HotbarKeys.StoneActionPath, false); // 없어도 오류 없이 (옛 입력 설정)
        }
    }

    private void Start()
    {
        // 가방은 Awake에서 내용물(Data)을 만들므로 Start에서 듣기 시작한다 (상점에서 산 돌도 HUD에 바로 보이게)
        if (inventory != null && inventory.Data != null)
        {
            inventory.Data.Changed += OnInventoryChanged;
        }
        StonesChanged?.Invoke(StoneCount, MaxStones); // HUD 처음 값
        if (actionPose == null)
        {
            actionPose = GetComponentInChildren<CharacterActionPose>(); // 시작할 때 한 번만
        }
        aimPoint = new GameObject("ThrowAimPoint").transform; // 시작할 때 한 번만 만든다 (매 프레임 만들지 않음)
        aimPoint.SetParent(transform, false);
    }

    private void OnDestroy()
    {
        if (inventory != null && inventory.Data != null)
        {
            inventory.Data.Changed -= OnInventoryChanged;
        }
    }

    private bool shownEquipHint; // 돌을 처음 얻었을 때 "단축키로 들 수 있다"를 한 번만 알린다

    private void OnInventoryChanged()
    {
        if (!shownEquipHint && !equipped && StoneCount > 0 && inventory != null)
        {
            shownEquipHint = true;
            inventory.ShowNotice("stone.equipHint", HotbarKeys.DisplayName(HotbarKeys.StoneActionPath, "1"));
        }
        if (equipped && !StoneEquipRules.CanThrow(true, StoneCount))
        {
            SetEquipped(false); // 마지막 돌을 던지거나 팔았으면 빈손
        }
        StonesChanged?.Invoke(StoneCount, MaxStones);
    }

    /// <summary>돌을 들거나 넣는다. 돌이 없으면 들 수 없다 (안내만 띄운다).</summary>
    public void ToggleEquipped()
    {
        bool want = !equipped;
        if (want && !StoneEquipRules.CanEquip(StoneCount))
        {
            if (inventory != null)
            {
                inventory.ShowNotice("stone.noneToEquip");
            }
            return;
        }
        SetEquipped(want);
    }

    private void SetEquipped(bool value)
    {
        if (equipped == value)
        {
            return;
        }
        equipped = value;
        if (!equipped && charging)
        {
            charging = false; // 모으던 힘은 버린다
            ClearMyPose();
        }
        EquippedChanged?.Invoke(equipped);
    }

    private void Update()
    {
        if (equipAction != null && !GameplayInputGate.IsMenuOpen && equipAction.WasPressedThisFrame())
        {
            ToggleEquipped();
        }
        if (equipped && (health != null && health.IsDead))
        {
            SetEquipped(false); // 쓰러지면 손에서 놓친다
        }
        if (throwAction == null)
        {
            return;
        }
        if (!charging)
        {
            if (throwAction.WasPressedThisFrame() && CanThrow())
            {
                StartCharging();
            }
            else if (releaseTime > 0f && !IsFollowingThrough)
            {
                releaseTime = -10f;
                ClearMyPose(); // 앞으로 뻗은 팔을 거둔다
            }
            return;
        }
        // 모으는 중에 상자를 열거나 맞아 쓰러지는 등 던질 수 없게 되면 던지지 않고 그만둔다
        if (!CanThrow())
        {
            charging = false;
            ClearMyPose();
            return;
        }
        UpdateAimPoint();
        if (throwAction.WasReleasedThisFrame() || !throwAction.IsPressed())
        {
            float charge = Charge01;
            charging = false;
            releaseTime = Time.time;
            Throw(charge);
        }
    }

    private void StartCharging()
    {
        charging = true;
        chargeStartTime = Time.time;
        UpdateAimPoint();
        // 몸 자세: 팔을 뒤로 젖혀 던질 준비 (1인칭에서는 FirstPersonHands가 손으로, 남에게는 몸으로 보인다)
        if (actionPose != null && !actionPose.IsActive)
        {
            actionPose.SetPose(ActionPoseKind.ThrowStone, aimPoint);
        }
    }

    private void UpdateAimPoint()
    {
        if (aimPoint != null && aimCamera != null)
        {
            aimPoint.position = aimCamera.position + aimCamera.forward * aimPointDistance;
        }
    }

    // 내가 건 던지기 자세만 끈다 (그사이 상자 열기 같은 다른 자세가 걸렸으면 건드리지 않는다)
    private void ClearMyPose()
    {
        if (actionPose != null && actionPose.IsActive && actionPose.CurrentKind == ActionPoseKind.ThrowStone)
        {
            actionPose.ClearPose();
        }
    }

    private bool CanThrow()
    {
        return StoneEquipRules.CanThrow(equipped, StoneCount)
               && (twoHand == null || !twoHand.IsTwoHanded)
               && (charging || Time.time >= nextThrowTime)
               && Cursor.lockState == CursorLockMode.Locked   // 첫 클릭(마우스 잠그기)으로 던지지 않게
               && (health == null || !health.IsDead)
               && (interactor == null || interactor.Active == null)
               && (interactor == null || interactor.CarriedRelic == null) // 두 손으로 유물을 안고 있다
               && (interactor == null || interactor.HeldLoot == null || !interactor.HeldLoot.IsHolding) // 보물을 들고 있으면 클릭은 보물 던지기
               && (interactor == null || interactor.CarriedStatue == null) // 석상을 둘이 들고 있다
               && (movement == null || !movement.IsHeld)
               && aimCamera != null && director != null;
    }

    private void Throw(float charge01)
    {
        StoneRules rules = director.Rules.stone;
        // 눈앞 조금 아래·오른쪽(던지는 손)에서 출발한다.
        Vector3 origin = aimCamera.position + aimCamera.forward * 0.5f + aimCamera.right * 0.2f - aimCamera.up * 0.15f;
        Vector3 direction = (aimCamera.forward + Vector3.up * upwardAim).normalized;
        // 오래 누를수록 빠르게 = 멀리 (MonsterRuleMath.ThrowSpeed, 자동 테스트 있음)
        Vector3 velocity = direction * MonsterRuleMath.ThrowSpeed(charge01, rules.minThrowSpeed, rules.maxThrowSpeed);

        nextThrowTime = Time.time + throwCooldown;
        if (inventory != null && inventory.Data != null)
        {
            inventory.Data.TryRemove(ItemKind.Stone, 1); // 가방이 바뀌면 OnInventoryChanged가 HUD를 고친다
        }
        else
        {
            ownStoneCount--;
            StonesChanged?.Invoke(StoneCount, MaxStones);
        }

        if (projectiles != null)
        {
            projectiles.Launch(origin, velocity, rules.gravity, rules.maxFlightSeconds, rules.breakImpactSpeed);
        }
        director.ThrowStone(origin, velocity);
    }

    /// <summary>떨어진 돌을 count개 주웠다 (ThrownStonePickup). 가득이면 false.</summary>
    public bool AddStones(int count)
    {
        if (IsFull || count <= 0)
        {
            return false;
        }
        if (inventory != null && inventory.Data != null)
        {
            return inventory.Data.TryAdd(ItemKind.Stone, Mathf.Min(count, inventory.Data.GetFreeSpace(ItemKind.Stone)), out _);
        }
        ownStoneCount = Mathf.Min(MaxStones, ownStoneCount + count);
        StonesChanged?.Invoke(StoneCount, MaxStones);
        return true;
    }

    /// <summary>돌무더기에서 돌을 주웠다: 최대 개수까지 채운다. 이미 가득이면 false.</summary>
    public bool RefillStones()
    {
        if (IsFull)
        {
            return false;
        }
        if (inventory != null && inventory.Data != null)
        {
            inventory.Data.TryAdd(ItemKind.Stone, inventory.Data.GetFreeSpace(ItemKind.Stone), out _);
            return true;
        }
        ownStoneCount = MaxStones;
        StonesChanged?.Invoke(StoneCount, MaxStones);
        return true;
    }
}
