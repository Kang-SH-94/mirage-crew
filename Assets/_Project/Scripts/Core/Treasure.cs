// =============================================================================
// Treasure.cs
// 역할: 진짜 보물. 플레이어가 닿으면 돈을 주고 사라진다.
// 붙이는 곳: 보물 오브젝트. Collider가 있어야 하고 Is Trigger를 켜야 한다.
//           빙글빙글 도는 움직임은 같은 오브젝트에 FloatingSpin을 같이 붙여서 낸다.
//
// 사라질 때 Destroy가 아니라 SetActive(false)로 끈다.
// 이유: Destroy는 메모리 정리(가비지) 비용이 생기고, 나중에 오브젝트 풀로 재사용하려면 꺼 두는 방식이 맞다.
// =============================================================================
using UnityEngine;

[RequireComponent(typeof(Collider))]
public class Treasure : MonoBehaviour
{
    [SerializeField, Tooltip("주웠을 때 얻는 돈")]
    private int value = 10;

    private void Reset()
    {
        GetComponent<Collider>().isTrigger = true;
    }

    private void OnTriggerEnter(Collider other)
    {
        if (!other.TryGetComponent(out PlayerWallet wallet))
        {
            return;
        }

        wallet.AddMoney(value);
        gameObject.SetActive(false);
    }
}
