// =============================================================================
// MirageSabotageAuthority.cs
// 역할: 신기루의 방해 행동 "가짜 함정 심기"를 판정하는 서버 역할.
//       신기루가 발밑 근처 땅에 손을 짚고 무언가를 심으면(MiragePlanter), 그 자리에 다른 모든 대원의 눈에만 보이는
//       가짜 함정이 생긴다. 지역마다 횟수(기본 2번)와 대기 시간(20초)이 있다 (기획서: 너무 강하지 않게 횟수 제한).
// 붙이는 곳: 씬의 RewardSystem 오브젝트 (신기루 역할 만들기 도구가 MirageRoleAuthority 옆에 붙인다).
//
// 누가 무엇을 모르게 되나 (CLAUDE.md 0번, 7번):
//   - 진짜 신기루인지, 남은 횟수는 방장·혼자 PC의 이 코드만 판정한다. 결과와 남은 횟수는 신기루 본인에게만 간다.
//   - 다른 대원은 그 자리에 함정이 "있다"고 본다. 모두 같은 자리에 보여서 서로 확인해도 진짜 같다.
//     신기루 화면에만 없다 → "너는 왜 저 함정이 안 보인다고 해?" 같은 의심거리가 된다.
//   - 심는 자세(두 손으로 땅 짚기)는 남의 화면에도 보인다(ActionPoseNetworkChannel). 들키면 의심받는다.
// 성능: 요청이 올 때만 일한다. Update가 없다.
// =============================================================================
using UnityEngine;

public class MirageSabotageAuthority : MonoBehaviour
{
    // 심기 결과 (네트워크로 보내기 쉽게 byte)
    public const byte PlantDone = 0;
    public const byte PlantNoneLeft = 1;
    public const byte PlantWait = 2;
    public const byte PlantTooFar = 3;
    public const byte PlantNotMirage = 4;
    public const byte PlantExiled = 5;   // 추방된 신기루는 방해 행동을 못 한다 (추방 투표가 맞았을 때의 보상)

    [SerializeField, Min(0), Tooltip("지역마다 가짜 함정을 심을 수 있는 횟수. 기획서: 너무 강하지 않게 제한")]
    private int plantsPerRegion = 2;

    [SerializeField, Min(0f), Tooltip("한 번 심은 뒤 다시 심을 때까지 (초). 한곳에 몰아 심지 못하게")]
    private float plantCooldownSeconds = 20f;

    [SerializeField, Min(1f), Tooltip("심는 사람 몸에서 이 거리(미터) 안에만 심을 수 있다 (손 닿는 곳 + 네트워크 오차 여유)")]
    private float maxPlantDistance = 6f;

    [Header("연결 (신기루 역할 만들기 도구가 채운다)")]
    [SerializeField, Tooltip("보상 서버 역할. 접속 번호 ↔ 장부 칸을 바꿀 때 쓴다")]
    private RewardAuthority rewards;

    [SerializeField, Tooltip("신기루 역할 서버. 누가 신기루인지 여기서만 묻는다")]
    private MirageRoleAuthority roles;

    [SerializeField, Tooltip("이 PC의 신기루 한 줄 (남은 횟수 표시)")]
    private MirageRoleCardView card;

    private HallucinationAuthority hallucination;
    private ExileVoteAuthority exileVote; // 없을 수도 있다 (시험 맵)

    // 서버 쪽 (방장·혼자 PC)
    private int plantsLeft;
    private float nextPlantTime;

    private void Awake()
    {
        hallucination = FindAnyObjectByType<HallucinationAuthority>();
        exileVote = FindAnyObjectByType<ExileVoteAuthority>();
    }

    private void OnEnable()
    {
        if (roles != null)
        {
            roles.ServerMirageChanged += HandleMirageChanged;
        }
        if (hallucination != null)
        {
            hallucination.RegionStarted += HandleRegionStarted;
        }
    }

    private void OnDisable()
    {
        if (roles != null)
        {
            roles.ServerMirageChanged -= HandleMirageChanged;
        }
        if (hallucination != null)
        {
            hallucination.RegionStarted -= HandleRegionStarted;
        }
    }

    // ---------------------------------------------------------------- 서버: 횟수 채우기

    private void HandleMirageChanged(int mirageSlot)
    {
        RefillAndTell();
    }

    // 새 지역: 횟수를 다시 채운다 (지난 지역에 심은 가짜는 지역 시작 때 화면이 새로 정해지며 사라진다)
    private void HandleRegionStarted()
    {
        RefillAndTell();
    }

