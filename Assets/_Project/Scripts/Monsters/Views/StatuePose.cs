// =============================================================================
// StatuePose.cs
// 역할: 수호 석상의 자세. 멈춰 있을 때는 완전히 굳어 있고, 움직일 때(아무도 안 볼 때)만
//       돌이 갈리듯 아주 조금 좌우로 흔들리며 미끄러진다. 고개는 노리는 쪽을 향한 채 굳는다.
//       "보고 있을 땐 절대 안 움직인다"가 규칙이라 멈춤은 즉시 (부드럽게 줄이지 않는다).
// 붙이는 곳: 석상 몬스터 루트 (MonsterShapeBuilder가 붙인다).
// =============================================================================
using UnityEngine;

public class StatuePose : MonsterPose
{
    [SerializeField, Tooltip("석상 몸 (받침 위의 모든 조각)")] private Transform body;
    [SerializeField, Tooltip("움직일 때 좌우로 흔들리는 각도 (도). 은은하게")] private float grindAngle = 1.5f;

    private Quaternion bodyRest;

    private void Awake()
    {
        bodyRest = Rest(body);
    }

    public override void Animate(MonsterState state, float stateTime, float moveSpeed, float time)
    {
        bool moving = (state == MonsterState.Act || state == MonsterState.Return) && moveSpeed > 0.1f;
        float roll = moving ? Mathf.Sin(time * 11f) * grindAngle : 0f;
        Turn(body, bodyRest, 0f, 0f, roll);
    }
}
