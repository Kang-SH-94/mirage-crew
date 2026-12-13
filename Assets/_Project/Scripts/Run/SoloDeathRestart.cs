// =============================================================================
// SoloDeathRestart.cs
// 역할: 혼자 하기에서 유령이 되면(= 살아 있는 사람이 나 하나뿐인데 쓰러짐) 잠깐 뒤 판을 처음부터 다시 시작한다.
//       씬을 통째로 다시 불러오므로 가방(나무 조각·원석 등), 돈, 보물, 함정, 시간 모두 처음 상태로 돌아간다.
// 붙이는 곳: 15분 큰 맵(넓은 협곡·넓은 테마 맵·넓은 실내 맵)의 플레이어 오브젝트 (WideSceneSetup이 붙인다).
//            원정 맵(Expedition)은 RunDirector가 같은 일을 하므로 붙이지 않는다. 함정 전시장은 제자리 부활이라 붙이지 않는다.
//
// 왜 씬을 다시 불러오나: 각 물체를 하나씩 되돌리면 빠뜨리는 것이 생긴다 (예전에 가방이 안 비워지던 버그).
//   씬 다시 불러오기는 모든 상태를 한 번에 처음으로 돌리는 가장 확실한 방법이다.
// 멀티플레이: 방 안에서는(Netcode가 켜져 있으면) 아무것도 하지 않는다. 다른 대원이 살아 있을 수 있고,
//   방 전체의 새 판 흐름은 아직 없다 (LATER.md "로비 → 새 판 시작 흐름").
// =============================================================================
using Unity.Netcode;
using UnityEngine;
using UnityEngine.SceneManagement;

public class SoloDeathRestart : MonoBehaviour
{
    [SerializeField, Tooltip("내 체력. 유령이 되는 순간을 듣는다 (같은 오브젝트의 PlayerHealth)")]
    private PlayerHealth playerHealth;

    [SerializeField, Min(0f), Tooltip("유령이 된 뒤 다시 시작하기까지 기다리는 시간 (초). 유령 화면을 잠깐 보여 준다")]
    private float restartDelay = 4f;

    private float restartAtTime = -1f;

    private void Awake()
    {
        if (playerHealth == null)
        {
            TryGetComponent(out playerHealth);
        }
        if (playerHealth == null)
        {
            Debug.LogWarning("[SoloDeathRestart] PlayerHealth를 찾지 못했습니다. 맵을 다시 만들어 보세요.");
            enabled = false;
        }
    }

    private void OnEnable()
    {
        if (playerHealth != null)
        {
            playerHealth.BecameGhost += OnBecameGhost;
            playerHealth.Respawned += OnRespawned;
        }
    }

    private void OnDisable()
    {
        if (playerHealth != null)
        {
            playerHealth.BecameGhost -= OnBecameGhost;
            playerHealth.Respawned -= OnRespawned;
        }
    }

    private void OnBecameGhost()
    {
        restartAtTime = Time.time + restartDelay;
    }

    private void OnRespawned()
    {
        restartAtTime = -1f; // 다른 방법으로 살아났으면 취소
    }

    private void Update()
    {
        if (restartAtTime < 0f || Time.time < restartAtTime)
        {
            return;
        }
        restartAtTime = -1f;
        // 방 안(호스트·참가자)이면 건드리지 않는다. 혼자 하기일 때만 다시 시작한다.
        NetworkManager network = NetworkManager.Singleton;
        if (network != null && network.IsListening)
        {
            return;
        }
        Time.timeScale = 1f;
        SceneManager.LoadScene(SceneManager.GetActiveScene().buildIndex);
    }
}
