// =============================================================================
// CorpseLootWindow.cs
// 역할: 쓰러진 대원의 배낭 뒤지기 창 (가방 창과 같은 가죽 배낭 모양). 뒤지기를 끝내면 열려서 시체에 남은 도구와 보물을 보여 주고,
//       칸을 눌러 고르고 [가져가기] 또는 두 번 눌러 하나씩 가져가거나, [모두 가져가기]로 차례로 가져간다.
//       이 창에는 "뒤지는 중" 게이지가 없다: 게이지는 창이 열리기 전(CorpseLootTarget)에 이미 끝났다.
// 붙이는 곳: 씬의 HUD 아래 "CorpseLootWindow" 오브젝트 (CorpseLootWindowBuilder가 만든다. 늘 켜져 있고 안의 Panel만 켜고 끈다).
//
// 가져가기는 서버 역할(CorpseLootAuthority)에 요청하고, 결과가 와야 숫자가 바뀐다. 요청은 한 번에 하나씩 보낸다
// (보물 가방 자리를 같이 쓰는 종류끼리 자리가 모자라 어긋나는 일을 막으려고).
// 성능: 창이 열려 있고 내용이 바뀔 때만 글자를 바꾼다. 매 프레임 하는 일은 없다.
// =============================================================================
using System;
using UnityEngine;
using UnityEngine.UI;

public class CorpseLootWindow : GameplayPanel
{
    [Header("연결 (CorpseLootWindowBuilder가 채움)")]
    [SerializeField, Tooltip("시체 뒤지기 서버 역할 (내용을 받고 가져가기를 요청한다)")]
    private CorpseLootAuthority authority;

    [SerializeField, Tooltip("내 가방 (가져올 자리 계산)")]
    private PlayerInventory inventory;

    [SerializeField, Tooltip("도구 칸들")]
    private BagItemSlot[] toolSlots;

    [SerializeField, Tooltip("보물 칸들")]
    private BagItemSlot[] lootSlots;

    [Header("설명 쪽지")]
    [SerializeField] private Image detailIcon;
    [SerializeField] private Text detailName;
    [SerializeField] private Text detailCount;
    [SerializeField] private Text detailDescription;
    [SerializeField, Tooltip("[가져가기] 버튼")] private Button takeButton;

    [Header("그 밖")]
    [SerializeField, Tooltip("[모두 가져가기] 버튼")] private Button takeAllButton;
    [SerializeField, Tooltip("닫기 버튼")] private Button closeButton;
    [SerializeField, Tooltip("내 보물 자루 글자 (예: 내 보물 자루 2 / 6)")] private Text mySackText;

    // 시체 도구 칸 순서 (가방 창과 같은 순서). 보물은 보물 칸에 따로.
    private static readonly ItemKind[] ToolKinds =
    {
        ItemKind.LanternOil, ItemKind.Stone, ItemKind.WoodPiece, ItemKind.Bandage,
        ItemKind.OilCan, ItemKind.Flare, ItemKind.ForgedMarker, ItemKind.TruthPowder,
    };

    private static readonly ItemKind[] LootKinds =
    {
        ItemKind.OldCoins, ItemKind.ExplorerPouch, ItemKind.RoughGem, ItemKind.IdolFragment,
    };

    private readonly int[] counts = new int[ItemKindInfo.Count]; // 시체에 남은 개수 (방장이 보내 준 값)
    private ulong victimId;
    private ItemKind selectedKind = ItemKind.None;
    private bool waitingResult;   // 요청을 보내고 결과를 기다리는 중
    private bool takingAll;       // [모두 가져가기] 진행 중
    private int skippedKindMask;  // 모두 가져가기 중 못 가져온 종류 (다시 시도하지 않는다)

    protected override void Awake()
    {
        base.Awake();
        HookSlots(toolSlots);
        HookSlots(lootSlots);
        if (takeButton != null) takeButton.onClick.AddListener(OnTakeClicked);
        if (takeAllButton != null) takeAllButton.onClick.AddListener(OnTakeAllClicked);
        if (closeButton != null) closeButton.onClick.AddListener(Close);
    }

    private void HookSlots(BagItemSlot[] slots)
    {
        if (slots == null)
        {
            return;
        }
        for (int i = 0; i < slots.Length; i++)
        {
            slots[i].Clicked += OnSlotClicked;
            slots[i].DoubleClicked += OnSlotDoubleClicked;
        }
    }

    protected override void OnEnable()
    {
        base.OnEnable();
        Localization.LanguageChanged += Refresh;
        if (authority != null)
        {
            authority.SnapshotReceived += OnSnapshot;
            authority.TakeResultReceived += OnTakeResult;
        }
    }

    protected override void OnDisable()
    {
        base.OnDisable();
        Localization.LanguageChanged -= Refresh;
        if (authority != null)
        {
            authority.SnapshotReceived -= OnSnapshot;
            authority.TakeResultReceived -= OnTakeResult;
        }
    }

    protected override void OnClosed()
    {
        waitingResult = false;
        takingAll = false;
    }

    // 뒤지기를 끝내고 시체 내용이 왔다: 창을 연다 (다른 창이 열려 있으면 열지 못한다)
    private void OnSnapshot(ulong corpseOwnerId, int[] snapshot)
    {
        victimId = corpseOwnerId;
        Array.Copy(snapshot, counts, Math.Min(snapshot.Length, counts.Length));
        selectedKind = ItemKind.None;
        waitingResult = false;
        takingAll = false;
        skippedKindMask = 0;
        if (!IsOpen && !Open())
        {
            return;
        }
        Refresh();
    }

