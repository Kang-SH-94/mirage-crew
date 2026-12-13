// =============================================================================
// ItemUser.cs
// 역할: 아이템을 "쓰는" 일을 한곳에서 맡는다. 가방 창의 [사용] 버튼과 단축키 F(랜턴 기름 넣기)가 여기로 온다.
// 붙이는 곳: 플레이어 오브젝트 (PlayerInventory, LanternFuel과 같이).
//
// 종류별로 하는 일:
//   랜턴 기름: 가방에서 하나 빼서 랜턴 연료를 채운다. 연료가 이미 가득이면 아끼도록 쓰지 않는다.
//   돌: 던지는 도구다. 던지기는 몬스터 기능(StoneThrower)이 맡아서, 여기서는 안내만 한다.
//   나무 조각: 모닥불에서 쉴 때 자동으로 불에 들어간다 (CampfireRest). 여기서는 안내만 한다.
//   큰 기름통: 랜턴 연료를 가득 채운다.
//   붕대: 체력을 채운다 (체력이 가득이면 아끼도록 쓰지 않는다).
//
//   신호탄(G): 바라보는 곳에 모두가 보는 신호 기둥을 세운다. 누가 쐈는지는 아무도 모른다.
//   위조 표식(T): 발치에 길표식 화살을 세운다. 누가 세웠는지는 아무도 모른다.
//   진실의 가루(V): 지금 내가 환각 중인지 서버에 묻는다. 답은 나에게만 온다.
//   (게임의 본질인 속이기·확인을 위한 도구다. 거리·쿨다운은 서버가 판정한다 — RewardAuthority 참고.)
//
// 랜턴 장비: 랜턴 키(기본 R, 또는 가방 창 버튼)로 손에 들고 배낭에 넣는다. 기본은 맨손이다 (2026-12-12 사용자 결정).
//   넣어 두면 어두운 지역에서도 불빛이 없는 대신 연료가 줄지 않는다. 맨손으로 어두운 지역에 들어가면 랜턴 키 안내를 띄운다.
//
// 단축키 F는 입력 설정 파일이 아니라 코드에 적었다 (옵션의 키 바꾸기에는 아직 없음: LATER.md에 적어 둠).
// =============================================================================
using UnityEngine;
using UnityEngine.InputSystem;

public class ItemUser : MonoBehaviour
{
    [Header("연결 (야영지 활동 만들기 도구가 채움)")]
    [SerializeField, Tooltip("내 가방")]
    private PlayerInventory inventory;

    [SerializeField, Tooltip("랜턴 연료")]
    private LanternFuel lanternFuel;

    [SerializeField, Tooltip("쓰러졌는지 보려고 읽고, 붕대로 채울 체력")]
    private PlayerHealth health;

    [SerializeField, Tooltip("심리전 도구(신호탄·위조 표식·진실의 가루)를 처리하는 보상 서버 역할")]
    private RewardAuthority rewards;

    [SerializeField, Min(1f), Tooltip("신호탄을 겨냥할 수 있는 최대 거리 (미터). 서버의 한도보다 조금 작게")]
    private float flareAimDistance = 40f;

    [SerializeField, Min(0f), Tooltip("심리전 도구를 연달아 못 쓰게 하는 화면 쪽 대기 시간 (초). 서버 쿨다운보다 약간 길게 해서 도구가 헛되이 사라지지 않게 한다")]
    private float signalCooldownSeconds = 4.5f;

    [SerializeField, Min(1), Tooltip("붕대 하나가 채우는 체력")]
    private int bandageHeal = 35;

    [Header("랜턴으로 가짜 확인 (X 키)")]
    [SerializeField, Min(1f), Tooltip("불빛으로 비춰 보는 데 드는 연료 (초). 연료가 240초 기준이라 35초면 약 15%다. 확인은 공짜가 아니다")]
    private float inspectFuelSeconds = 35f;

    [SerializeField, Min(1f), Tooltip("비춰 볼 수 있는 최대 거리 (미터)")]
    private float inspectDistance = 9f;

    [SerializeField, Min(0.1f), Tooltip("겨냥이 너그럽도록 쓰는 둥근 광선의 반지름 (미터)")]
    private float inspectRadius = 0.7f;

