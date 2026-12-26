// =============================================================================
// JawTrapMotion.cs
// 역할: 이빨 덫의 움직임. 낙엽 밑에 벌어져 누워 있던 두 쇠 이빨이 밟는 순간 "철컥" 일어나 발목을 문다.
// 붙이는 곳: 이빨 덫 함정 오브젝트 (Trap과 같이). TrapShapeBuilder → ExtraTrapShapes가 자동으로 붙이고 연결한다.
//
// 심리전: 덫에 물린 사람은 몇 초 동안 제자리에 묶인다. 동료가 기다려 줄지, 앞서 가 버릴지가 갈린다.
//         물린 덫은 닫힌 채 남아서(다시 장전하지 않음) "여기서 누가 물렸다"는 흔적이 된다.
// 성능: 닫히는 0.1초 남짓만 Update가 돈다 (TrapMotion이 끝나면 끈다).
// =============================================================================
using UnityEngine;

public class JawTrapMotion : TrapMotion
{
    [Header("연결")]
    [SerializeField, Tooltip("왼쪽 이빨 판의 경첩 (자식으로 판과 이빨이 달려 있다)")]
    private Transform leftJaw;

    [SerializeField, Tooltip("오른쪽 이빨 판의 경첩")]
    private Transform rightJaw;

    [SerializeField, Tooltip("가운데 발판 (밟으면 살짝 꺼진다)")]
    private Transform pan;

    [Header("움직임")]
    [SerializeField, Tooltip("벌어져 있을 때 이빨 판이 눕는 각도 (도). 90이면 땅에 완전히 눕는다")]
    private float openAngle = 84f;

    [SerializeField, Tooltip("닫혔을 때 각도 (도). 0이면 똑바로 서서 맞물린다. 조금 남겨 발목이 낄 틈을 둔다")]
    private float closedAngle = 8f;

    [SerializeField, Tooltip("닫히는 데 걸리는 시간 (초). 짧을수록 '철컥'")]
    private float closeTime = 0.07f;

    public override TrapKind Kind => TrapKind.JawTrap;

    private Vector3 panRestPosition;

    protected override void Awake()
    {
        base.Awake();
        impactDelay = closeTime; // 이빨이 다 닫히는 순간 = 맞는 순간
        panRestPosition = pan.localPosition;
        SetJawAngle(openAngle);
    }

    protected override void OnPlay(Vector3 victimPosition)
    {
        pan.localPosition = panRestPosition + Vector3.down * 0.02f;
    }

    protected override bool UpdateMotion(float time)
    {
        float t = time / closeTime;
        SetJawAngle(Mathf.Lerp(openAngle, closedAngle, EaseOut(t)));
        return t >= 1f; // 닫힌 채로 끝난다
    }

    protected override void OnResetToArmed()
    {
        pan.localPosition = panRestPosition;
        SetJawAngle(openAngle);
    }

    public override Vector3 GetImpactPoint(Vector3 victimPosition)
    {
        // 발목 높이 (덫 가운데)
        return transform.position + transform.up * 0.12f;
    }

    private void SetJawAngle(float angle)
    {
        // 경첩은 함정 앞뒤(Z) 방향 축. 왼쪽은 -X 쪽으로, 오른쪽은 +X 쪽으로 눕는다.
        leftJaw.localRotation = Quaternion.Euler(0f, 0f, angle);
        rightJaw.localRotation = Quaternion.Euler(0f, 0f, -angle);
    }
}
