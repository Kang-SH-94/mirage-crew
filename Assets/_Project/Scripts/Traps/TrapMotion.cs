// =============================================================================
// TrapMotion.cs
// 역할: 함정이 "발동하는 모습"(가시가 솟고, 통나무가 흔들리고...)의 공통 틀. 종류마다 이 틀을 이어받아 만든다.
// 붙이는 곳: 직접 붙이지 않는다. SpikePlateMotion, SnareMotion 같은 종류별 스크립트를 함정 오브젝트에 붙인다.
//
// 역할 나누기:
//   - TrapMotion(이 파일과 종류별 파일) = 눈에 보이는 움직임만. 피해, 넉백, 먼지, 소리는 하지 않는다.
//   - Trap = 진짜 함정의 규칙 (누가 밟았는지, 피해, 효과). 서버가 판단할 부분.
//   그래서 환각 시스템의 가짜 함정도 같은 모양과 같은 움직임을 쓸 수 있다 (피해는 없이).
//
// abstract(추상) 클래스란: "이 함수들은 반드시 만들어라"라는 빈칸이 있는 틀. 직접 붙일 수 없고,
//   이어받은 클래스(: TrapMotion)가 빈칸(abstract 함수)을 채워야 한다. VBA의 Implements와 비슷하다.
//
// 성능: 움직이는 동안에만 Update가 돈다. 끝나면 enabled = false로 꺼서 가만히 있는 함정은 비용이 0이다.
// =============================================================================
using UnityEngine;

public abstract class TrapMotion : MonoBehaviour
{
    [SerializeField, Tooltip("발동한 순간부터 실제로 맞는 순간까지 걸리는 시간 (초). 통나무가 내려오는 시간, 독침이 날아가는 시간 등")]
    protected float impactDelay = 0.05f;

    /// <summary>이 움직임이 어떤 함정 종류의 것인지. (개발용 이름표 등이 읽는다)</summary>
    public abstract TrapKind Kind { get; }

    /// <summary>발동부터 맞는 순간까지의 시간 (초). Trap이 이만큼 기다렸다가 피해를 준다.</summary>
    public float ImpactDelay => impactDelay;

    // Play 이후 흐른 시간 (초)
    private float playTime;

    protected virtual void Awake()
    {
        // 처음에는 가만히 있으므로 Update를 끈다.
        enabled = false;
    }

    /// <summary>
    /// 발동 모습을 시작한다. victimPosition = 밟은 사람의 발 위치 (올가미가 발목을 감을 곳, 독침이 날아갈 곳).
    /// </summary>
    public void Play(Vector3 victimPosition)
    {
        playTime = 0f;
        OnPlay(victimPosition);
        enabled = true;
    }

    /// <summary>
    /// 숨어 있는 처음 모습으로 바로 되돌린다 (다시 장전).
    /// </summary>
    public void ResetToArmed()
    {
        enabled = false;
        OnResetToArmed();
    }

    private void Update()
    {
        playTime += Time.deltaTime;
        bool isFinished = UpdateMotion(playTime);
        if (isFinished)
        {
            enabled = false;
        }
    }

    /// <summary>발동이 시작될 때 한 번. 처음 자세를 기억하거나 목표 위치를 정한다.</summary>
    protected abstract void OnPlay(Vector3 victimPosition);

    /// <summary>움직이는 동안 매 프레임. time = 발동 후 흐른 시간. 다 끝났으면 true를 돌려준다.</summary>
    protected abstract bool UpdateMotion(float time);

    /// <summary>처음 모습으로 되돌린다.</summary>
    protected abstract void OnResetToArmed();

    /// <summary>
    /// 실제로 부딪히는 위치 (월드 좌표). 이 위치에서 너무 멀면 Trap이 "빗나감"으로 처리한다.
    /// 기본은 함정 가운데.
    /// </summary>
    public virtual Vector3 GetImpactPoint(Vector3 victimPosition)
    {
        return transform.position;
    }

    /// <summary>
    /// 맞은 사람을 밀어낼 방향 (수평, 길이 1). 기본은 함정 가운데에서 바깥쪽.
    /// </summary>
    public virtual Vector3 GetKnockbackDirection(Vector3 victimPosition)
    {
        return GetHorizontalDirection(transform.position, victimPosition, -transform.forward);
    }

