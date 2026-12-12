// =============================================================================
// StoneThrower.cs
// 역할: 던지는 돌. 왼쪽 클릭(입력 설정의 Attack)으로 보는 쪽으로 돌을 던진다. 돌은 최대 3개까지 든다.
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

    [Header("던지기")]
    [SerializeField, Tooltip("한 번 던진 뒤 다음 돌까지 기다리는 시간 (초)")]
    private float throwCooldown = 0.45f;

    [SerializeField, Tooltip("보는 방향보다 조금 위로 던진다 (포물선이 조준점 근처에 떨어지게)")]
    private float upwardAim = 0.12f;

    /// <summary>돌 개수가 바뀔 때. (지금 개수, 최대 개수). HUD가 듣는다.</summary>
    public event Action<int, int> StonesChanged;

    // 가방이 있으면 가방의 돌 칸이 진짜 개수다 (가방 창·상점과 같은 숫자를 쓰려고). 없으면 아래 값으로 센다.
    private int ownStoneCount;

    public int StoneCount => inventory != null && inventory.Data != null ? inventory.Data.GetCount(ItemKind.Stone) : ownStoneCount;
    public int MaxStones => inventory != null && inventory.Data != null
        ? inventory.Data.GetMax(ItemKind.Stone)
        : (director != null ? director.Rules.stone.maxStones : 3);
    public bool IsFull => StoneCount >= MaxStones;

    private InputAction throwAction;
    private float nextThrowTime;

    private void Awake()
    {
        InputActionAsset actions = InputSystem.actions;
        if (actions != null)
        {
            throwAction = actions.FindAction("Player/Attack", true);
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
    }

    private void OnDestroy()
    {
        if (inventory != null && inventory.Data != null)
        {
            inventory.Data.Changed -= OnInventoryChanged;
        }
    }

    private void OnInventoryChanged()
    {
        StonesChanged?.Invoke(StoneCount, MaxStones);
    }

    private void Update()
    {
        if (throwAction == null || !throwAction.WasPressedThisFrame() || !CanThrow())
        {
            return;
        }
        Throw();
    }

    private bool CanThrow()
    {
        return StoneCount > 0
               && Time.time >= nextThrowTime
               && Cursor.lockState == CursorLockMode.Locked   // 첫 클릭(마우스 잠그기)으로 던지지 않게
               && (health == null || !health.IsDead)
               && (interactor == null || interactor.Active == null)
               && (interactor == null || interactor.CarriedRelic == null) // 두 손으로 유물을 안고 있다
               && (interactor == null || interactor.HeldLoot == null || !interactor.HeldLoot.IsHolding) // 보물을 들고 있으면 클릭은 보물 던지기
               && (interactor == null || interactor.CarriedStatue == null) // 석상을 둘이 들고 있다
               && (movement == null || !movement.IsHeld)
               && aimCamera != null && director != null;
    }

    private void Throw()
    {
        StoneRules rules = director.Rules.stone;
        // 눈앞 조금 아래·오른쪽(던지는 손)에서 출발한다.
        Vector3 origin = aimCamera.position + aimCamera.forward * 0.5f + aimCamera.right * 0.2f - aimCamera.up * 0.15f;
        Vector3 direction = (aimCamera.forward + Vector3.up * upwardAim).normalized;
        Vector3 velocity = direction * rules.throwSpeed;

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
            projectiles.Launch(origin, velocity, rules.gravity, rules.maxFlightSeconds);
        }
        director.ThrowStone(origin, velocity);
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