    private HallucinationView hallucinationView;
    private float nextInspectTime;

    // 다음에 심리전 도구를 쓸 수 있는 시각 (화면 쪽 대기)
    private float nextSignalTime;

    private LanternRaise heldLantern; // 손에 든 랜턴 (빛먹이에게 꺼졌는지 보고 다시 켠다)
    private InputAction lanternAction; // 랜턴 키 (Update에서 처음 한 번 찾는다)
    private InputAction[] toolSlotActions; // 숫자 키 2~5 (칸 2~5, 처음 한 번 찾는다)
    private readonly ItemKind[] toolSlotKinds = new ItemKind[HotbarToolSlots.ToolSlotCount]; // 칸 채우기용, 새로 만들지 않고 다시 쓴다

    // 어두운 지역에 들어왔는데 맨손이면 "랜턴 키로 랜턴을 드세요"를 알린다.
    // Awake/OnDestroy에서 등록·해제한다 (지역 분위기가 바뀔 때만 불리므로 매 프레임 비용이 없다).
    private void Awake()
    {
        heldLantern = GetComponentInChildren<LanternRaise>(true); // 한 번만 찾는다 (없으면 null: 다시 켜기만 빠진다)
        RegionLookSwitcher.LanternNeedChanged += OnLanternNeedChanged;
    }

    private void OnDestroy()
    {
        RegionLookSwitcher.LanternNeedChanged -= OnLanternNeedChanged;
        if (hallucinationView != null)
        {
            hallucinationView.InspectResolved -= OnInspectResolved;
        }
    }

    private void Start()
    {
        // 랜턴으로 가짜 확인: 환각 화면 담당을 한 번만 찾아 두고 판정 결과를 안내 글로 보여 준다.
        hallucinationView = FindAnyObjectByType<HallucinationView>();
        if (hallucinationView != null)
        {
            hallucinationView.InspectResolved += OnInspectResolved;
        }
        // 어둠 불안 (랜턴이 없으면 시야가 흐려진다)을 여기서 만들어 붙인다. 씬 만들기 도구를 바꾸지 않아도 된다.
        DarkUnease darkUnease = gameObject.AddComponent<DarkUnease>();
        darkUnease.Bind(lanternFuel, health, inventory);
    }

    private void OnLanternNeedChanged(bool needed)
    {
        if (needed && !IsLanternOn() && (health == null || !health.IsDead) && inventory != null)
        {
            inventory.ShowNotice("lantern.darkHint", LanternKey.DisplayName());
        }
    }

    private void Update()
    {
        // 메뉴가 열려 있으면 플레이어 입력은 꺼져 있지만, 키보드는 직접 읽으므로 여기서도 막는다.
        if (GameplayInputGate.IsMenuOpen)
        {
            return;
        }
        Keyboard keyboard = Keyboard.current; // 이미 만들어진 장치를 돌려줄 뿐이라 매 프레임 불러도 가볍다
        if (keyboard != null && keyboard.fKey.wasPressedThisFrame)
        {
            TryUse(ItemKind.LanternOil);
        }
        // 랜턴 꺼내기·넣기는 자주 쓰여서 입력 설정의 "Player/Lantern"(기본 R, 옵션에서 바꿀 수 있음)으로 읽는다.
        // 테스트 지적 (2026-12-13): "랜턴 키가 너무 멀어 자주 쓸 거 같은데" (예전 L은 WASD에서 손이 안 닿았다)
        if (lanternAction == null)
        {
            lanternAction = LanternKey.FindAction(); // 한 번만 찾는다
        }
        if (lanternAction != null && lanternAction.WasPressedThisFrame())
        {
            ToggleLantern();
        }
        UseToolSlotKeys();
        if (keyboard != null && keyboard.xKey.wasPressedThisFrame)
        {
            InspectWithLantern();
        }
        if (keyboard != null && keyboard.hKey.wasPressedThisFrame)
        {
            TryUse(ItemKind.Bandage);
        }
        if (keyboard != null && keyboard.gKey.wasPressedThisFrame)
        {
            TryUse(ItemKind.Flare);
        }
        if (keyboard != null && keyboard.tKey.wasPressedThisFrame)
        {
            TryUse(ItemKind.ForgedMarker);
        }
        if (keyboard != null && keyboard.vKey.wasPressedThisFrame)
        {
            TryUse(ItemKind.TruthPowder);
        }
    }

