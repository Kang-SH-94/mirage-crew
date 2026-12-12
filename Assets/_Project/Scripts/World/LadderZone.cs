// =============================================================================
// LadderZone.cs
// 역할: 사다리 앞의 보이지 않는 구역. 이 PC의 플레이어가 들어오면 "사다리에 붙었다"고 알리고, 나가면 뗀다.
//       붙은 동안 PlayerMovement가 중력 대신 W/S로 오르내리게 한다 (점프 키 = 뛰어내리기).
// 붙이는 곳: 사다리 앞에 세운 Trigger 상자(BoxCollider, Is Trigger 켬). 원정 맵 빌더가 만든다.
//
// 다른 사람 대원(네트워크 아바타)에는 PlayerMovement가 없어서 반응하지 않는다.
// 다른 사람의 오르내림은 그 사람 PC가 움직이고, 위치만 받아 온다.
// =============================================================================
using UnityEngine;

[RequireComponent(typeof(BoxCollider))]
public class LadderZone : MonoBehaviour
{
    private void Reset()
    {
        // 컴포넌트를 처음 붙이면 상자를 Trigger로 맞춘다 (손으로 붙일 때 실수 방지)
        GetComponent<BoxCollider>().isTrigger = true;
    }

    // 들어오고 나갈 때 한 번씩만 불린다 (매 프레임이 아니다). TryGetComponent는 없을 때 가비지를 만들지 않는다.
    private void OnTriggerEnter(Collider other)
    {
        if (other.TryGetComponent(out PlayerMovement movement))
        {
            movement.EnterLadder();
        }
    }

    private void OnTriggerExit(Collider other)
    {
        if (other.TryGetComponent(out PlayerMovement movement))
        {
            movement.ExitLadder();
        }
    }
}
