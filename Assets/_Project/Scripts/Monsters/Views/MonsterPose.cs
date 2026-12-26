// =============================================================================
// MonsterPose.cs
// 역할: 몬스터 자세(애니메이션)의 공통 틀. 상태와 움직이는 빠르기를 받아 몸 조각을 돌리고 옮긴다.
//       뼈대(리그)나 Animator 없이 코드로 흔든다. 대원 팔다리(CharacterLimbAnimator)와 같은 방식이다.
// 붙이는 곳: 직접 붙이지 않는다. FoxPose, GoatPose 등 종류별 자세가 이걸 물려받아 몬스터 루트에 붙는다.
//
// 규칙 (CLAUDE.md 11번): 큰 동작은 뒤에서 봐도 무엇을 하는지 알 수 있게, 그러나 번쩍임·빠른 깜빡임 없이.
// 성능: 매 프레임 Transform 몇 개의 각도만 바꾼다. 메모리 할당 없음.
// =============================================================================
using UnityEngine;

public abstract class MonsterPose : MonoBehaviour
{
    /// <summary>
    /// 매 프레임 MonsterView가 부른다.
    /// stateTime = 이 상태가 된 지 몇 초, moveSpeed = 지금 움직이는 빠르기(초당 미터), time = 게임 시각.
    /// </summary>
    public abstract void Animate(MonsterState state, float stateTime, float moveSpeed, float time);

    /// <summary>
    /// 네 발 몬스터의 몸 길이 절반(m). 0보다 크면 MonsterView가 앞발·뒷발 땅 높이를 재서 몸을 비탈에 눕힌다.
    /// 날벌레·석상·상자는 0 그대로 둔다 (눕히지 않는다).
    /// </summary>
    public virtual float HalfBodyLength => 0f;

    /// <summary>조각의 처음 각도를 기억해 둔다 (자세는 처음 각도에 더해서 만든다).</summary>
    protected static Quaternion Rest(Transform part)
    {
        return part != null ? part.localRotation : Quaternion.identity;
    }

    /// <summary>처음 각도에서 x, y, z(도)만큼 더 돌린다.</summary>
    protected static void Turn(Transform part, Quaternion rest, float x, float y, float z)
    {
        if (part != null)
        {
            part.localRotation = rest * Quaternion.Euler(x, y, z);
        }
    }

    /// <summary>a에서 b로 천천히 다가가는 값 (자세가 홱 바뀌지 않게). k가 클수록 빨리 바뀐다.</summary>
    protected static float Approach(float current, float target, float k)
    {
        return Mathf.Lerp(current, target, 1f - Mathf.Exp(-k * Time.deltaTime));
    }
}
