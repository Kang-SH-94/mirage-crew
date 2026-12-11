// =============================================================================
// CharacterHitReaction.cs
// 역할: 피해를 받았을 때 캐릭터의 "움찔" 자세. 맞는 방식(HitStyle)마다 자세가 다르다.
//         Push       : 맞은 반대쪽으로 상체가 젖혀지고 팔이 들림 (기본)
//         PopUp      : 발밑에서 찔려 펄쩍. 다리를 움츠리고 두 팔을 번쩍 위로 (가시 발판)
//         HeavySwing : 옆에서 크게 얻어맞아 몸이 옆으로 확 꺾이고 반대쪽 발이 들림 (흔들 통나무)
//         Sting      : 따끔! 어깨를 움츠리고 맞은 쪽으로 몸을 비틀며 손으로 감쌈 (독침)
//         HardLanding: 떨어져서 쿵! 몸이 납작 눌리고 다리가 벌어지고 팔이 땅을 짚듯 퍼짐 (구덩이, 올가미)
// 붙이는 곳: 플레이어 아래 "Visual" 오브젝트 (CharacterLimbAnimator와 같은 곳).
//            네트워크 대원 프리팹의 "Visual"에도 붙는다 (남의 캐릭터가 맞고 쓰러지는 모습).
//
// 어떻게 섞나:
//   CharacterLimbAnimator가 매 프레임 걷기 자세를 "덮어쓴" 다음에, 이 스크립트가 그 위에 움찔 각도를 "더한다".
//   그래서 걷다가 맞아도 걸음은 그대로 이어지고 움찔만 얹힌다.
//   순서를 보장하려고 [DefaultExecutionOrder(100)]을 붙였다. 숫자가 클수록 나중에 실행된다.
//
// 각도 방향 (CharacterLimbAnimator 맨 위 설명과 같다):
//   팔·다리 X축 -는 앞, +는 뒤. 왼팔·왼다리 Z축 -는 바깥으로 벌리기 (오른쪽은 +).
//   상체 X축 +는 앞으로 숙이기, Z축 +는 왼쪽으로 기울기.
//
// 뒤에서 봐도 무슨 일인지 보이도록 (CLAUDE.md 11번) 자세를 크게 잡았다.
// 눈 피로를 줄이려고 번쩍임·흰 화면은 쓰지 않고 자세로만 보여 준다.
// =============================================================================
using UnityEngine;

[DefaultExecutionOrder(100)]
[RequireComponent(typeof(CharacterLimbAnimator))]
public class CharacterHitReaction : MonoBehaviour
{
    [Header("Push (기본: 뒤로 젖혀짐)")]
    [SerializeField, Tooltip("맞은 반대쪽으로 상체가 젖혀지는 최대 각도 (도)")]
    private float pushLeanAngle = 24f;
    [SerializeField, Tooltip("움찔이 끝나는 데 걸리는 시간 (초)")]
    private float pushDuration = 0.5f;

    [Header("PopUp (가시: 펄쩍)")]
    [SerializeField, Tooltip("두 다리를 움츠려 앞으로 끌어올리는 각도 (도)")]
    private float popLegTuck = 55f;
    [SerializeField, Tooltip("두 팔을 위로 번쩍 드는 각도 (도). 180이면 머리 위로 똑바로")]
    private float popArmRaise = 150f;
    [SerializeField, Tooltip("움찔이 끝나는 데 걸리는 시간 (초)")]
    private float popDuration = 0.6f;

    [Header("HeavySwing (통나무: 크게 옆으로)")]
    [SerializeField, Tooltip("몸이 옆으로 꺾이는 각도 (도)")]
    private float swingSideAngle = 38f;
    [SerializeField, Tooltip("반대쪽 다리가 들리는 각도 (도)")]
    private float swingLegLift = 35f;
    [SerializeField, Tooltip("움찔이 끝나는 데 걸리는 시간 (초)")]
    private float swingDuration = 0.75f;

    [Header("Sting (독침: 따끔)")]
    [SerializeField, Tooltip("어깨를 움츠리며 몸을 비트는 각도 (도)")]
    private float stingTwistAngle = 22f;
    [SerializeField, Tooltip("맞은 쪽 손이 맞은 곳을 감싸러 가는 각도 (도)")]
    private float stingHandReach = 75f;
    [SerializeField, Tooltip("움찔이 끝나는 데 걸리는 시간 (초). 짧고 빠르게")]
    private float stingDuration = 0.4f;