    /// <summary>
    /// 랜턴 불빛을 정면의 수상한 물체에 비춘다 (X 키). 가짜(신기루)면 불빛 속에서 흩어지고, 진짜 숨은 보물이면 그대로 남는다.
    /// 연료를 쓰고, 비출 물체가 없어도 연료는 똑같이 쓴다 (환각이 아닌 사람은 비출 물체가 없어서, 연료 소모로 환각 여부가 드러나면 안 된다).
    /// </summary>
    private void InspectWithLantern()
    {
        if (inventory == null || lanternFuel == null || (health != null && health.IsDead) || Time.time < nextInspectTime)
        {
            return;
        }
        CrewLantern lantern = lanternFuel.Lantern;
        if (lantern == null || !lantern.IsPlayerOn || lantern.IsSnuffed)
        {
            inventory.ShowNotice("lantern.inspectNeedLight", LanternKey.DisplayName());
            return;
        }
        if (!lanternFuel.TrySpend(inspectFuelSeconds))
        {
            inventory.ShowNotice("lantern.inspectNoFuel");
            return;
        }
        nextInspectTime = Time.time + 1.5f;

        Camera view = Camera.main; // 쓸 때 한 번만 찾는다 (매 프레임이 아니다)
        PhantomObject target = null;
        if (view != null && hallucinationView != null)
        {
            // 닿는 것 중 가장 가까운 신기루 물체를 고른다 (다른 트리거가 앞을 가려도 상관없다). 쓸 때 한 번만 도는 코드라 배열 할당은 괜찮다.
            RaycastHit[] hits = Physics.SphereCastAll(view.transform.position, inspectRadius, view.transform.forward, inspectDistance,
                Physics.AllLayers, QueryTriggerInteraction.Collide);
            float nearest = float.MaxValue;
            for (int i = 0; i < hits.Length; i++)
            {
                PhantomObject candidate = hits[i].collider.GetComponentInParent<PhantomObject>();
                if (candidate != null && hits[i].distance < nearest)
                {
                    nearest = hits[i].distance;
                    target = candidate;
                }
            }
        }
        if (target != null)
        {
            hallucinationView.RequestInspect(target);
        }
        else
        {
            inventory.ShowNotice("lantern.inspectNothing");
        }
    }

    // 판정 결과를 안내 글로: 가짜는 "흩어졌다"(신기루였다), 진짜 숨은 보물은 "그대로다"
    private void OnInspectResolved(byte result)
    {
        if (inventory == null) { return; }
        if (result >= 1 && result <= 3) { inventory.ShowNotice("lantern.inspectFake"); }
        else if (result == 4) { inventory.ShowNotice("lantern.inspectReal"); }
        else { inventory.ShowNotice("lantern.inspectNothing"); }
    }

    /// <summary>랜턴을 손에 들거나 배낭에 넣는다. 가방 창의 버튼도 여기를 부른다.</summary>
    public void ToggleLantern()
    {
        CrewLantern lantern = lanternFuel != null ? lanternFuel.Lantern : null;
        if (lantern == null || (health != null && health.IsDead))
        {
            return;
        }
        // 빛먹이에게 불을 먹혀 꺼진 랜턴은 키를 누르면 넣는 게 아니라 다시 켠다 (사용자 요청: 다시 켜는 동작)
        if (lantern.IsPlayerOn && heldLantern != null && heldLantern.IsDarkFromSwarm && heldLantern.Relight())
        {
            inventory.ShowNotice("lantern.relit");
            return;
        }
        lantern.SetPlayerOn(!lantern.IsPlayerOn);
        inventory.ShowNotice(lantern.IsPlayerOn ? "lantern.on" : "lantern.off");
    }

    /// <summary>랜턴을 손에 들었는지 (가방 창 표시용).</summary>
    public bool IsLanternOn()
    {
        CrewLantern lantern = lanternFuel != null ? lanternFuel.Lantern : null;
        return lantern == null || lantern.IsPlayerOn;
    }

