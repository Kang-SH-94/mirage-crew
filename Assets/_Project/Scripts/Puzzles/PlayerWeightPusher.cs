// =============================================================================
// PlayerWeightPusher.cs
// 역할: 플레이어가 무거운 돌(PuzzleWeight)에 몸을 대고 걸으면 그 방향으로 돌을 민다.
//       CharacterController는 물리 물체를 스스로 밀지 못해서, 부딪힐 때 돌에 속도를 직접 준다.
// 붙이는 곳: 플레이어 (CharacterController와 같은 오브젝트). 지역 테스트 맵 만들기 도구가 붙인다.
// =============================================================================
using UnityEngine;

[RequireComponent(typeof(CharacterController))]
public class PlayerWeightPusher : MonoBehaviour
{
    // OnControllerColliderHit: CharacterController가 Move 중에 무언가에 부딪힐 때 유니티가 불러 준다.
    private void OnControllerColliderHit(ControllerColliderHit hit)
    {
        // 발밑(위에서 누르는 방향)으로 닿은 것은 밀지 않는다. 돌 위에 올라섰을 때 돌이 미끄러지면 안 된다.
        if (hit.moveDirection.y < -0.3f)
        {
            return;
        }
        Rigidbody body = hit.rigidbody;
        if (body == null || body.isKinematic)
        {
            return;
        }
        // 부딪힐 때만 불리므로 GetComponent 비용은 작다
        PuzzleWeight weight = body.GetComponent<PuzzleWeight>();
        if (weight == null)
        {
            return;
        }
        Vector3 push = new Vector3(hit.moveDirection.x, 0f, hit.moveDirection.z);
        if (push.sqrMagnitude < 0.0001f)
        {
            return;
        }
        // 위아래 속도(떨어지는 중력)는 그대로 두고 옆 속도만 바꾼다
        Vector3 velocity = push.normalized * weight.PushSpeed;
        velocity.y = body.linearVelocity.y;
        body.linearVelocity = velocity;
        weight.MarkPushedLocally(); // 멈추면 그 자리를 다른 PC에 알린다
    }
}