    [Header("HardLanding (구덩이·올가미: 떨어져서 쿵)")]
    [SerializeField, Tooltip("몸이 아래로 눌리는 깊이 (미터)")]
    private float landSquashDepth = 0.16f;
    [SerializeField, Tooltip("다리를 옆으로 벌리는 각도 (도)")]
    private float landLegSpread = 28f;
    [SerializeField, Tooltip("팔이 땅을 짚듯 옆으로 퍼지는 각도 (도)")]
    private float landArmSpread = 65f;
    [SerializeField, Tooltip("움찔이 끝나는 데 걸리는 시간 (초)")]
    private float landDuration = 0.7f;

    [Header("공통")]
    [SerializeField, Tooltip("움찔 자세까지 가는 시간 (초). 짧을수록 '탁' 맞은 느낌")]
    private float riseTime = 0.06f;
    [SerializeField, Tooltip("가면(머리)이 흔들리는 처음 각도 (도). 점점 줄어든다")]
    private float headWobbleAngle = 12f;
    [SerializeField, Tooltip("가면이 흔들리는 빠르기 (초당 흔들림 횟수)")]
    private float headWobbleFrequency = 5f;

    private ICrewHealthEvents health; // 내 캐릭터면 PlayerHealth, 남의 캐릭터면 NetworkCrewAvatar
    private Transform upperBody;
    private Transform head;
    private Transform leftArm;
    private Transform rightArm;
    private Transform leftLeg;
    private Transform rightLeg;

    // 진행 중인 움찔의 정보. 맞을 때 한 번 정하고, 매 프레임 시간만 늘린다.
    private HitStyle style;
    private float elapsed;
    private float duration;
    private bool isPlaying;
    private Vector3 localPush;  // 밀려나는 방향 (캐릭터 기준. x = 오른쪽, z = 앞)
    private float side;         // 맞은 쪽 (+1 = 오른쪽에서 밀림 → 왼쪽으로 꺾임 기준값)

    private void Awake()
    {
        // GetComponent는 시작할 때 한 번만 하고 기억해 둔다 (매 프레임 하면 느리다).
        CharacterLimbAnimator limbs = GetComponent<CharacterLimbAnimator>();
        upperBody = limbs.UpperBody;
        head = limbs.Head;
        leftArm = limbs.LeftArm;
        rightArm = limbs.RightArm;
        leftLeg = limbs.LeftLeg;
        rightLeg = limbs.RightLeg;
        health = GetComponentInParent<ICrewHealthEvents>();

        if (health == null || upperBody == null || head == null ||
            leftArm == null || rightArm == null || leftLeg == null || rightLeg == null)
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
        // 밀려나는 방향을 캐릭터 기준(앞·옆)으로 바꾼다. 방향을 모르면 "앞에서 맞음" = 뒤로 밀림.
        localPush = info.pushDirection.sqrMagnitude > 0f
            ? transform.InverseTransformDirection(info.pushDirection)
            : Vector3.back;
        localPush.y = 0f;
        side = localPush.x >= 0f ? 1f : -1f;

        style = info.style;
        duration = GetDuration(style);
        elapsed = 0f;
        isPlaying = true;
    }

    private float GetDuration(HitStyle hitStyle)
    {
        switch (hitStyle)
        {
            case HitStyle.PopUp: return popDuration;
            case HitStyle.HeavySwing: return swingDuration;
            case HitStyle.Sting: return stingDuration;
            case HitStyle.HardLanding: return landDuration;
            default: return pushDuration;
        }
    }

    private void LateUpdate()
    {
        if (!isPlaying)
        {
            return;
        }

        elapsed += Time.deltaTime;
        if (elapsed >= duration)
        {
            isPlaying = false;
            return;
        }

        float weight = GetWeight(elapsed);

        switch (style)
        {
            case HitStyle.PopUp: ApplyPopUp(weight); break;
            case HitStyle.HeavySwing: ApplyHeavySwing(weight); break;
            case HitStyle.Sting: ApplySting(weight); break;
            case HitStyle.HardLanding: ApplyHardLanding(weight); break;
            default: ApplyPush(weight); break;
        }

        // 가면은 좌우로 흔들리다 잦아든다 (사인 × 점점 줄어드는 값). 독침은 짧아서 흔들지 않는다.
        if (style != HitStyle.Sting)
        {
            float fade = 1f - elapsed / duration;
            float wobble = Mathf.Sin(elapsed * headWobbleFrequency * Mathf.PI * 2f) * fade * headWobbleAngle * side;
            head.localRotation *= Quaternion.Euler(0f, 0f, wobble);
        }
    }

    // 0 → 1 (riseTime 동안 빠르게) → 0 (나머지 시간 동안 부드럽게).
    private float GetWeight(float time)
    {
        if (time < riseTime)
        {
            return time / riseTime;
        }
        float recover = (time - riseTime) / Mathf.Max(0.01f, duration - riseTime);
        // SmoothStep: 끝부분이 부드럽게 멈춘다. 1에서 빼서 "줄어드는" 곡선으로 쓴다.
        return 1f - Mathf.SmoothStep(0f, 1f, recover);
    }

