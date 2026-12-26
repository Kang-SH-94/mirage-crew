// =============================================================================
// FoxPose.cs
// 역할: 모래 도둑 여우의 자세. 걷기·달리기 다리, 살금살금(몸 낮추기), 헐떡임(고개 숙이고 빠른 숨),
//       어지러움(고개 흔들기), 입에 문 돈 주머니(도망·헐떡일 때만 보인다).
// 붙이는 곳: 여우 몬스터 루트 (MonsterShapeBuilder가 붙이고 조각을 연결한다).
// =============================================================================
using UnityEngine;

public class FoxPose : MonsterPose
{
    [SerializeField, Tooltip("몸통 (다리·머리·꼬리의 부모)")] private Transform body;
    [SerializeField, Tooltip("머리")] private Transform head;
    [SerializeField, Tooltip("꼬리")] private Transform tail;
    [SerializeField, Tooltip("다리 넷: 앞왼, 앞오, 뒤왼, 뒤오")] private Transform[] legs;
    [SerializeField, Tooltip("입에 문 돈 주머니")] private GameObject pouch;
    [SerializeField, Tooltip("네 다리 걸음 (걷기 → 속보 → 질주)")] private FourLegGait gait = new FourLegGait(0.44f, 3f, 7f, 0.06f);
    [SerializeField, Tooltip("살금살금 때 몸을 낮추는 높이(m). 다리를 그만큼 벌려 발은 땅에 남는다")] private float crouchDepth = 0.07f;

    private Quaternion bodyRest, headRest, tailRest;
    private Quaternion[] legRest;
    private Vector3 bodyRestPosition;
    private float crouch; // 0 = 보통, 1 = 바짝 낮춤 (살금살금)

    private void Awake()
    {
        bodyRest = Rest(body);
        headRest = Rest(head);
        tailRest = Rest(tail);
        bodyRestPosition = body != null ? body.localPosition : Vector3.zero;
        legRest = new Quaternion[legs.Length];
        for (int i = 0; i < legs.Length; i++)
        {
            legRest[i] = Rest(legs[i]);
        }
        gait.Setup(legs);
    }

    // 앞발과 뒷발 사이 거리의 절반 (비탈에서 몸을 눕힐 때 쓴다). 만들기 도구의 다리 자리 z = ±0.19
    public override float HalfBodyLength => 0.19f;

    public override void Animate(MonsterState state, float stateTime, float moveSpeed, float time)
    {
        bool carrying = state == MonsterState.Flee || state == MonsterState.Tired;
        if (pouch != null && pouch.activeSelf != carrying)
        {
            pouch.SetActive(carrying);
        }

        // 살금살금(Act)은 낮게, 덮치기 예고(Alert)는 바짝 엎드렸다가 뛰어들 때 몸을 편다
        float crouchGoal = state == MonsterState.Act ? 1f : 0f;
        if (state == MonsterState.Alert)
        {
            crouchGoal = stateTime < 0.7f ? 1.6f : 0f;
        }
        crouch = Approach(crouch, crouchGoal, 8f);
        float strideDrop = gait.Advance(moveSpeed, Time.deltaTime, out float travel, out float duty);

        // 몸을 낮추면 앞다리는 앞으로, 뒷다리는 뒤로 벌려 발이 땅에 남게 한다.
        // 예전에는 몸만 내려서 발(검은 양말)이 땅 속에 묻혀 다리가 짧고 몸이 땅에 붙어 보였다 (테스트 지적: 여우 디자인이 이상해)
        float drop = crouch * crouchDepth;
        float splay = MonsterRuleMath.CrouchLegSplayDegrees(drop, gait.LegLength)
            * Mathf.Lerp(1f, 0.4f, moveSpeed / 3f); // 걷는 동안은 덜 벌린다: 다 벌리면 앞뒤로 디딜 자리가 남지 않는다
        float breathe = state == MonsterState.Tired ? Mathf.Sin(time * 14f) * 0.012f : 0f; // 헐떡이면 배가 빠르게 들썩
        float bodyHeight = breathe - drop - strideDrop;
        for (int i = 0; i < legs.Length; i++)
        {
            float spread = i < 2 ? -splay : splay; // X축 +회전은 발을 뒤로 보낸다
            gait.PlaceLeg(legs[i], legRest[i], i, moveSpeed, travel, duty, bodyHeight, spread);
        }

        // 몸: 살금살금이면 낮게, 달리면 보폭만큼 낮게.
        if (body != null)
        {
            body.localPosition = bodyRestPosition + new Vector3(0f, bodyHeight, 0f);
        }
        Turn(body, bodyRest, crouch * 3f, 0f, 0f);

        // 머리
        float headPitch = 0f, headYaw = 0f, headRoll = 0f;
        switch (state)
        {
            case MonsterState.Idle:
                headYaw = Mathf.Sin(time * 0.7f) * 25f; // 두리번
                break;
            case MonsterState.Act:
                headPitch = 8f; // 목을 빼고 노려본다
                break;
            case MonsterState.Alert:
                headPitch = stateTime < 0.7f ? 14f : -10f; // 노려보다가 고개를 들고 뛰어든다
                break;
            case MonsterState.Tired:
                headPitch = 22f; // 고개를 숙이고 헐떡
                break;
            case MonsterState.Stunned:
                headRoll = Mathf.Sin(time * 9f) * 18f; // 어질어질
                break;
        }
        Turn(head, headRest, headPitch, headYaw, headRoll);

        // 꼬리: 평소엔 천천히 살랑, 달리면 뒤로 쭉
        float tailLift = Mathf.Clamp01(moveSpeed / 5f) * -20f;
        // 덮치기 예고 중에는 꼬리를 빠르게 좌우로 흔든다 (고양이가 덮치기 전처럼) — 뒤에서 봐도 읽히는 신호
        float tailWag = state == MonsterState.Alert ? Mathf.Sin(time * 16f) * 30f : Mathf.Sin(time * 2.2f) * 15f;
        Turn(tail, tailRest, tailLift, tailWag, 0f);
    }
}
