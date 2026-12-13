// =============================================================================
// SpearWallMotion.cs
// 역할: 벽 창의 움직임. 길 위 발판을 밟으면 "딸깍" 소리가 나고, 몇 걸음 앞 돌벽의 틈에서 창이 길을 가로질러
//       찔러 나왔다가 천천히 들어간다.
// 붙이는 곳: 벽 창 함정 오브젝트 (Trap과 같이). 함정 루트 = 발판 자리. 벽과 창은 받침(ExtraTrapShapes)이 만들고 연결한다.
//
// 심리전 (게임의 핵심): 발판을 밟은 사람이 아니라 "벽 앞에 있던 사람"이 맞는다.
//   뒤따라오던 동료가 발판을 밟으면 앞사람이 다친다 → 실수였을까, 일부러였을까?
//   벽의 검은 틈 줄이 단서라서, 눈치 빠른 사람은 벽 앞을 빨리 지나가고 뒤를 살핀다.
// 환각: 발판(Visual)만 환각으로 숨거나 가짜로 생긴다. 벽과 창은 받침이라 늘 보인다 (안 보이는 창에 맞는 일은 없다).
// 성능: 움직이는 동안만 Update가 돈다. 창은 숨었을 때 꺼 둔다.
// =============================================================================
using UnityEngine;

public class SpearWallMotion : TrapMotion
{
    [Header("연결")]
    [SerializeField, Tooltip("길 위 발판 돌 (밟으면 살짝 꺼진다)")]
    private Transform plate;

    [SerializeField, Tooltip("창 묶음. 벽 속에 숨어 있다가 벽 앞쪽(벽 기준 -X)으로 찔러 나온다")]
    private Transform spears;

    [SerializeField, Tooltip("벽 앞면 가운데 (창이 나오는 면). 맞는 구역의 기준")]
    private Transform wallFace;

    [Header("움직임")]
    [SerializeField, Tooltip("발판을 밟고 창이 나오기 시작할 때까지 (초). 이 사이 '딸깍' 소리를 들으면 피할 수 있다")]
    private float warningTime = 0.35f;

    [SerializeField, Tooltip("창이 찔러 나오는 시간 (초)")]
    private float thrustTime = 0.1f;

    [SerializeField, Tooltip("창이 나온 채로 있는 시간 (초). 이 동안 모두가 '저기 함정'을 본다")]
    private float holdTime = 1.4f;

    [SerializeField, Tooltip("창이 다시 들어가는 시간 (초)")]
    private float retractTime = 1.1f;

    [SerializeField, Tooltip("창이 벽 밖으로 나오는 길이 (미터)")]
    private float reach = 2.1f;

    [SerializeField, Tooltip("창 줄의 길 방향 폭 (미터). 맞는 구역 폭")]
    private float spanWidth = 1.8f;

    public override TrapKind Kind => TrapKind.SpearWall;

    public override bool UsesStrikeZone => true;

    // 창이 나와 있는 동안(나오는 중이 끝난 뒤 머무는 시간 + 들어가기 시작하는 조금)은 창에 닿으면 맞는다
    public override float StrikeWindow => holdTime + retractTime * 0.3f;

    private Vector3 spearsRestPosition;
    private Vector3 plateRestPosition;
    private bool isRigged; // 벽·창이 연결되어 있는지. 받침 없는 모양(환각 가짜)은 false라 아무것도 안 한다

    protected override void Awake()
    {
        base.Awake();
        impactDelay = warningTime + thrustTime;
        isRigged = plate != null && spears != null && wallFace != null;
        if (!isRigged)
        {
            return;
        }
        spearsRestPosition = spears.localPosition;
        plateRestPosition = plate.localPosition;
        SetOut(0f);
    }

    protected override void OnPlay(Vector3 victimPosition)
    {
        if (!isRigged)
        {
            return;
        }
        plate.localPosition = plateRestPosition + Vector3.down * 0.03f;
    }

    protected override bool UpdateMotion(float time)
    {
        if (!isRigged)
        {
            return true;
        }
        if (time < warningTime)
        {
            return false;
        }
        float t = time - warningTime;
        if (t < thrustTime)
        {
            SetOut(EaseOut(t / thrustTime));
            return false;
        }
        t -= thrustTime;
        if (t < holdTime)
        {
            SetOut(1f);
            return false;
        }
        t -= holdTime;
        float back = t / retractTime;
        SetOut(1f - Mathf.SmoothStep(0f, 1f, back));
        if (back >= 1f)
        {
            plate.localPosition = plateRestPosition;
            return true;
        }
        return false;
    }

    protected override void OnResetToArmed()
    {
        if (!isRigged)
        {
            return;
        }
        SetOut(0f);
        plate.localPosition = plateRestPosition;
    }

    public override void GetStrikeZone(out Vector3 center, out Vector3 halfExtents, out Quaternion rotation)
    {
        // 벽 앞면에서 창 길이만큼 길 쪽으로 뻗은 상자. 벽 기준 -X가 길 쪽.
        if (!isRigged)
        {
            center = transform.position;
            halfExtents = Vector3.zero; // 받침이 없으면 아무도 맞지 않는다
            rotation = transform.rotation;
            return;
        }
        rotation = wallFace.rotation;
        center = wallFace.position - wallFace.right * (reach * 0.5f) + wallFace.up * 0.1f;
        halfExtents = new Vector3(reach * 0.5f, 1.0f, spanWidth * 0.5f);
    }

    public override Vector3 GetImpactPoint(Vector3 victimPosition)
    {
        GetStrikeZone(out Vector3 center, out _, out _);
        return center;
    }

    public override Vector3 GetKnockbackDirection(Vector3 victimPosition)
    {
        // 벽에서 멀어지는 쪽으로 밀린다
        if (!isRigged)
        {
            return -transform.right;
        }
        Vector3 away = -wallFace.right;
        away.y = 0f;
        return away.normalized;
    }

    // amount 0 = 벽 속에 숨음, 1 = 다 나옴
    private void SetOut(float amount)
    {
        spears.localPosition = spearsRestPosition - Vector3.right * (reach * amount);
        bool visible = amount > 0.001f;
        if (spears.gameObject.activeSelf != visible)
        {
            spears.gameObject.SetActive(visible);
        }
    }
}