    // localRotation *= 회전 : 지금 자세(걷기) 위에 회전을 "얹는다".
    private static void AddRotation(Transform part, float x, float y, float z)
    {
        part.localRotation *= Quaternion.Euler(x, y, z);
    }

    // ---- 자세별 ----

    private void ApplyPush(float w)
    {
        float leanX = localPush.z * pushLeanAngle;
        float leanZ = -localPush.x * pushLeanAngle;
        AddRotation(upperBody, leanX * w, 0f, leanZ * w);
        AddRotation(leftArm, -40f * w, 0f, -25f * w);
        AddRotation(rightArm, -40f * w, 0f, 25f * w);
        AddRotation(head, -leanX * 0.4f * w, 0f, 0f);
    }

    private void ApplyPopUp(float w)
    {
        // 발밑이 따끔 → 두 다리를 앞으로 움츠리고, 두 팔을 번쩍, 상체는 살짝 뒤로 젖히며 가면은 위를 본다.
        AddRotation(leftLeg, -popLegTuck * w, 0f, -8f * w);
        AddRotation(rightLeg, -popLegTuck * 0.8f * w, 0f, 8f * w);
        AddRotation(leftArm, -popArmRaise * w, 0f, -20f * w);
        AddRotation(rightArm, -popArmRaise * w, 0f, 20f * w);
        AddRotation(upperBody, -12f * w, 0f, 0f);
        AddRotation(head, -18f * w, 0f, 0f);
    }

    private void ApplyHeavySwing(float w)
    {
        // 밀려나는 쪽으로 몸이 확 꺾인다. 밀리는 쪽 반대 발이 들리고, 팔은 밀리는 반대쪽으로 날린다.
        float bend = -side * swingSideAngle * w; // 오른쪽(+x)으로 밀리면 오른쪽으로 기울기 = Z 음수
        AddRotation(upperBody, 8f * w, 0f, bend);
        Transform liftedLeg = side > 0f ? leftLeg : rightLeg;
        // 들리는 다리는 바깥쪽으로 벌어진다 (왼다리 바깥 = Z 음수, 오른다리 바깥 = Z 양수)
        AddRotation(liftedLeg, 0f, 0f, -side * swingLegLift * w);
        AddRotation(leftArm, -30f * w, 0f, (side > 0f ? -70f : -20f) * w);
        AddRotation(rightArm, -30f * w, 0f, (side > 0f ? 20f : 70f) * w);
        AddRotation(head, 0f, 0f, bend * 0.6f);
    }

    private void ApplySting(float w)
    {
        // 맞은 쪽(밀리는 반대쪽)으로 몸을 비틀며 움츠린다. 그쪽 손이 맞은 곳을 감싼다.
        float twist = side * stingTwistAngle * w; // 맞은 곳을 쳐다보는 방향
        AddRotation(upperBody, 10f * w, -twist, 0f);
        Transform hitSideArm = side > 0f ? leftArm : rightArm; // 오른쪽으로 밀렸다 = 왼쪽에서 맞음
        Transform otherArm = side > 0f ? rightArm : leftArm;
        float inward = side > 0f ? 25f : -25f; // 팔을 몸 안쪽으로 모으기
        AddRotation(hitSideArm, -stingHandReach * w, 0f, inward * w);
        AddRotation(otherArm, -20f * w, 0f, -inward * 0.5f * w);
        AddRotation(head, 12f * w, -twist * 1.2f, 0f);
    }

    private void ApplyHardLanding(float w)
    {
        // 쿵! 상체가 아래로 눌리며 앞으로 숙여지고, 다리는 옆으로 벌어지고, 팔은 땅을 짚듯 옆·아래로 퍼진다.
        // 상체 위치는 CharacterLimbAnimator가 매 프레임 새로 정하므로, 여기서 빼도 쌓이지 않는다.
        upperBody.localPosition += Vector3.down * (landSquashDepth * w);
        AddRotation(upperBody, 22f * w, 0f, 0f);
        AddRotation(leftLeg, -20f * w, 0f, -landLegSpread * w);
        AddRotation(rightLeg, -20f * w, 0f, landLegSpread * w);
        AddRotation(leftArm, -25f * w, 0f, -landArmSpread * w);
        AddRotation(rightArm, -25f * w, 0f, landArmSpread * w);
        AddRotation(head, -12f * w, 0f, 0f); // 가면은 들어서 앞을 본다 (얼굴을 땅에 박지 않게)
    }
}
