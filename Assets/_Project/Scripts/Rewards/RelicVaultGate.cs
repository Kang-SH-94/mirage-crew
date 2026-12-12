// =============================================================================
// RelicVaultGate.cs
// 역할: 유물 조각을 야영지에 바칠 때마다 진행 안내("유물 조각 1/3")를 띄우고,
//       마지막 조각까지 모두 바치면 마지막 탈출구 근처의 숨은 보물방을 연다.
// 붙이는 곳: 보상 시스템 오브젝트(RewardSystem). "열릴 보물방" 오브젝트를 vaultRoot에 연결하면 된다.
//
// 보물방은 맵 쪽 작업이 만든다. 그 전에는 vaultRoot가 비어 있어서 안내 글자만 나온다.
//   (방을 만들 때는 처음에 꺼 둔 오브젝트로 만들고 여기에 연결한다. 열리기 전에는 보이지도 닿지도 않게.)
// 몇 조각을 모았는지와 전부 모았는지는 모두가 아는 팀 정보라서 모든 PC가 서버 역할의 소식으로 똑같이 연다.
// =============================================================================
using UnityEngine;

public class RelicVaultGate : MonoBehaviour
{
    [SerializeField, Tooltip("유물 상태를 알려 주는 보상 서버 역할")]
    private RewardAuthority rewards;

    [SerializeField, Tooltip("조각을 모두 바치면 켜지는 보물방 오브젝트. 처음에는 꺼 둔다. 비워 두면 안내 글자만 나온다")]
    private GameObject vaultRoot;

    private int lastDelivered;
    private bool opened;

    private void OnEnable()
    {
        if (rewards != null)
        {
            rewards.RelicStatusChanged += OnRelicStatusChanged;
        }
    }

    private void OnDisable()
    {
        if (rewards != null)
        {
            rewards.RelicStatusChanged -= OnRelicStatusChanged;
        }
    }

    private void OnRelicStatusChanged(int delivered, int total, int pending, int active)
    {
        if (delivered < lastDelivered)
        {
            // 새 판이 시작되어 처음부터 다시 센다 (보물방도 닫아 둔다).
            opened = false;
            if (vaultRoot != null)
            {
                vaultRoot.SetActive(false);
            }
        }
        bool increased = delivered > lastDelivered;
        lastDelivered = delivered;

        PlayerInventory notice = PlayerInventory.Local;
        if (total > 0 && delivered >= total && !opened)
        {
            opened = true;
            if (vaultRoot != null)
            {
                vaultRoot.SetActive(true);
            }
            if (notice != null)
            {
                notice.ShowNotice("relic.vaultOpen");
            }
        }
        else if (increased && notice != null)
        {
            notice.ShowNotice("relic.progress", delivered, total);
        }
    }
}
