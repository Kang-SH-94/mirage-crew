// =============================================================================
// Treasure.cs
// 역할: 보물. 빙글빙글 돌며 위아래로 떠 있다가, 플레이어가 닿으면 돈을 주고 사라진다.
// 붙이는 곳: 보물 오브젝트. Collider가 있어야 하고 Is Trigger를 켜야 한다.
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

    [Header("모양 연출")]
    [SerializeField, Tooltip("초당 회전 각도")]
    private float spinSpeed = 90f;

    [SerializeField, Tooltip("위아래로 떠다니는 높이 (미터)")]
    private float bobHeight = 0.15f;

    [SerializeField, Tooltip("위아래로 떠다니는 빠르기")]
    private float bobSpeed = 2f;

    private Vector3 startPosition;

    private void Reset()
    {
        GetComponent<Collider>().isTrigger = true;
    }

    private void Awake()
    {
        startPosition = transform.position;
    }

    private void Update()
    {
        // 보물이 수백 개가 되면 이 연출을 셰이더로 옮기는 것을 고려한다. 지금 몇 개 수준에서는 비용이 거의 없다.
        Vector3 position = startPosition;
        position.y += Mathf.Sin(Time.time * bobSpeed) * bobHeight;
        transform.position = position;
        transform.Rotate(0f, spinSpeed * Time.deltaTime, 0f, Space.World);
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