    private void OnTakeResult(ulong corpseOwnerId, ItemKind kind, int granted, int remaining)
    {
        if (corpseOwnerId != victimId || !IsOpen)
        {
            return;
        }
        waitingResult = false;
        counts[(int)kind] = remaining;
        if (granted <= 0)
        {
            skippedKindMask |= 1 << (int)kind; // 못 가져온 종류는 모두 가져가기에서 건너뛴다
            if (!takingAll && inventory != null)
            {
                inventory.ShowNotice("corpse.failed");
            }
        }
        Refresh();
        if (takingAll)
        {
            TakeNextForAll();
        }
    }

    private void OnSlotClicked(BagItemSlot slot)
    {
        selectedKind = slot.Kind;
        Refresh();
    }

    // 두 번 누르기 = 그 종류 가져가기 ([가져가기]와 같다)
    private void OnSlotDoubleClicked(BagItemSlot slot)
    {
        TakeOne(slot.Kind);
    }

    private void OnTakeClicked()
    {
        TakeOne(selectedKind);
    }

    private void OnTakeAllClicked()
    {
        takingAll = true;
        skippedKindMask = 0;
        TakeNextForAll();
    }

    private void TakeOne(ItemKind kind)
    {
        if (waitingResult || kind == ItemKind.None || counts[(int)kind] <= 0 || authority == null || inventory == null)
        {
            return;
        }
        int freeSpace = inventory.Data.GetFreeSpace(kind);
        if (freeSpace <= 0)
        {
            inventory.ShowNotice("item.bagFull", PlayerInventory.GetItemName(kind));
            return;
        }
        waitingResult = true;
        authority.RequestTake(victimId, kind, freeSpace);
    }

    // 모두 가져가기: 가져올 수 있는 다음 종류 하나를 요청한다. 더 없으면 끝낸다.
    private void TakeNextForAll()
    {
        if (waitingResult)
        {
            return;
        }
        for (int i = 0; i < ToolKinds.Length + LootKinds.Length; i++)
        {
            ItemKind kind = i < ToolKinds.Length ? ToolKinds[i] : LootKinds[i - ToolKinds.Length];
            if (counts[(int)kind] <= 0 || (skippedKindMask & (1 << (int)kind)) != 0)
            {
                continue;
            }
            if (inventory.Data.GetFreeSpace(kind) <= 0)
            {
                skippedKindMask |= 1 << (int)kind; // 자리가 없으면 건너뛴다
                continue;
            }
            TakeOne(kind);
            return;
        }
        takingAll = false;
        Refresh();
    }

    private void Refresh()
    {
        if (!IsOpen || inventory == null)
        {
            return;
        }
        FillSlots(toolSlots, ToolKinds);
        FillSlots(lootSlots, LootKinds);
        if (!IsShown(selectedKind))
        {
            selectedKind = FirstShownKind();
        }
        if (mySackText != null)
        {
            mySackText.text = string.Format(Localization.Get("corpse.mySack"), inventory.Data.GetLootTotal(), inventory.Data.LootCapacity);
        }
        bool hasAny = FirstShownKind() != ItemKind.None;
        if (takeAllButton != null)
        {
            takeAllButton.interactable = hasAny && !waitingResult;
        }
        RefreshDetail();
    }

    // 개수가 있는 종류만 앞 칸부터 채운다 (가방 창과 같은 "가진 것만 앞에서부터")
    private void FillSlots(BagItemSlot[] slots, ItemKind[] kinds)
    {
        int next = 0;
        for (int i = 0; i < kinds.Length && next < slots.Length; i++)
        {
            int count = counts[(int)kinds[i]];
            if (count <= 0)
            {
                continue;
            }
            BagItemSlot slot = slots[next++];
            slot.SetContent(kinds[i], ItemIconLibrary.Get(kinds[i]), true, count.ToString());
            slot.SetKeyBadge(null);
            slot.SetPriceTag(null);
            slot.SetSelected(kinds[i] == selectedKind);
        }
        for (; next < slots.Length; next++)
        {
            slots[next].SetContent(ItemKind.None, null, false, null);
            slots[next].SetKeyBadge(null);
            slots[next].SetPriceTag(null);
            slots[next].SetSelected(false);
        }
    }

    private bool IsShown(ItemKind kind)
    {
        return kind != ItemKind.None && counts[(int)kind] > 0 && CorpseSearchRules.IsLootableKind(kind);
    }

    private ItemKind FirstShownKind()
    {
        for (int i = 0; i < ToolKinds.Length; i++)
        {
            if (counts[(int)ToolKinds[i]] > 0) return ToolKinds[i];
        }
        for (int i = 0; i < LootKinds.Length; i++)
        {
            if (counts[(int)LootKinds[i]] > 0) return LootKinds[i];
        }
        return ItemKind.None;
    }

    private void RefreshDetail()
    {
        ItemKind kind = selectedKind;
        bool hasSelection = kind != ItemKind.None;
        if (detailIcon != null)
        {
            detailIcon.enabled = hasSelection;
            detailIcon.sprite = hasSelection ? ItemIconLibrary.Get(kind) : null;
        }
        if (takeButton != null)
        {
            takeButton.gameObject.SetActive(hasSelection);
            takeButton.interactable = !waitingResult;
        }
        if (!hasSelection)
        {
            // 빈 배낭: 그림·버튼 없이 "남은 것이 없다" 안내만
            detailName.text = Localization.Get("corpse.empty.title");
            detailCount.text = string.Empty;
            detailDescription.text = Localization.Get("corpse.empty.desc");
            return;
        }
        detailName.text = PlayerInventory.GetItemName(kind);
        detailCount.text = string.Format(Localization.Get("corpse.count"), counts[(int)kind]);
        detailDescription.text = Localization.Get("item." + (int)kind + ".desc");
    }
}
