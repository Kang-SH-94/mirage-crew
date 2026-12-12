// =============================================================================
// LadderZone.cs
// 역할: 사다리 앞의 보이지 않는 구역. 이 PC의 플레이어가 안에 있는 동안 "사다리에 붙어 있다"고 알린다.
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

    // 구역 안에 있는 동안 물리 틱마다 불린다. 들어옴/나감만 세면 부활(순간이동) 뒤 구역 안에 서 있을 때
    // "들어옴"이 오지 않아 못 오르는 버그가 있었다 (테스트 지적). 사다리 근처에 있을 때만 불리므로 부담이 작고,
    // TryGetComponent는 없을 때도 가비지를 만들지 않는다.
    private void OnTriggerStay(Collider other)
    {
        if (other.TryGetComponent(out PlayerMovement movement))
        {
            movement.TouchLadder();
        }
    }
}
