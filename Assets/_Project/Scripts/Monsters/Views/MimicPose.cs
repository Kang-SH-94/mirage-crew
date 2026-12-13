// =============================================================================
// MimicPose.cs
// 역할: 흉내 상자의 자세. 상자인 척할 때는 진짜 상자와 똑같이 닫혀 있다.
//       움찔(돌에 맞음): 뚜껑이 툭툭 들썩인다. 물고 있음: 뚜껑을 크게 벌리고 우물우물 씹는다 (이빨이 보인다).
//       깨어 있음: 뚜껑을 반쯤 열고 숨 쉬듯 천천히 들썩인다 (이제 상자가 아니란 걸 누구나 안다).
// 붙이는 곳: 흉내 상자 몬스터 루트 (MonsterShapeBuilder가 붙인다).
// =============================================================================
using UnityEngine;

public class MimicPose : MonsterPose
{
    [SerializeField, Tooltip("뚜껑 경첩 (진짜 상자의 Lid와 같은 자리)")] private Transform lid;
    [SerializeField, Tooltip("이빨·혀 묶음 (닫혀 있을 때는 숨긴다)")] private GameObject mouthParts;

    private Quaternion lidRest;
    private float open; // 뚜껑 각도 (도). 음수 = 위로 열림

    private void Awake()
    {
        lidRest = Rest(lid);
        if (mouthParts != null)
        {
            mouthParts.SetActive(false);
        }
    }

    public override void Animate(MonsterState state, float stateTime, float moveSpeed, float time)
    {
        float target;
        switch (state)
        {
            case MonsterState.Flinch:
                target = 8f + Mathf.Abs(Mathf.Sin(stateTime * 12f)) * 10f; // 툭툭
                break;
            case MonsterState.Grabbing:
                target = 50f + Mathf.Sin(time * 5f) * 8f; // 크게 벌리고 우물우물
                break;
            case MonsterState.Awake:
                target = 22f + Mathf.Sin(time * 1.5f) * 5f; // 숨 쉬듯
                break;
            default:
                target = 0f; // 진짜 상자처럼 꼭 닫힘
                break;
        }
        open = Approach(open, target, 10f);
        Turn(lid, lidRest, -open, 0f, 0f);

        bool showMouth = open > 6f;
        if (mouthParts != null && mouthParts.activeSelf != showMouth)
        {
            mouthParts.SetActive(showMouth);
        }
    }
}
