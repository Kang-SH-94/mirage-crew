// =============================================================================
// PitfallMotion.cs
// 역할: 꺼지는 땅의 움직임. 밟으면 구덩이를 가린 덮개(가지 + 흙 + 낙엽)가 무너져 구덩이 바닥으로 떨어진다.
// 붙이는 곳: 꺼지는 땅 함정 오브젝트 (Trap과 같이). TrapShapeBuilder가 자동으로 붙이고 연결한다.
//
// 구덩이 자체는 지형에 실제로 파여 있다 (TestMapLayout의 PitfallCenters). 덮개는 보기만 하는 것이고
// 충돌체가 없어서, 밟는 순간 몸은 이미 구덩이로 떨어지기 시작한다. 덮개는 그 모습을 따라 무너진다.
// =============================================================================
using UnityEngine;

public class PitfallMotion : TrapMotion
{
    [SerializeField, Tooltip("구덩이를 가린 덮개")]
    private Transform cover;

    [SerializeField, Tooltip("구덩이 깊이 (미터). 덮개가 이만큼 떨어진다")]
    private float pitDepth = 1.05f;

    [SerializeField, Tooltip("덮개가 바닥까지 떨어지는 시간 (초)")]
    private float fallTime = 0.4f;

    public override TrapKind Kind => TrapKind.Pitfall;

    private Vector3 coverRestPosition;
    private Quaternion coverRestRotation;

    protected override void Awake()
    {
        base.Awake();
        coverRestPosition = cover.localPosition;
        coverRestRotation = cover.localRotation;
        if (impactDelay <= 0f)
        {
            impactDelay = 0.35f; // 1m 정도 떨어지는 시간 (중력 -20 기준 약 0.32초)
        }
    }

    protected override void OnPlay(Vector3 victimPosition)
    {
    }

    protected override bool UpdateMotion(float time)
    {
        // EaseIn: 처음엔 천천히, 점점 빨라진다 (떨어지는 물체처럼).
        float t = EaseIn(time / fallTime);
        // 바닥에 닿으면 조금 기운 채로 놓인다. (덮개가 바닥보다 약간 위에 있도록 90%만 떨어뜨린다)
        cover.localPosition = coverRestPosition + Vector3.down * (pitDepth * 0.9f * t);
        cover.localRotation = coverRestRotation * Quaternion.Euler(10f * t, 0f, -7f * t);
        return time >= fallTime;
    }

    protected override void OnResetToArmed()
    {
        cover.localPosition = coverRestPosition;
        cover.localRotation = coverRestRotation;
    }

    public override Vector3 GetImpactPoint(Vector3 victimPosition)
    {
        // 구덩이 바닥 (흙먼지가 바닥에서 피어오른다)
        return transform.position + Vector3.down * pitDepth;
    }
}
