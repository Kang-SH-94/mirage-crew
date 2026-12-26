// =============================================================================
// WoodPiecePickup.cs
// 역할: 땅에 놓인 나무 조각. E를 누르면 가방에 들어가고 그 자리에서 사라진다.
// 붙이는 곳: 나무 조각 오브젝트 (부서진 울타리 조각 등). 맵 빌더가 놓는다.
//
// 지금은 "내 PC에서만" 사라진다 (남의 화면에는 그대로 남는다). 조각이 모자라 다투는 일이 없고
// 서버가 판정할 숨은 정보도 없어서 처음에는 이렇게 간다. 한 조각을 한 사람만 갖게 하려면 보상 서버 역할의
// 줍기 장부(RewardLedger)처럼 번호를 붙여 동기화해야 한다.
// =============================================================================
using UnityEngine;

public class WoodPiecePickup : Interactable
{
    [SerializeField, Min(1), Tooltip("주우면 가방에 들어가는 나무 조각 개수")]
    private int amount = 1;

    public override string GetPromptKey(PlayerInteractor who)
    {
        return "interact.wood";
    }

    public override bool CanInteract(PlayerInteractor who)
    {
        // 가방이 가득 찬 사람은 줍지 못한다 (조각은 그대로 남는다)
        PlayerInventory inventory = PlayerInventory.Local;
        return inventory != null && inventory.Data.GetFreeSpace(ItemKind.WoodPiece) > 0;
    }

    public override void BeginInteraction(PlayerInteractor who)
    {
        PlayerInventory inventory = PlayerInventory.Local;
        if (inventory != null && inventory.TryAdd(ItemKind.WoodPiece, amount, out int added))
        {
            inventory.ShowPickupCard(PlayerInventory.GetItemName(ItemKind.WoodPiece) + " +" + added,
                Localization.Get("item.3.desc"), PlayerInventory.GetItemColor(ItemKind.WoodPiece), ItemKind.WoodPiece); // 이름·설명 카드 + 소리
            gameObject.SetActive(false); // 풀·재사용 대상이 아닌 일회용 물체라 끄면 끝이다
        }
        who.FinishInteraction(this);
    }
}
