// =============================================================================
// SporePuffMotion.cs
// 역할: 포자 버섯의 움직임. 큰 말불버섯을 밟거나 스치면 "푸슉" 쪼그라들며 포자 구름이 피어오르고,
//       구름은 몇 초 동안 그 자리에 머물며 시야를 가린다. 버섯은 한참 뒤 천천히 다시 부푼다.
// 붙이는 곳: 포자 버섯 함정 오브젝트 (Trap과 같이). ExtraTrapShapes가 자동으로 붙이고 연결한다.
//
// 심리전 (게임의 핵심): 구름 안에 있던 사람은 모두 느려지고 기침 소리로 위치가 드러난다.
//   대신 구름은 연막이 된다: 구름 속에서 무엇을 했는지(남의 배낭 뒤지기, 함정 놓기) 밖에서는 안 보인다.
//   일부러 버섯을 터뜨려 연막으로 쓸 수도 있다.
// 눈 피로 규칙: 구름은 채도 낮은 연보라 잿빛, 반투명, 천천히 생기고 천천히 사라진다 (번쩍임 없음).
// 환각: 버섯(Visual)은 숨을 수 있지만 구름(루트 바로 아래)은 늘 보인다 (이유 없이 느려지는 일은 없다).
// 성능: 구름은 이 함정 전용 파티클 하나를 미리 만들어 두고 재생만 한다. 움직이는 동안만 Update가 돈다.
// =============================================================================
using UnityEngine;

public class SporePuffMotion : TrapMotion
{
    [Header("연결")]
    [SerializeField, Tooltip("가운데 큰 말불버섯 (쪼그라들었다가 다시 부푼다)")]
    private Transform puffball;

    [SerializeField, Tooltip("포자 구름 파티클 (루트 바로 아래, 환각과 상관없이 보인다)")]
    private ParticleSystem cloud;

    [Header("움직임")]
    [SerializeField, Tooltip("쪼그라드는 시간 (초)")]
    private float deflateTime = 0.15f;

    [SerializeField, Tooltip("쪼그라든 높이 비율 (0~1)")]
    private float deflatedHeight = 0.35f;

    [SerializeField, Tooltip("구름이 머무는 동안 버섯이 쪼그라든 채로 있는 시간 (초)")]
    private float flatTime = 9f;

    [SerializeField, Tooltip("다시 부푸는 시간 (초)")]
    private float regrowTime = 4f;

    [SerializeField, Tooltip("포자 구름(느려지는 구역)의 반지름 (미터)")]
    private float cloudRadius = 2.4f;

    public override TrapKind Kind => TrapKind.SporePuff;

    public override bool UsesStrikeZone => true;

    // 구름이 짙은 동안(머무는 시간의 절반 남짓)은 나중에 걸어 들어온 사람도 느려진다. 처음 터질 때 한 번만 검사하면
    // 구름 속으로 들어가도 아무 일이 없어서, 눈에 보이는 구름과 효과가 어긋났다 (테스트 지적: 포자 효과를 알 수 없음).
    public override float StrikeWindow => flatTime * 0.55f;

    private Vector3 puffballRestScale;

    protected override void Awake()
    {
        base.Awake();
        impactDelay = deflateTime; // 구름이 피어오르는 순간
        puffballRestScale = puffball.localScale;
    }

    protected override void OnPlay(Vector3 victimPosition)
    {
        cloud.Play(true);
    }

    protected override bool UpdateMotion(float time)
    {
        if (time < deflateTime)
        {
            SetSquash(EaseOut(time / deflateTime));
            return false;
        }
        if (time < deflateTime + flatTime)
        {
            SetSquash(1f);
            return false;
        }
        float t = (time - deflateTime - flatTime) / regrowTime;
        SetSquash(1f - Mathf.SmoothStep(0f, 1f, t));
        return t >= 1f;
    }

    protected override void OnResetToArmed()
    {
        SetSquash(0f);
    }

    public override void GetStrikeZone(out Vector3 center, out Vector3 halfExtents, out Quaternion rotation)
    {
        center = transform.position + Vector3.up * 1.1f;
        halfExtents = new Vector3(cloudRadius, 1.2f, cloudRadius);
        rotation = transform.rotation;
    }

    public override Vector3 GetImpactPoint(Vector3 victimPosition)
    {
        return transform.position + Vector3.up * 0.5f;
    }

    // amount 0 = 부푼 처음 모습, 1 = 쪼그라듦 (납작해지며 옆으로 조금 퍼진다)
    private void SetSquash(float amount)
    {
        float height = Mathf.Lerp(1f, deflatedHeight, amount);
        float width = Mathf.Lerp(1f, 1.15f, amount);
        puffball.localScale = new Vector3(puffballRestScale.x * width, puffballRestScale.y * height, puffballRestScale.z * width);
    }
}
