// =============================================================================
// PitfallMotion.cs
// 역할: 꺼지는 땅의 움직임. 밟으면 구덩이를 가린 덮개(가지 + 흙 + 낙엽)가 무너져 구덩이 바닥으로 떨어진다.
// 붙이는 곳: 꺼지는 땅 함정 오브젝트 (Trap과 같이). TrapShapeBuilder가 자동으로 붙이고 연결한다.
//
// 구덩이 자체는 지형에 실제로 파여 있다 (TestMapLayout의 PitfallCenters). 덮개는 보기만 하는 것이고
// 충돌체가 없어서, 밟는 순간 몸은 이미 구덩이로 떨어지기 시작한다. 덮개는 그 모습을 따라 무너진다.
// 구덩이는 위가 넓고 바닥이 좁아서, 덮개는 떨어지면서 작게 구겨진다 (벽을 뚫고 보이지 않게).
// =============================================================================
using UnityEngine;

public class PitfallMotion : TrapMotion
{
    [SerializeField, Tooltip("구덩이를 가린 덮개")]
    private Transform cover;

    [SerializeField, Tooltip("구덩이 깊이 (미터). 덮개가 이만큼 떨어진다")]
    private float pitDepth = 2.4f;

    [SerializeField, Tooltip("덮개가 바닥까지 떨어지는 시간 (초)")]
    private float fallTime = 0.55f;

    [SerializeField, Tooltip("바닥에 떨어졌을 때 덮개 크기 배율 (구덩이 바닥이 위보다 좁아서 구겨진다)")]
    private float crumpledScale = 0.6f;

    public override TrapKind Kind => TrapKind.Pitfall;

    private Vector3 coverRestPosition;
    private Quaternion coverRestRotation;
    private Vector3 coverRestScale;
    protected override void Awake()
    {
        base.Awake();
        coverRestPosition = cover.localPosition;
        coverRestRotation = cover.localRotation;
        coverRestScale = cover.localScale;
        // 피해는 Trap이 "바닥에 착지한 순간" 준다 (damageOnLanding). 그래서 여기서는 맞는 시간을 따로 두지 않는다.
    }

    protected override void OnPlay(Vector3 victimPosition)
    {
    }

    protected override bool UpdateMotion(float time)
    {
        // EaseIn: 처음엔 천천히, 점점 빨라진다 (떨어지는 물체처럼).
        float t = EaseIn(time / fallTime);
        // 깊이의 60%까지만 떨어지며 구겨지다가 사라진다 (말뚝 끝에 걸려 부서진 것처럼).
        // 바닥까지 떨어뜨리면 그 순간 덮개가 말뚝을 덮어 "가시가 안 보인다"고 느껴졌다 (테스트 지적).
        cover.localPosition = coverRestPosition + Vector3.down * (pitDepth * 0.6f * t);
        cover.localRotation = coverRestRotation * Quaternion.Euler(14f * t, 0f, -9f * t);
        cover.localScale = Vector3.Lerp(coverRestScale, coverRestScale * crumpledScale, t);
        if (time >= fallTime)
        {
            // 바닥에 닿으면 덮개 판은 감춘다. 바닥에는 무너진 잔해(부러진 가지·흙덩이)가 미리 깔려 있어서
            // "덮개가 부서져 흩어졌다"로 보인다. 판이 통째로 바닥에 놓여 있으면 어색하다 (테스트 지적).
            cover.gameObject.SetActive(false);
            return true;
        }
        return false;
    }

    protected override void OnResetToArmed()
    {
        cover.gameObject.SetActive(true);
        cover.localPosition = coverRestPosition;
        cover.localRotation = coverRestRotation;
        cover.localScale = coverRestScale;
    }

    public override Vector3 GetImpactPoint(Vector3 victimPosition)
    {
        // 구덩이 바닥 (흙먼지가 바닥에서 피어오른다)
        return transform.position + Vector3.down * pitDepth;
    }
}
