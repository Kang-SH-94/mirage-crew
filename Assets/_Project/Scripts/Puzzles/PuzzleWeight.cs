// =============================================================================
// PuzzleWeight.cs
// 역할: 발판(PressurePlate)을 누를 수 있는 무거운 돌이라는 표시. 혼자 할 때 발판 하나를 이 돌로 눌러 둔다.
// 붙이는 곳: 밀 수 있는 돌 (Rigidbody + Collider가 같이 붙어 있다). 유적 빌더가 만든다.
//            사람이 미는 힘은 플레이어 쪽 PlayerWeightPusher가 준다.
// =============================================================================
using UnityEngine;

[RequireComponent(typeof(Rigidbody))]
public class PuzzleWeight : MonoBehaviour
{
    [SerializeField, Tooltip("사람이 밀 때 돌이 움직이는 속도 (미터/초). 사람 걷는 속도보다 느리게 해서 무거워 보이게")]
    private float pushSpeed = 1.3f;

    private Rigidbody body;

    public float PushSpeed => pushSpeed;
    public Rigidbody Body => body;

    private void Awake()
    {
        body = GetComponent<Rigidbody>();
    }
}
