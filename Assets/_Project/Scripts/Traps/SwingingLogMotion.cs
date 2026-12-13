// =============================================================================
// SwingingLogMotion.cs
// 역할: 흔들 통나무의 움직임. 길을 가로지른 가는 줄이 끊어지면, 나무 위 잎 속에 숨겨 둔 통나무가
//       그네처럼 흔들려 내려와 길을 휩쓸고, 몇 번 흔들리다 멈춘 뒤 다시 위로 끌려 올라간다.
// 붙이는 곳: 흔들 통나무 함정 오브젝트 (Trap과 같이). TrapShapeBuilder가 자동으로 붙이고 연결한다.
//
// 흔들림 공식 (진자): 각도 = 처음각도 × cos(빠르기 × 시간) × e^(-줄어듦 × 시간)
//   cos가 1 → 0 → -1로 가면서 뒤에서 앞으로 넘어가고, e^(-…)가 흔들림을 점점 줄인다.
//   빠르기는 "impactDelay초 뒤에 정확히 가장 아래(각도 0)"가 되도록 정한다. 그래서 맞는 순간과 눈에 보이는 순간이 맞는다.
//
// 방향: 통나무는 함정의 뒤쪽(-Z) 높은 곳에 숨어 있다가 앞쪽(+Z)으로 휩쓴다.
// =============================================================================
using UnityEngine;

public class SwingingLogMotion : TrapMotion
{
    [Header("연결")]
    [SerializeField, Tooltip("흔들리는 중심 (가로 들보에 묶인 곳). 자식으로 밧줄과 통나무가 달려 있다")]
    private Transform pivot;

    [SerializeField, Tooltip("길을 가로지른 가는 줄. 발동하면 끊어져 사라진다")]
    private GameObject tripwire;

    [Header("모양")]
    [SerializeField, Tooltip("숨어 있을 때 뒤로 젖혀진 각도 (도)")]
    private float restAngle = 75f;

    [SerializeField, Tooltip("중심에서 통나무 가운데까지 밧줄 길이 (미터)")]
    private float ropeLength = 3.9f;

    [Header("시간")]
    [SerializeField, Tooltip("흔들림이 줄어드는 빠르기. 클수록 빨리 멈춘다")]
    private float swingDamping = 0.6f;

    [SerializeField, Tooltip("흔들리는 시간 (초). 이 뒤로는 다시 끌려 올라간다")]
    private float swingDuration = 5f;

    [SerializeField, Tooltip("다시 위로 끌려 올라가는 시간 (초)")]
    private float raiseTime = 3f;

    public override TrapKind Kind => TrapKind.SwingingLog;

    private float swingEndAngle;

    protected override void Awake()
    {
        base.Awake();
        if (impactDelay <= 0f)
        {
            impactDelay = 0.35f;
        }
        SetAngle(restAngle);
    }

    protected override void OnPlay(Vector3 victimPosition)
    {
        tripwire.SetActive(false);
    }

    protected override bool UpdateMotion(float time)
    {
        if (time < swingDuration)
        {
            SetAngle(GetSwingAngle(time));
            return false;
        }

        // 흔들림이 끝날 때의 각도에서 숨는 각도로 천천히 끌어올린다.
        if (swingEndAngle == 0f)
        {
            swingEndAngle = GetSwingAngle(swingDuration);
        }
        float t = Mathf.SmoothStep(0f, 1f, (time - swingDuration) / raiseTime);
        SetAngle(Mathf.Lerp(swingEndAngle, restAngle, t));
        if (t >= 1f)
        {
            swingEndAngle = 0f;
            tripwire.SetActive(true);
            return true;
        }
        return false;
    }

    protected override void OnResetToArmed()
    {
        swingEndAngle = 0f;
        SetAngle(restAngle);
        tripwire.SetActive(true);
    }

    public override Vector3 GetImpactPoint(Vector3 victimPosition)
    {
        // 가장 아래로 내려온 통나무 가운데
        return pivot.position + Vector3.down * ropeLength;
    }

    public override Vector3 GetKnockbackDirection(Vector3 victimPosition)
    {
        // 통나무가 휩쓰는 방향 (앞쪽)
        Vector3 forward = transform.forward;
        forward.y = 0f;
        return forward.normalized;
    }

    private float GetSwingAngle(float time)
    {
        // 빠르기(각속도): 1/4 주기 = impactDelay 가 되도록. (cos가 0이 되는 때 = 가장 아래)
        float angularSpeed = Mathf.PI * 0.5f / impactDelay;
        return restAngle * Mathf.Cos(angularSpeed * time) * Mathf.Exp(-swingDamping * time);
    }

    private void SetAngle(float angle)
    {
        // X축으로 돌리면 앞뒤로 흔들린다. 양수 = 뒤로 젖혀짐.
        pivot.localRotation = Quaternion.Euler(angle, 0f, 0f);
    }
}
