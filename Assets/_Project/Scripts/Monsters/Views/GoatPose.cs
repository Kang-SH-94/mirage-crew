// =============================================================================
// GoatPose.cs
// 역할: 뿔바위 산양의 자세. 풀 뜯기(고개 숙임), 앞발 구르기(돌진 예고: 고개를 낮추고 오른 앞발로 땅을 긁음),
//       돌진(고개 숙이고 전속력), 어지러움(고개 비틀비틀).
//       앞발 구르기는 뒤에서·멀리서도 보이게 크게 움직인다 (피할 신호라서 잘 보여야 한다).
// 붙이는 곳: 산양 몬스터 루트 (MonsterShapeBuilder가 붙인다).
// =============================================================================
using UnityEngine;

public class GoatPose : MonsterPose
{
    [SerializeField, Tooltip("몸통")] private Transform body;
    [SerializeField, Tooltip("머리 (뿔 포함)")] private Transform head;
    [SerializeField, Tooltip("다리 넷: 앞왼, 앞오, 뒤왼, 뒤오")] private Transform[] legs;
    [SerializeField, Tooltip("다리를 흔드는 빠르기")] private float strideRate = 1.6f;

    private Quaternion bodyRest, headRest;
    private Quaternion[] legRest;
    private float gaitPhase;
    private float headDown; // 0 = 고개 듦, 1 = 숙임

    private void Awake()
    {
        bodyRest = Rest(body);
        headRest = Rest(head);
        legRest = new Quaternion[legs.Length];
        for (int i = 0; i < legs.Length; i++)
        {
            legRest[i] = Rest(legs[i]);
        }
    }

    public override void Animate(MonsterState state, float stateTime, float moveSpeed, float time)
    {
        gaitPhase += moveSpeed * strideRate * Time.deltaTime * Mathf.PI;
        float swing = Mathf.Clamp(moveSpeed * 4f, 0f, 45f);
        for (int i = 0; i < legs.Length; i++)
        {
            float phase = (i == 0 || i == 3) ? 0f : Mathf.PI;
            float angle = Mathf.Sin(gaitPhase + phase) * swing;
            if (state == MonsterState.Alert && i == 1)
            {
                // 오른 앞발로 땅 긁기: 앞으로 들었다가 뒤로 긁는 큰 동작을 반복
                angle = Mathf.Sin(stateTime * 9f) * 35f - 10f;
            }
            Turn(legs[i], legRest[i], angle, 0f, 0f);
        }

        float targetHead;
        switch (state)
        {
            case MonsterState.Alert:
            case MonsterState.Act:
                targetHead = 1f; // 뿔을 앞으로
                break;
            case MonsterState.Idle:
                // 몇 초마다 고개 숙여 풀 뜯기
                targetHead = Mathf.Sin(time * 0.5f) > 0.2f ? 0.8f : 0f;
                break;
            default:
                targetHead = 0f;
                break;
        }
        headDown = Approach(headDown, targetHead, 8f);
        float roll = state == MonsterState.Stunned ? Mathf.Sin(time * 8f) * 20f : 0f;
        Turn(head, headRest, headDown * 35f, 0f, roll);

        // 돌진 중 몸을 살짝 앞으로 기울인다. 예고 중에는 뒷다리에 힘을 주듯 엉덩이를 낮춘다.
        float lean = state == MonsterState.Act ? 6f : (state == MonsterState.Alert ? -4f : 0f);
        Turn(body, bodyRest, lean, 0f, 0f);
    }
}