    // 숫자 키 2~5: 손 칸 2~5번에 보이는 도구를 쓴다 (원래 키 F, H, G, T, V와 같은 효과).
    // 칸에 무엇이 있는지는 누를 때 그 순간의 가방으로 다시 정해서, 화면(HotbarView)과 늘 같은 도구가 쓰인다.
    private void UseToolSlotKeys()
    {
        if (toolSlotActions == null)
        {
            toolSlotActions = new InputAction[HotbarToolSlots.ToolSlotCount];
            for (int i = 0; i < toolSlotActions.Length; i++)
            {
                toolSlotActions[i] = HotbarKeys.Find(HotbarKeys.SlotActionPaths[i + 1]); // 한 번만 찾는다 (없으면 null)
            }
        }
        for (int i = 0; i < toolSlotActions.Length; i++)
        {
            if (toolSlotActions[i] != null && toolSlotActions[i].WasPressedThisFrame())
            {
                if (inventory == null || inventory.Data == null)
                {
                    return;
                }
                HotbarToolSlots.Fill(inventory.Data, toolSlotKinds);
                if (toolSlotKinds[i] != ItemKind.None)
                {
                    TryUse(toolSlotKinds[i]);
                }
            }
        }
    }

    /// <summary>아이템을 쓴다. 쓴 일이 있으면 true.</summary>
    public bool TryUse(ItemKind kind)
    {
        if (health != null && health.IsDead)
        {
            return false;
        }

        switch (kind)
        {
            case ItemKind.LanternOil:
                return UseLanternOil();
            case ItemKind.OilCan:
                return UseOilCan();
            case ItemKind.Bandage:
                return UseBandage();
            case ItemKind.Flare:
                return UseFlare();
            case ItemKind.ForgedMarker:
                return UseForgedMarker();
            case ItemKind.TruthPowder:
                return UseTruthPowder();
            case ItemKind.Stone:
                inventory.ShowNotice("item.stoneHint");
                return false;
            case ItemKind.WoodPiece:
                inventory.ShowNotice("item.woodHint");
                return false;
            case ItemKind.RelicMask:
            case ItemKind.RelicStarDisc:
                return UseRelic(kind);
            default:
                return false;
        }
    }

    // 가방의 작은 유물을 꺼내 바친다. 야영지 안에서만 된다 (캠프 위치는 공개 정보라 이유를 알려 줘도 된다).
    private bool UseRelic(ItemKind kind)
    {
        PlayerInteractor interactor = GetComponent<PlayerInteractor>(); // 가방 창의 [사용]을 누를 때만 불린다 (매 프레임 아님)
        if (interactor == null || inventory.Data.GetCount(kind) <= 0)
        {
            return false;
        }
        if (HeavyRelic.TryDeliverStashed(interactor, kind, out string failNoticeKey))
        {
            return true;
        }
        if (failNoticeKey != null)
        {
            inventory.ShowNotice(failNoticeKey);
        }
        return false;
    }

    private bool UseLanternOil()
    {
        if (inventory.Data.GetCount(ItemKind.LanternOil) <= 0)
        {
            inventory.ShowNotice("item.noOil");
            return false;
        }
        if (lanternFuel == null || lanternFuel.IsFull)
        {
            inventory.ShowNotice("item.fuelFull"); // 가득인데 기름을 쓰면 낭비라서 막는다
            return false;
        }
        // 빼기와 채우기가 같이 일어나게 순서를 맞춘다: 채울 수 있다고 확인했으니 먼저 빼도 된다
        if (!inventory.Data.TryRemove(ItemKind.LanternOil, 1))
        {
            return false;
        }
        lanternFuel.TryRefill();
        inventory.ShowNotice("item.oilUsed", lanternFuel.FuelPercent);
        return true;
    }

    private bool UseOilCan()
    {
        if (inventory.Data.GetCount(ItemKind.OilCan) <= 0)
        {
            return false;
        }
        if (lanternFuel == null || lanternFuel.IsFull)
        {
            inventory.ShowNotice("item.fuelFull"); // 가득인데 쓰면 낭비라서 막는다
            return false;
        }
        if (!inventory.Data.TryRemove(ItemKind.OilCan, 1))
        {
            return false;
        }
        lanternFuel.TryRefillFull();
        inventory.ShowNotice("item.canUsed", lanternFuel.FuelPercent);
        return true;
    }

