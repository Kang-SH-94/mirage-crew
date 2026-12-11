// =============================================================================
// SnareMotion.cs
// 역할: 올가미의 움직임. 밟으면 휘어 있던 어린나무가 튕겨 올라가며 밧줄 고리가 발목을 조이고,
//       잠시 붙잡았다가 고리가 풀리면 나무가 다시 휘어 원래대로 돌아간다.
// 붙이는 곳: 올가미 함정 오브젝트 (Trap과 같이). TrapShapeBuilder가 자동으로 붙이고 연결한다.
//
// 구조: 어린나무(sapling)는 뿌리 쪽이 기준점이라 Z축으로 돌리면 휘었다 펴진다.
//       밧줄(rope)은 나무 끝(saplingTip)과 고리(loop)를 잇는 가는 원기둥이라, 둘이 움직이면 매 프레임 다시 늘인다.
// =============================================================================
using UnityEngine;

public class SnareMotion : TrapMotion
{
    [Header("연결")]
    [SerializeField, Tooltip("어린나무 (뿌리가 기준점)")]
    private Transform sapling;

    [SerializeField, Tooltip("어린나무 끝. 밧줄이 묶인 곳")]
    private Transform saplingTip;

    [SerializeField, Tooltip("풀 속에 놓인 밧줄 고리")]
    private Transform loop;

    [SerializeField, Tooltip("나무 끝과 고리를 잇는 밧줄 (원기둥)")]
    private Transform rope;

    [Header("모양")]
    [SerializeField, Tooltip("평소 어린나무가 휘어 있는 각도 (도)")]
    private float bentAngle = 70f;

    [SerializeField, Tooltip("튕겨 올라갔을 때 각도 (도). 0이면 똑바로 선다")]
    private float uprightAngle = 8f;

    [SerializeField, Tooltip("밧줄 굵기 (미터)")]
    private float ropeThickness = 0.025f;

    [SerializeField, Tooltip("발목을 조였을 때 고리 크기 배율")]
    private float tightLoopScale = 0.35f;

    [SerializeField, Tooltip("고리가 조이는 발목 높이 (미터)")]
    private float ankleHeight = 0.22f;

    [Header("시간")]
    [SerializeField, Tooltip("나무가 튕겨 오르는 시간 (초)")]
    private float snapTime = 0.18f;

    [SerializeField, Tooltip("발목을 붙잡고 있는 시간 (초). Trap의 '움직일 수 없는 시간'과 비슷하게 맞춘다")]
    private float holdTime = 1.6f;

    [SerializeField, Tooltip("고리가 풀린 뒤 나무가 다시 휘는 시간 (초)")]
    private float rebendTime = 1.4f;

    public override TrapKind Kind => TrapKind.Snare;

    private Vector3 loopRestPosition;
    private Vector3 loopRestScale;
    private Vector3 loopTargetPosition;

    protected override void Awake()
    {
        base.Awake();
        loopRestPosition = loop.localPosition;
        loopRestScale = loop.localScale;
        SetSaplingAngle(bentAngle);
        UpdateRope();
    }

    protected override void OnPlay(Vector3 victimPosition)
    {
        // 고리가 조일 곳 = 밟은 사람 발목. 고리의 부모 기준 좌표로 바꿔 둔다.
        loopTargetPosition = loop.parent.InverseTransformPoint(victimPosition + Vector3.up * ankleHeight);
    }

    protected override bool UpdateMotion(float time)
    {
        if (time < snapTime)
        {
            // 튕겨 오르기: EaseOut으로 처음에 확 펴진다.
            float t = EaseOut(time / snapTime);
            SetSaplingAngle(Mathf.Lerp(bentAngle, uprightAngle, t));
            loop.localPosition = Vector3.Lerp(loopRestPosition, loopTargetPosition, t);
            loop.localScale = Vector3.Lerp(loopRestScale, loopRestScale * tightLoopScale, t);
        }
        else if (time < snapTime + holdTime)
        {
            // 붙잡는 동안 나무 끝이 줄에 당겨져 조금씩 출렁인다 (점점 잦아드는 흔들림).
            float holdT = time - snapTime;
            float wobble = Mathf.Sin(holdT * 14f) * 6f * Mathf.Exp(-holdT * 3f);
            SetSaplingAngle(uprightAngle + wobble);
            loop.localPosition = loopTargetPosition;
            loop.localScale = loopRestScale * tightLoopScale;
        }
        else
        {
            // 고리가 풀려 바닥 자리로 돌아가고, 나무가 다시 휜다.
            // (실제로는 사람이 다시 걸어 둬야 하지만, 프로토타입에서는 다시 장전되는 모습을 단순하게 보여 준다)
            float t = Mathf.SmoothStep(0f, 1f, (time - snapTime - holdTime) / rebendTime);
            SetSaplingAngle(Mathf.Lerp(uprightAngle, bentAngle, t));
            loop.localPosition = Vector3.Lerp(loopTargetPosition, loopRestPosition, t);
            loop.localScale = Vector3.Lerp(loopRestScale * tightLoopScale, loopRestScale, t);
            if (t >= 1f)
            {
                UpdateRope();
                return true;
            }
        }
        UpdateRope();
        return false;
    }

    protected override void OnResetToArmed()
    {
        SetSaplingAngle(bentAngle);
        loop.localPosition = loopRestPosition;
        loop.localScale = loopRestScale;
        UpdateRope();
    }

    public override Vector3 GetImpactPoint(Vector3 victimPosition)
    {
        return victimPosition;
    }

    public override Vector3 GetKnockbackDirection(Vector3 victimPosition)
    {
        // 나무 쪽으로 살짝 끌려간다.
        return GetHorizontalDirection(victimPosition, sapling.position, transform.forward);
    }

    private void SetSaplingAngle(float angle)
    {
        sapling.localRotation = Quaternion.Euler(0f, 0f, angle);
    }

    private void UpdateRope()
    {
        StretchBetween(rope, saplingTip.position, loop.position, ropeThickness);
    }
}
