// =============================================================================
// SpikePlateMotion.cs
// 역할: 가시 발판의 움직임. 밟으면 덮개가 꺼지고 땅속의 나무 가시가 순식간에 솟았다가, 잠시 뒤 천천히 내려간다.
// 붙이는 곳: 가시 발판 함정 오브젝트 (Trap과 같이). TrapShapeBuilder가 자동으로 붙이고 연결한다.
//
// 가시(spikes)는 평소 땅속(hiddenHeight)에 숨어 있다. 지형이 위를 덮고 있어서 보이지 않는다.
// =============================================================================
using UnityEngine;

public class SpikePlateMotion : TrapMotion
{
    [SerializeField, Tooltip("가시 묶음. 평소에는 땅속에 있다가 솟아오른다")]
    private Transform spikes;

    [SerializeField, Tooltip("덮개 (흙·낙엽). 밟으면 살짝 꺼지고 기운다")]
    private Transform cover;

    [SerializeField, Tooltip("숨었을 때 가시 높이 (미터, 음수 = 땅속)")]
    private float hiddenHeight = -0.62f;

    [SerializeField, Tooltip("가시가 솟는 데 걸리는 시간 (초). 짧을수록 '팍' 하고 튀어나온다")]
    private float riseTime = 0.08f;

    [SerializeField, Tooltip("가시가 솟은 채로 있는 시간 (초). 이 동안 '여기 함정 있다'가 모두에게 보인다")]
    private float holdTime = 2f;

    [SerializeField, Tooltip("가시가 다시 내려가는 데 걸리는 시간 (초)")]
    private float retractTime = 1.2f;

    [SerializeField, Tooltip("밟혔을 때 덮개가 꺼지는 깊이 (미터)")]
    private float coverSinkDepth = 0.05f;

    public override TrapKind Kind => TrapKind.SpikePlate;

    private Vector3 spikesRestPosition;
    private Vector3 coverRestPosition;
    private Quaternion coverRestRotation;

    protected override void Awake()
    {
        base.Awake(); // 부모(TrapMotion)의 Awake도 실행한다 (Update 끄기)
        spikesRestPosition = spikes.localPosition;
        coverRestPosition = cover.localPosition;
        coverRestRotation = cover.localRotation;
        SetSpikeHeight(hiddenHeight);
    }

    protected override void OnPlay(Vector3 victimPosition)
    {
        // 덮개가 발에 밟혀 꺼지고 한쪽으로 살짝 기운다.
        // 기우는 각도는 "가장자리가 올라가는 높이 < 꺼지는 깊이"가 되게 작게 둔다. 예전 6도·4도는 판 가장자리가
        // 바닥보다 약 5cm 위로 들려, 밟은 뒤 판이 떠 있는 것처럼 보였다 (테스트 지적: "함정이 공중에 떠 있어").
        float maxTilt = Mathf.Asin(Mathf.Clamp01(coverSinkDepth * 0.6f / 0.5f)) * Mathf.Rad2Deg; // 판 반폭 0.5m 기준
        cover.localPosition = coverRestPosition + Vector3.down * coverSinkDepth;
        cover.localRotation = coverRestRotation * Quaternion.Euler(maxTilt, 0f, -maxTilt * 0.7f);
    }

    protected override bool UpdateMotion(float time)
    {
        if (time < riseTime)
        {
            SetSpikeHeight(Mathf.Lerp(hiddenHeight, 0f, EaseOut(time / riseTime)));
            return false;
        }
        if (time < riseTime + holdTime)
        {
            SetSpikeHeight(0f);
            return false;
        }
        float retractT = (time - riseTime - holdTime) / retractTime;
        // SmoothStep: 천천히 시작해 천천히 멈춘다. 내려갈 때는 무거운 판이 가라앉는 느낌.
        SetSpikeHeight(Mathf.Lerp(0f, hiddenHeight, Mathf.SmoothStep(0f, 1f, retractT)));
        return retractT >= 1f;
    }

    protected override void OnResetToArmed()
    {
        SetSpikeHeight(hiddenHeight);
        cover.localPosition = coverRestPosition;
        cover.localRotation = coverRestRotation;
    }

    public override Vector3 GetImpactPoint(Vector3 victimPosition)
    {
        // 가시는 발밑에서 솟으므로 밟은 사람 발밑이 맞는 곳이다.
        return new Vector3(victimPosition.x, transform.position.y, victimPosition.z);
    }

    private void SetSpikeHeight(float height)
    {
        spikes.localPosition = new Vector3(spikesRestPosition.x, height, spikesRestPosition.z);
        // 완전히 숨었을 때는 가시를 끈다. 실내 바닥(돌판 두께 0.4m)은 땅속 가시보다 얇아서
        // 켜 두면 아래층이나 바닥 틈으로 가시 끝이 삐져나와 보인다 (테스트 지적: "막대 다리 위에 뜬 판").
        bool visible = height > hiddenHeight + 0.001f;
        if (spikes.gameObject.activeSelf != visible)
        {
            spikes.gameObject.SetActive(visible);
        }
    }
}