    /// <summary>
    /// 사람을 매달아 두는 함정(올가미)만 쓴다. 지금 매달린 발목의 월드 위치와 몸이 뒤집힌 정도(0~1)를 알려 준다.
    /// false를 돌려주면 "밧줄이 풀렸다"는 뜻이고, Trap이 사람을 떨어뜨린다. 기본은 매달지 않음(false).
    /// </summary>
    public virtual bool TryGetHoldAnkle(out Vector3 anklePosition, out float upsideDown)
    {
        anklePosition = Vector3.zero;
        upsideDown = 0f;
        return false;
    }

    /// <summary>
    /// "맞는 구역"을 쓰는 함정인지. true면 Trap이 맞는 순간 밟은 사람 대신 이 구역 안에 있는 사람 모두에게 피해를 준다.
    /// 왜: 벽 창·굴러오는 바위·포자 버섯은 밟는 자리와 맞는 자리가 다르다. 뒤에서 누가 밟으면 앞사람이 맞는다.
    ///     그래서 "방금 일부러 밟은 거야?" 같은 의심과 속이기가 생긴다 (게임의 핵심: 심리전).
    /// </summary>
    public virtual bool UsesStrikeZone => false;

    /// <summary>
    /// 맞는 순간 뒤에도 구역이 위험한 시간 (초). 0이면 맞는 순간 한 번만 검사한다.
    /// 왜: 벽 창은 밟은 뒤 0.45초 딱 한 순간만 검사하면, 발판을 밟고 달려 나간 사람은 창이 나오기 전에 구역을 지나치거나
    ///     아직 닿기 전이라 "분명 밟았는데 안 맞는다"가 된다 (테스트 지적). 창이 나와 있는 동안은 창에 닿으면 누구든 맞는 게 자연스럽다.
    /// </summary>
    public virtual float StrikeWindow => 0f;

    /// <summary>
    /// 맞는 구역(상자)의 가운데·반 크기·회전 (월드 좌표). UsesStrikeZone이 true인 함정만 채운다.
    /// </summary>
    public virtual void GetStrikeZone(out Vector3 center, out Vector3 halfExtents, out Quaternion rotation)
    {
        center = transform.position;
        halfExtents = Vector3.one * 0.5f;
        rotation = transform.rotation;
    }

    /// <summary>from에서 to로 향하는 수평 방향 (길이 1). 두 점이 겹치면 fallback을 쓴다.</summary>
    protected static Vector3 GetHorizontalDirection(Vector3 from, Vector3 to, Vector3 fallback)
    {
        Vector3 direction = to - from;
        direction.y = 0f;
        if (direction.sqrMagnitude < 0.0001f)
        {
            direction = fallback;
            direction.y = 0f;
        }
        return direction.normalized;
    }

    /// <summary>
    /// 유니티 기본 원기둥(높이 2m)을 두 점 사이에 늘여 놓는다. 밧줄, 철선을 표현할 때 쓴다.
    /// 부모의 크기(scale)가 1이라고 가정한다. 맵 만들기 도구(에디터)도 같은 함수를 써서 처음 모습을 맞춘다.
    /// </summary>
    public static void StretchBetween(Transform cylinder, Vector3 from, Vector3 to, float thickness)
    {
        Vector3 direction = to - from;
        float length = direction.magnitude;
        if (length < 0.0001f)
        {
            return;
        }
        cylinder.position = (from + to) * 0.5f;
        // FromToRotation: 원기둥의 세로축(위쪽)을 두 점을 잇는 방향으로 돌린다.
        cylinder.rotation = Quaternion.FromToRotation(Vector3.up, direction / length);
        cylinder.localScale = new Vector3(thickness, length * 0.5f, thickness);
    }

    /// <summary>처음엔 빠르고 끝에서 천천히 멈추는 0~1 곡선 (빠르게 튀어나오는 동작에 쓴다).</summary>
    protected static float EaseOut(float t)
    {
        t = Mathf.Clamp01(t);
        return 1f - (1f - t) * (1f - t);
    }

    /// <summary>천천히 시작해 빨라지는 0~1 곡선 (떨어지는 동작에 쓴다. 중력처럼).</summary>
    protected static float EaseIn(float t)
    {
        t = Mathf.Clamp01(t);
        return t * t;
    }
}
