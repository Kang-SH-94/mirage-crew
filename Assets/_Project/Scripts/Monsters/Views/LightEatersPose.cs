// =============================================================================
// LightEatersPose.cs
// 역할: 빛먹이 떼의 자세. 작은 나방 같은 생물들이 가운데를 중심으로 빙빙 돈다.
//       몰려갈 때는 촘촘하게, 물러날 때는 넓게 흩어진다. 날개는 은은하게 파닥인다 (번쩍임 없음).
// 붙이는 곳: 빛먹이 몬스터 루트 (MonsterShapeBuilder가 붙인다).
//
// 성능: 생물마다 Transform 하나. 위치만 sin/cos으로 계산한다 (물리 없음, 메모리 할당 없음).
// =============================================================================
using UnityEngine;

public class LightEatersPose : MonsterPose
{
    [SerializeField, Tooltip("작은 생물 하나하나")] private Transform[] critters;
    [SerializeField, Tooltip("떼가 떠 있는 높이 (땅에서)")] private float flyHeight = 1.3f;

    /// <summary>나방 하나의 모양 (랜턴 유리에 달라붙는 모습을 만들 때 복사한다, LanternSmotherView). 없으면 null.</summary>
    public Transform CritterTemplate => critters != null && critters.Length > 0 ? critters[0] : null;

    private float spread = 0.9f;
    private Vector3[] restScale;

    private void Awake()
    {
        restScale = new Vector3[critters.Length];
        for (int i = 0; i < critters.Length; i++)
        {
            restScale[i] = critters[i].localScale;
        }
    }

    public override void Animate(MonsterState state, float stateTime, float moveSpeed, float time)
    {
        float targetSpread = state == MonsterState.Act ? 0.45f : (state == MonsterState.Flee ? 1.7f : 0.9f);
        spread = Approach(spread, targetSpread, 3f);

        for (int i = 0; i < critters.Length; i++)
        {
            // 생물마다 다른 궤도: 번호로 빠르기·기울기·높이를 다르게 해서 떼처럼 보이게
            float seed = i * 1.618f;
            float angle = time * (1.2f + (i % 4) * 0.35f) + seed * 2.1f;
            float radius = spread * (0.55f + 0.45f * Mathf.Sin(seed * 3.3f + time * 0.4f));
            float height = flyHeight + Mathf.Sin(angle * 1.7f + seed) * 0.35f;
            critters[i].localPosition = new Vector3(Mathf.Cos(angle) * radius, height, Mathf.Sin(angle) * radius);
            critters[i].localRotation = Quaternion.Euler(0f, -angle * Mathf.Rad2Deg, 0f);
            // 날갯짓: 납작하게 접혔다 펴졌다 (y 대신 x 폭을 바꿔 날개 모양처럼)
            float flap = 0.6f + 0.4f * Mathf.Abs(Mathf.Sin(time * 18f + seed));
            critters[i].localScale = new Vector3(restScale[i].x * flap, restScale[i].y, restScale[i].z);
        }
    }
}
