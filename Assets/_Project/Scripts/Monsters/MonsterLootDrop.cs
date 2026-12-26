// =============================================================================
// MonsterLootDrop.cs
// 역할: 여우가 떨어뜨린 돈 주머니. E를 누르면 줍는다. 먼저 줍는 사람이 갖는다 (친구끼리 쟁탈전).
//       안에 얼마가 들었는지는 서버 역할만 알고, 주운 사람에게만 알려 준다.
// 붙이는 곳: MonsterSystem 아래 "LootDrops"의 주머니 오브젝트 (만들기 도구가 몇 개 만들어 꺼 둔다 = 풀).
//
// 판정: 혼자 하기·방장 PC는 서버 역할이 바로 판정하고, 참가자 PC는 요청만 보낸다.
//       화면은 먼저 주머니를 숨겨서 반응이 빠르다. 남이 먼저 주웠으면 돈이 안 들어올 뿐이다.
// =============================================================================
using UnityEngine;

public class MonsterLootDrop : Interactable
{
    [SerializeField, Tooltip("판정을 맡은 몬스터 서버 역할")]
    private MonsterDirector director;

    /// <summary>풀 안 번호. 만들기 도구가 순서대로 붙인다.</summary>
    public int DropId { get; set; }

    [SerializeField, Tooltip("떨어뜨릴 때 땅까지 떨어지게 하는 중력 부품 (맵 빌더가 연결한다)")]
    private GravityDrop gravityDrop;

    public override string GetPromptKey(PlayerInteractor who)
    {
        return "interact.pickup";
    }

    public override bool CanInteract(PlayerInteractor who)
    {
        return who.CarriedRelic == null;
    }

    public override void BeginInteraction(PlayerInteractor who)
    {
        // 짧게 줍고 끝. 판정은 서버 역할에 맡긴다.
        director.ClaimDrop(DropId);
        gameObject.SetActive(false);
        who.FinishInteraction(this);
    }

    /// <summary>서버 소식: 이 자리에 주머니가 떨어졌다.</summary>
    public void ShowAt(Vector3 position)
    {
        transform.position = position;
        gameObject.SetActive(true);
        if (gravityDrop != null)
        {
            // 여우 입에서 살짝 튀어 떨어진다. 방향은 자리에서 정해서(무작위 아님) 모든 PC에서 같은 모양으로 놓인다.
            float yaw = Mathf.Repeat(position.x * 37f + position.z * 53f, 360f);
            gravityDrop.Launch(position + Vector3.up * 0.3f, Vector3.up * 1.5f, yaw, 0f);
        }
    }

    /// <summary>서버 소식: 누가 주워 갔다.</summary>
    public void Hide()
    {
        gameObject.SetActive(false);
    }
}
