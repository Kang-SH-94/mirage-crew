// =============================================================================
// InstantRespawn.cs
// 역할: 쓰러지면 잠깐 뒤 그 자리에서 바로 다시 살아난다 (체력 가득). 유령이 되지 않는다.
//       함정을 시험하는 "테스트 전용 맵"에서 죽을 때마다 처음부터 걷지 않게 하려고 쓴다.
// 붙이는 곳: 함정 전시장(Region_TrapGallery)의 플레이어 오브젝트 (TrapGallerySceneBuilder가 붙인다).
//            실제 게임 맵에는 붙이지 않는다 (거기서는 죽으면 유령이 되고 판이 다시 시작된다).
//
// 어떻게: PlayerHealth의 Died 소식을 듣고, 쓰러지는 동작을 잠깐(reviveDelay) 보여 준 뒤 PlayerHealth.Revive를 부른다.
//   떨어져 죽었으면 맵 밖이라 마지막으로 땅에 서 있던 자리로 돌아온다.
// =============================================================================
using UnityEngine;

public class InstantRespawn : MonoBehaviour
{
    [SerializeField, Tooltip("내 체력 (같은 오브젝트의 PlayerHealth). 비워 두면 자동으로 찾는다")]
    private PlayerHealth playerHealth;

    [SerializeField, Min(0f), Tooltip("쓰러진 뒤 다시 일어나기까지 기다리는 시간 (초). 쓰러지는 동작을 잠깐 보여 준다. 0이면 바로")]
    private float reviveDelay = 0.8f;

    private float reviveAtTime = -1f;
    private DeathCause lastCause;

    private void Awake()
    {
        if (playerHealth == null)
        {
            TryGetComponent(out playerHealth);
        }
        if (playerHealth == null)
        {
            Debug.LogWarning("[InstantRespawn] PlayerHealth를 찾지 못했습니다. 맵을 다시 만들어 보세요.");
            enabled = false;
        }
    }

    private void OnEnable()
    {
        if (playerHealth != null)
        {
            playerHealth.Died += OnDied;
        }
    }

    private void OnDisable()
    {
        if (playerHealth != null)
        {
            playerHealth.Died -= OnDied;
        }
    }

    private void OnDied(DeathCause cause)
    {
        lastCause = cause;
        reviveAtTime = Time.time + reviveDelay;
    }

    private void Update()
    {
        if (reviveAtTime < 0f || Time.time < reviveAtTime)
        {
            return;
        }
        reviveAtTime = -1f;
        // 떨어져 죽었으면 지금 자리는 맵 밖이다: 마지막으로 서 있던 자리로. 아니면 쓰러진 그 자리에서.
        Vector3 position = lastCause == DeathCause.Fall ? playerHealth.LastSafePosition : transform.position;
        playerHealth.Revive(position);
    }
}