    private bool UseBandage()
    {
        if (inventory.Data.GetCount(ItemKind.Bandage) <= 0)
        {
            inventory.ShowNotice("item.noBandage");
            return false;
        }
        if (health == null || health.CurrentHealth >= health.MaxHealth)
        {
            inventory.ShowNotice("item.healthFull"); // 멀쩡한데 쓰면 낭비라서 막는다
            return false;
        }
        if (!inventory.Data.TryRemove(ItemKind.Bandage, 1))
        {
            return false;
        }
        int healed = health.Heal(bandageHeal);
        inventory.ShowNotice("item.bandageUsed", healed);
        return true;
    }

    // ---- 심리전 도구 ----

    // 쓸 수 있는 상태인지 확인하고 (가방에 있는지, 대기 시간이 지났는지), 안 되면 이유를 안내한다.
    private bool CanUseSignalItem(ItemKind kind)
    {
        if (inventory.Data.GetCount(kind) <= 0)
        {
            inventory.ShowNotice("item.none", PlayerInventory.GetItemName(kind));
            return false;
        }
        if (rewards == null)
        {
            return false;
        }
        if (Time.time < nextSignalTime)
        {
            inventory.ShowNotice("signal.wait");
            return false;
        }
        return true;
    }

    private bool UseFlare()
    {
        if (!CanUseSignalItem(ItemKind.Flare))
        {
            return false;
        }
        Camera view = Camera.main; // 쓸 때 한 번만 찾는다 (매 프레임이 아니다)
        if (view == null)
        {
            return false;
        }
        // 화면 가운데로 겨냥: 부딪힌 곳이 있으면 거기, 없으면 정해진 거리에서 땅으로 내린 자리
        Vector3 target;
        if (Physics.Raycast(view.transform.position, view.transform.forward, out RaycastHit hit, flareAimDistance, ~0, QueryTriggerInteraction.Ignore))
        {
            target = hit.point;
        }
        else
        {
            Vector3 far = view.transform.position + view.transform.forward * flareAimDistance;
            target = Physics.Raycast(far + Vector3.up * 30f, Vector3.down, out RaycastHit ground, 80f, ~0, QueryTriggerInteraction.Ignore)
                ? ground.point
                : far;
        }
        if (!rewards.TryUseSignal(SignalKind.Flare, target, view.transform.eulerAngles.y, transform.position))
        {
            return false;
        }
        inventory.Data.TryRemove(ItemKind.Flare, 1);
        nextSignalTime = Time.time + signalCooldownSeconds;
        inventory.ShowNotice("signal.flareFired");
        return true;
    }

    private bool UseForgedMarker()
    {
        if (!CanUseSignalItem(ItemKind.ForgedMarker))
        {
            return false;
        }
        Camera view = Camera.main;
        float yaw = view != null ? view.transform.eulerAngles.y : transform.eulerAngles.y;
        // 발 앞 1m 지점의 땅 위
        Vector3 ahead = transform.position + Quaternion.Euler(0f, yaw, 0f) * Vector3.forward;
        Vector3 spot = Physics.Raycast(ahead + Vector3.up * 3f, Vector3.down, out RaycastHit ground, 8f, ~0, QueryTriggerInteraction.Ignore)
            ? ground.point
            : ahead;
        if (!rewards.TryUseSignal(SignalKind.Marker, spot, yaw, transform.position))
        {
            return false;
        }
        inventory.Data.TryRemove(ItemKind.ForgedMarker, 1);
        nextSignalTime = Time.time + signalCooldownSeconds;
        inventory.ShowNotice("signal.markerPlaced");
        return true;
    }

    private bool UseTruthPowder()
    {
        if (!CanUseSignalItem(ItemKind.TruthPowder))
        {
            return false;
        }
        if (!rewards.TryUseTruthPowder())
        {
            return false;
        }
        inventory.Data.TryRemove(ItemKind.TruthPowder, 1);
        nextSignalTime = Time.time + signalCooldownSeconds;
        inventory.ShowNotice("powder.used"); // 답("지금 환각 중이다/아니다")은 서버가 정해 곧 따로 알려 준다
        return true;
    }
}
