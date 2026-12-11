// =============================================================================
// CharacterHitReaction.cs
// 역할: 피해를 받았을 때 캐릭터가 "움찔" 하는 자세. 몸이 맞은 반대쪽으로 젖혀지고,
//       팔이 번쩍 들리고, 가면(머리)이 흔들렸다가 0.5초쯤 뒤 원래 자세로 돌아온다.
// 붙이는 곳: 플레이어 아래 "Visual" 오브젝트 (CharacterLimbAnimator와 같은 곳).
//
// 어떻게 섞나:
//   CharacterLimbAnimator가 매 프레임 걷기 자세를 "덮어쓴" 다음에, 이 스크립트가 그 위에 움찔 각도를 "더한다".
//   그래서 걷다가 맞아도 걸음은 그대로 이어지고 움찔만 얹힌다.
//   순서를 보장하려고 [DefaultExecutionOrder(100)]을 붙였다. 숫자가 클수록 나중에 실행된다
//   (기본 스크립트는 0이므로 CharacterLimbAnimator보다 늦게 실행된다).
//
// 뒤에서 봐도 맞은 게 보이도록 (CLAUDE.md 11번) 자세를 크게 잡았다.
// 눈 피로를 줄이려고 번쩍임·흰 화면은 쓰지 않고 자세로만 보여 준다.
// =============================================================================
using UnityEngine;

[DefaultExecutionOrder(100)]
[RequireComponent(typeof(CharacterLimbAnimator))]
public class CharacterHitReaction : MonoBehaviour
{
    [Header("움찔 자세")]
    [SerializeField, Tooltip("맞은 반대쪽으로 상체가 젖혀지는 최대 각도 (도)")]
    private float bodyLeanAngle = 24f;

    [SerializeField, Tooltip("팔이 놀라서 들리는 각도 (도). 앞쪽 위로 들린다")]
    private float armLiftAngle = 40f;

    [SerializeField, Tooltip("팔이 옆으로 벌어지는 각도 (도)")]
    private float armSpreadAngle = 25f;

    [SerializeField, Tooltip("가면(머리)이 좌우로 흔들리는 처음 각도 (도). 점점 줄어든다")]
    private float headWobbleAngle = 12f;

    [SerializeField, Tooltip("가면이 흔들리는 빠르기 (초당 흔들림 횟수)")]
    private float headWobbleFrequency = 5f;

    [Header("시간")]
    [SerializeField, Tooltip("움찔 자세까지 가는 시간 (초). 짧을수록 '탁' 맞은 느낌")]
    private float riseTime = 0.06f;

    [SerializeField, Tooltip("원래 자세로 돌아오는 데 걸리는 시간 (초)")]
    private float recoverTime = 0.45f;

    private PlayerHealth health;
    private Transform upperBody;
    private Transform head;
    private Transform leftArm;
    private Transform rightArm;

    // 진행 중인 움찔의 정보. 맞을 때 한 번 정하고, 매 프레임 시간만 늘린다.
    private float elapsed;
    private bool isPlaying;
    private float leanX;   // 앞(+)·뒤(-)로 젖히는 각도
    private float leanZ;   // 옆으로 젖히는 각도
    private float wobbleSide; // 가면이 처음 흔들리는 방향 (+1 / -1)

    private void Awake()
    {
        // GetComponent는 시작할 때 한 번만 하고 기억해 둔다 (매 프레임 하면 느리다).
        CharacterLimbAnimator limbs = GetComponent<CharacterLimbAnimator>();
        upperBody = limbs.UpperBody;
        head = limbs.Head;
        leftArm = limbs.LeftArm;
        rightArm = limbs.RightArm;
        health = GetComponentInParent<PlayerHealth>();

        if (health == null || upperBody == null || head == null || leftArm == null || rightArm == null)
        {
            Debug.LogWarning("[CharacterHitReaction] 플레이어 체력이나 몸 조각을 찾지 못했습니다. Mirage Crew → Build Test Map으로 다시 만들어 보세요.");
            enabled = false;
        }
    }

    private void OnEnable()
    {
        if (health != null)
        {
            health.Damaged += OnDamaged;
        }
    }

    private void OnDisable()
    {
        if (health != null)
        {
            health.Damaged -= OnDamaged;
        }
        isPlaying = false;
    }

    private void OnDamaged(DamageInfo info)
    {
        // 밀려나는 방향을 캐릭터 기준(앞·옆)으로 바꾼다.
        // 방향을 모르면 "앞에서 맞음" = 뒤로 밀림으로 처리한다.
        Vector3 localPush = info.pushDirection.sqrMagnitude > 0f
            ? transform.InverseTransformDirection(info.pushDirection)
            : Vector3.back;

        // 상체는 밀려나는 쪽으로 젖혀진다.
        // X축 +는 앞으로 숙이기, Z축 +는 왼쪽(-x)으로 기울기라서 옆 방향은 부호를 뒤집는다.
        leanX = localPush.z * bodyLeanAngle;
        leanZ = -localPush.x * bodyLeanAngle;
        wobbleSide = localPush.x >= 0f ? 1f : -1f;

        elapsed = 0f;
        isPlaying = true;
    }

    private void LateUpdate()
    {
        if (!isPlaying)
        {
            return;
        }

        elapsed += Time.deltaTime;
        if (elapsed >= riseTime + recoverTime)
        {
            isPlaying = false;
            return;
        }

        float weight = GetWeight(elapsed);

        // localRotation = 걷기 자세 * 움찔 각도 → 걷기 자세 위에 움찔을 "얹는다".
        upperBody.localRotation *= Quaternion.Euler(leanX * weight, 0f, leanZ * weight);

        // 팔은 X 음수(-)가 앞, 왼팔은 Z 음수(-)가 바깥이다 (CharacterLimbAnimator 맨 위 설명 참고).
        float lift = -armLiftAngle * weight;
        float spread = armSpreadAngle * weight;
        leftArm.localRotation *= Quaternion.Euler(lift, 0f, -spread);
        rightArm.localRotation *= Quaternion.Euler(lift, 0f, spread);

        // 가면은 좌우로 흔들리다 잦아든다 (사인 × 점점 줄어드는 값). 맞은 순간부터 흔들리게 elapsed를 그대로 쓴다.
        float wobble = Mathf.Sin(elapsed * headWobbleFrequency * Mathf.PI * 2f) * (1f - elapsed / (riseTime + recoverTime));
        head.localRotation *= Quaternion.Euler(-leanX * 0.4f * weight, 0f, wobble * headWobbleAngle * wobbleSide);
    }

    // 0 → 1 (riseTime 동안 빠르게) → 0 (recoverTime 동안 부드럽게).
    private float GetWeight(float time)
    {
        if (time < riseTime)
        {
            return time / riseTime;
        }
        float recover = (time - riseTime) / recoverTime;
        // SmoothStep: 끝부분이 부드럽게 멈춘다. 1에서 빼서 "줄어드는" 곡선으로 쓴다.
        return 1f - Mathf.SmoothStep(0f, 1f, recover);
    }
}
