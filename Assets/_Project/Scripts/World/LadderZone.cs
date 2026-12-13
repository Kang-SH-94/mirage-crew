// =============================================================================
// LadderZone.cs
// 역할: 사다리 앞의 보이지 않는 구역. 이 PC의 플레이어가 안에 있는 동안 "사다리에 붙어 있다"고 알린다.
//       붙은 동안 PlayerMovement가 중력 대신 W/S로 오르내리게 한다 (점프 키 = 뛰어내리기).
// 붙이는 곳: 사다리 앞에 세운 Trigger 상자(BoxCollider, Is Trigger 켬). 원정 맵 빌더가 만든다.
//           상자의 z축(앞뒤)이 사다리에서 멀어지는 방향이어야 한다: 그 방향으로 몸이 빠지지 않게 붙잡는다.
//
// 다른 사람 대원(네트워크 아바타)에는 PlayerMovement가 없어서 반응하지 않는다.
// 다른 사람의 오르내림은 그 사람 PC가 움직이고, 위치만 받아 온다.
// =============================================================================
using UnityEngine;

[RequireComponent(typeof(BoxCollider))]
public class LadderZone : MonoBehaviour
{
    // 구역 깊이의 절반 (월드 미터). 사다리에서 앞뒤로 빠지지 않게 PlayerMovement에 넘긴다.
    // 시작할 때 한 번 잰다 (구역은 움직이지 않는다).
    private float halfDepth = 0.5f;
    // 구역 폭의 절반 (옆으로 비껴 나가면 사다리에서 떨어지게 PlayerMovement에 넘긴다)
    private float halfWidth = 0.5f;

    private void Awake()
    {
        BoxCollider box = GetComponent<BoxCollider>();
        halfDepth = box.size.z * Mathf.Abs(transform.lossyScale.z) * 0.5f;
        halfWidth = box.size.x * Mathf.Abs(transform.lossyScale.x) * 0.5f;
        // 구역 가운데가 상자 가운데와 다르면(center 값) 그만큼 기준점이 틀어지니 경고한다
        if (box.center.sqrMagnitude > 0.0001f)
        {
            Debug.LogWarning("[사다리] LadderZone 상자의 center가 0이 아닙니다. 앞뒤 붙잡기 기준이 틀어질 수 있습니다: " + name, this);
        }
    }

    private void Reset()
    {
        // 컴포넌트를 처음 붙이면 상자를 Trigger로 맞춘다 (손으로 붙일 때 실수 방지)
        GetComponent<BoxCollider>().isTrigger = true;
    }

    // 구역 안에 있는 동안 물리 틱마다 불린다. 들어옴/나감만 세면 부활(순간이동) 뒤 구역 안에 서 있을 때
    // "들어옴"이 오지 않아 못 오르는 버그가 있었다 (테스트 지적). 사다리 근처에 있을 때만 불리므로 부담이 작고,
    // TryGetComponent는 없을 때도 가비지를 만들지 않는다.
    private void OnTriggerStay(Collider other)
    {
        if (other.TryGetComponent(out PlayerMovement movement))
        {
            movement.TouchLadder(transform, halfDepth, halfWidth);
        }
    }
}