    private void RefillAndTell()
    {
        plantsLeft = plantsPerRegion;
        nextPlantTime = 0f;
        int slot = roles != null ? roles.ServerMirageSlot : MirageRoleRules.NoMirage;
        if (slot != MirageRoleRules.NoMirage)
        {
            SendResult(slot, byte.MaxValue); // 결과 안내 없이 남은 횟수만 알린다
        }
    }

    // ---------------------------------------------------------------- 요청 받기

    /// <summary>이 PC의 나(신기루)가 심기를 마쳤을 때 MiragePlanter가 부른다.</summary>
    public void RequestPlant(Vector3 position, float yawDegrees)
    {
        if (rewards != null && rewards.IsClientMode)
        {
            MirageRoleNetworkChannel channel = roles != null ? roles.LocalChannel : null;
            if (channel != null)
            {
                channel.RequestPlant(position, yawDegrees);
            }
            return;
        }
        Transform self = PlayerInventory.Local != null ? PlayerInventory.Local.transform : transform;
        Judge(RewardPlayerSlots.LocalSlot, HallucinationAuthority.LocalPlayerKey, self.position, position, yawDegrees);
    }

    /// <summary>방장 PC: 참가자(신기루라고 주장하는 사람)의 요청. 위치는 방장 PC가 아는 그 대원의 위치를 쓴다.</summary>
    public void ServerHandlePlant(ulong clientId, Vector3 requesterPosition, Vector3 position, float yawDegrees)
    {
        if (rewards == null || rewards.IsClientMode)
        {
            return;
        }
        int slot = rewards.ServerSlotOfClient(clientId);
        if (slot == RewardPlayerSlots.NoSlot)
        {
            return;
        }
        Judge(slot, clientId, requesterPosition, position, yawDegrees);
    }

    private void Judge(int slot, ulong hallucinationKey, Vector3 requesterPosition, Vector3 position, float yawDegrees)
    {
        if (roles == null || roles.ServerMirageSlot != slot)
        {
            SendResult(slot, PlantNotMirage); // 신기루가 아닌 사람이 보낸 요청 (조작된 요청)
            return;
        }
        if (exileVote != null && exileVote.ServerIsSlotExiled(slot))
        {
            SendResult(slot, PlantExiled);
            return;
        }
        if (plantsLeft <= 0)
        {
            SendResult(slot, PlantNoneLeft);
            return;
        }
        if (Time.time < nextPlantTime)
        {
            SendResult(slot, PlantWait);
            return;
        }
        if ((position - requesterPosition).sqrMagnitude > maxPlantDistance * maxPlantDistance)
        {
            SendResult(slot, PlantTooFar);
            return;
        }
        plantsLeft--;
        nextPlantTime = Time.time + plantCooldownSeconds;
        if (hallucination != null)
        {
            hallucination.ServerAddPlantedTrap(hallucinationKey, position, yawDegrees);
        }
        SendResult(slot, PlantDone);
    }

    // 신기루 본인에게만 결과와 남은 횟수를 보낸다. result가 byte.MaxValue면 안내 없이 횟수만.
    private void SendResult(int slot, byte result)
    {
        if (slot == RewardPlayerSlots.LocalSlot)
        {
            ClientReceivePlantResult(result, plantsLeft, plantsPerRegion);
            return;
        }
        MirageRoleNetworkChannel channel = roles != null ? roles.ServerChannelOf(rewards.ServerClientIdOfSlot(slot)) : null;
        if (channel != null)
        {
            channel.SendPlantResultToOwner(result, plantsLeft, plantsPerRegion);
        }
    }

    // ---------------------------------------------------------------- 신기루 본인 PC

    /// <summary>이번 지역에 남은 심기 횟수 (이 PC의 내가 신기루일 때만 뜻이 있다)</summary>
    public int LocalPlantsLeft { get; private set; }

    public void ClientReceivePlantResult(byte result, int left, int max)
    {
        LocalPlantsLeft = left;
        if (card != null)
        {
            card.SetPlantsLeft(left, max);
        }
        if (PlayerInventory.Local == null)
        {
            return;
        }
        switch (result)
        {
            case PlantDone:
                PlayerInventory.Local.ShowNotice("mirage.plant.done", left);
                break;
            case PlantNoneLeft:
                PlayerInventory.Local.ShowNotice("mirage.plant.none");
                break;
            case PlantWait:
                PlayerInventory.Local.ShowNotice("mirage.plant.wait");
                break;
            case PlantTooFar:
                PlayerInventory.Local.ShowNotice("mirage.plant.far");
                break;
            case PlantExiled:
                PlayerInventory.Local.ShowNotice("mirage.plant.exiled");
                break;
        }
    }
}
