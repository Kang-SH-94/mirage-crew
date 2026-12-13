// =============================================================================
// RewardWorldSync.cs
// 역할: 씬 속 보상 물체(보물, 상자, 유물)를 번호로 찾아서, 서버가 알려 준 소식을 화면에 반영한다.
//       "3번 보물을 누가 주웠다", "1번 상자가 열렸다", "0번 유물을 누가 들었다/내려놓았다" 같은 소식이다.
// 붙이는 곳: 붙이지 않는다. RewardAuthority가 하나 만들어서 쓴다.
//
// 이 스크립트는 판정을 하지 않는다. 판정은 RewardAuthority(방장 PC)가 하고, 여기는 결과를 보여 주기만 한다.
// 소식에는 번호·위치·누가 했는지만 있고 금액은 없다 (금액은 본인에게만 따로 간다).
// =============================================================================
using UnityEngine;

public class RewardWorldSync
{
    private readonly TreasurePickup[] pickups;
    private readonly RewardChest[] chests;
    private readonly HeavyRelic[] relics;

    public RewardWorldSync(int pickupCount, int chestCount, int relicCount)
    {
        pickups = new TreasurePickup[pickupCount];
        chests = new RewardChest[chestCount];
        relics = new HeavyRelic[relicCount];
    }

    public int RelicCount => relics.Length;

    // ---------------------------------------------------------------- 등록 (물체의 Start에서)

    public void RegisterPickup(int id, TreasurePickup pickup)
    {
        if (IsValid(id, pickups.Length))
        {
            pickups[id] = pickup;
        }
    }

    public void RegisterChest(int id, RewardChest chest)
    {
        if (IsValid(id, chests.Length))
        {
            chests[id] = chest;
        }
    }

    public void RegisterRelic(int id, HeavyRelic relic)
    {
        if (IsValid(id, relics.Length))
        {
            relics[id] = relic;
        }
    }

    // ---------------------------------------------------------------- 처음 상태로

    /// <summary>모든 보상 물체를 처음 상태로 되돌린다 (방에 들어가거나, 남의 방에서 나와 혼자 하기로 돌아올 때).</summary>
    public void ResetAll()
    {
        for (int i = 0; i < pickups.Length; i++)
        {
            if (pickups[i] != null)
            {
                pickups[i].ResetToStart();
            }
        }
        for (int i = 0; i < chests.Length; i++)
        {
            if (chests[i] != null)
            {
                chests[i].ResetToStart();
            }
        }
        for (int i = 0; i < relics.Length; i++)
        {
            if (relics[i] != null)
            {
                relics[i].ResetToStart();
            }
        }
    }

    // ---------------------------------------------------------------- 소식 반영

    public void ApplyPickupTaken(int id)
    {
        if (IsValid(id, pickups.Length) && pickups[id] != null)
        {
            pickups[id].ApplyTakenByOther();
        }
    }

    /// <summary>아무도 안 주운 보물이 땅속으로 가라앉는다 (모든 PC에서 같은 모습).</summary>
    public void ApplyPickupFaded(int id)
    {
        if (IsValid(id, pickups.Length) && pickups[id] != null)
        {
            pickups[id].ApplyFadedAway();
        }
    }

    /// <summary>보물 자리. 씬에 없는 번호면 false.</summary>
    public bool TryGetPickupPosition(int id, out Vector3 position)
    {
        if (IsValid(id, pickups.Length) && pickups[id] != null)
        {
            position = pickups[id].transform.position;
            return true;
        }
        position = Vector3.zero;
        return false;
    }

    public int PickupCount => pickups.Length;

    public void ApplyChestEmptied(int id)
    {
        if (IsValid(id, chests.Length) && chests[id] != null)
        {
            chests[id].ApplyEmptiedByOther();
        }
    }

    public void ApplyChestDenied(int id)
    {
        if (IsValid(id, chests.Length) && chests[id] != null)
        {
            chests[id].ApplyDenied();
        }
    }

    /// <summary>다른 사람(접속 번호 carrierClientId)이 유물을 들었다. 그 사람 대원을 찾아 따라가게 한다.</summary>
    public void ApplyRelicCarried(int id, ulong carrierClientId)
    {
        if (IsValid(id, relics.Length) && relics[id] != null)
        {
            relics[id].ApplyCarriedByOther(FindAvatarBody(carrierClientId));
        }
    }

    public void ApplyRelicPlaced(int id, Vector3 position, float yawDegrees, bool delivered)
    {
        if (IsValid(id, relics.Length) && relics[id] != null)
        {
            relics[id].ApplyPlacedByOther(position, yawDegrees, delivered);
        }
    }

    public void MarkRelicDelivered(int id)
    {
        if (IsValid(id, relics.Length) && relics[id] != null)
        {
            relics[id].MarkDeliveredIfResting();
        }
    }

    public void ApplyRelicDenied(int id)
    {
        if (IsValid(id, relics.Length) && relics[id] != null)
        {
            relics[id].ApplyDenied();
        }
    }

    /// <summary>방장 PC: 나간 사람이 들고 있던 유물을 땅에 떨어뜨리고, 떨어진 자리를 알려 준다.</summary>
    public bool DropRelicOfLeaver(int id, out Vector3 position, out float yawDegrees)
    {
        position = Vector3.zero;
        yawDegrees = 0f;
        if (!IsValid(id, relics.Length) || relics[id] == null)
        {
            return false;
        }
        relics[id].DropFromLeaver(out position, out yawDegrees);
        return true;
    }

    /// <summary>유물이 지금 놓인 자리와 방향 (내려놓았다는 요청이나 늦게 들어온 사람에게 보낼 때)</summary>
    public void GetRelicPose(int id, out Vector3 position, out float yawDegrees)
    {
        if (IsValid(id, relics.Length) && relics[id] != null)
        {
            Transform relic = relics[id].transform;
            position = relic.position;
            yawDegrees = relic.eulerAngles.y;
            return;
        }
        position = Vector3.zero;
        yawDegrees = 0f;
    }

    // ---------------------------------------------------------------- 도움 함수

    // 접속 번호로 그 사람의 네트워크 대원을 찾는다.
    // 유물을 들 때만(드문 일) 부르므로 씬 전체를 찾아도 성능 문제가 없다. 매 프레임 부르면 안 된다.
    private static Transform FindAvatarBody(ulong clientId)
    {
        NetworkCrewAvatar[] avatars = Object.FindObjectsByType<NetworkCrewAvatar>(FindObjectsSortMode.None);
        for (int i = 0; i < avatars.Length; i++)
        {
            if (avatars[i].IsSpawned && avatars[i].OwnerClientId == clientId)
            {
                return avatars[i].transform;
            }
        }
        return null;
    }

    private static bool IsValid(int index, int length)
    {
        return index >= 0 && index < length;
    }
}
