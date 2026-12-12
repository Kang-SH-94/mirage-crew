// =============================================================================
// CharacterHangPose.cs
// 역할: 올가미에 발목이 걸려 "거꾸로 매달린" 자세. 몸 전체를 발목 기준으로 뒤집고,
//       팔은 머리 쪽(땅 쪽)으로 축 늘어뜨리고, 안 걸린 다리는 구부리고, 몸이 대롱대롱 흔들린다.
//       밧줄이 풀려 떨어지면 머리부터 땅에 닿을 때까지 거꾸로 있다가, 닿은 뒤 굴러서 똑바로 돌아온다.
// 붙이는 곳: 플레이어 아래 "Visual" 오브젝트 (CharacterLimbAnimator와 같은 곳). Build Test Map이 붙인다.
//
// 어떻게 동작하나:
//   PlayerMovement.IsHeld / HeldUpsideDown 값만 "읽어서" 자세를 만든다. 매달리는 규칙(언제, 어디에)은 함정(Trap)이 정한다.
//   Visual의 기준점은 발바닥이다. 그래서 Visual을 X축으로 180도 돌리면 발바닥을 축으로 몸이 아래로 뒤집힌다.
//   뒤집힌 만큼 Visual을 위로 2m(키) 올려서, 뒤집힌 몸이 충돌체(캡슐) 안에 그대로 들어가게 한다.
//
// 다른 스크립트와 순서:
//   걷기 자세(CharacterLimbAnimator, 기본 순서) → 움찔(CharacterHitReaction, 100) → 이 스크립트(110).
//   가장 나중에 실행되어 팔다리 각도를 덮어쓴다. 쓰러짐 동작(CharacterDeathMotion)과 싸우지 않도록
//   쓰러지면(IsDead) 바로 원래 자세로 되돌리고 손을 뗀다.
// =============================================================================
using UnityEngine;

[DefaultExecutionOrder(110)]
[RequireComponent(typeof(CharacterLimbAnimator))]
public class CharacterHangPose : MonoBehaviour
{
    [Header("매달린 자세")]
    [SerializeField, Tooltip("팔을 머리 쪽(거꾸로면 땅 쪽)으로 들어 올리는 각도 (도). 180에 가까울수록 만세 자세")]
    private float armDangleAngle = 165f;

    [SerializeField, Tooltip("안 걸린 다리(오른쪽)를 구부리는 각도 (도)")]
    private float freeLegBendAngle = 55f;

    [SerializeField, Tooltip("대롱대롱 흔들리는 최대 각도 (도)")]
    private float swayAngle = 9f;

    [SerializeField, Tooltip("흔들리는 빠르기 (초당 왕복 횟수)")]
    private float swayFrequency = 0.9f;

    [SerializeField, Tooltip("팔을 허우적거리는 각도 (도). 버둥거리는 느낌")]
    private float armFlailAngle = 14f;

    [Header("떨어진 뒤")]
    [SerializeField, Tooltip("땅에 머리가 닿은 뒤 굴러서 똑바로 돌아오는 시간 (초)")]
    private float recoverTime = 0.35f;

    [SerializeField, Tooltip("키 (미터). 뒤집힌 몸을 이만큼 올려 충돌체 안에 맞춘다. CharacterController 높이와 같게")]
    private float bodyHeight = 2.2f;

    private PlayerMovement movement;
    private PlayerHealth health;
    private Transform leftArm;
    private Transform rightArm;
    private Transform rightLeg;

    private Vector3 basePosition;
    private Quaternion baseRotation;

    // 지금 뒤집힌 정도 (0 = 똑바로, 1 = 거꾸로). 매달린 동안은 함정이 정한 값을 따르고,
    // 풀린 뒤에는 땅에 닿을 때까지 그대로 두었다가 recoverTime 동안 0으로 줄인다.
    private float flip;
    private bool isActive;  // 이 스크립트가 지금 Visual을 움직이고 있는지
    private float swayTime;

    private void Awake()
    {
        CharacterLimbAnimator limbs = GetComponent<CharacterLimbAnimator>();
        leftArm = limbs.LeftArm;
        rightArm = limbs.RightArm;
        rightLeg = limbs.RightLeg;
        movement = GetComponentInParent<PlayerMovement>();
        health = GetComponentInParent<PlayerHealth>();

        if (movement == null || health == null || leftArm == null || rightArm == null || rightLeg == null)
        {
            Debug.LogWarning("[CharacterHangPose] 플레이어 이동이나 몸 조각을 찾지 못했습니다. Mirage Crew → Build Test Map으로 다시 만들어 보세요.");
            enabled = false;
            return;
        }
        basePosition = transform.localPosition;
        baseRotation = transform.localRotation;
    }

    private void LateUpdate()
    {
        // 쓰러지면 쓰러짐 동작에게 맡긴다. 뒤집힌 채로 넘겨주면 이상하게 꺾이므로 먼저 원래대로 돌린다.
        if (health.IsDead)
        {
            if (isActive)
            {
                StopPose();
            }
            return;
        }

        if (movement.IsHeld)
        {
            isActive = true;
            flip = movement.HeldUpsideDown;
            swayTime += Time.deltaTime;
        }
        else if (isActive)
        {
            // 밧줄이 풀렸다. 공중에서는 거꾸로 떨어지고, 땅에 닿으면 굴러서 일어난다.
            if (movement.IsGrounded)
            {
                flip = Mathf.MoveTowards(flip, 0f, Time.deltaTime / recoverTime);
            }
            if (flip <= 0f)
            {
                StopPose();
                return;
            }
        }
        else
        {
            return; // 평소에는 아무것도 안 한다
        }

        ApplyPose();
    }

    private void ApplyPose()
    {
        // 발목(발바닥 기준점)을 축으로 흔들린다. 매달려 있을 때만 흔들고, 떨어지는 중엔 멈춘다.
        float swayWeight = movement.IsHeld ? flip : 0f;
        float sway = Mathf.Sin(swayTime * swayFrequency * Mathf.PI * 2f) * swayAngle * swayWeight;
        float twist = Mathf.Sin(swayTime * swayFrequency * 0.7f * Mathf.PI * 2f) * 25f * swayWeight; // 빙글 돌기

        // 180도 * flip 만큼 뒤집는다.
        transform.localRotation = baseRotation * Quaternion.Euler(180f * flip + sway, twist, 0f);

        // 뒤집힌 만큼 위로 올린다.
        //   매달린 동안: 발목이 고정점이라 flip에 비례해 올린다 (PlayerMovement가 몸을 옮기는 공식과 같다).
        //   떨어진 뒤 굴러 일어날 때: 몸에서 가장 낮은 곳(발 또는 머리)이 늘 땅에 닿도록 올린다.
        //   머리 높이 = 발 + 키 × cos(뒤집힌 각도). cos가 음수(머리가 발보다 아래)인 만큼만 올리면 된다.
        float lift = movement.IsHeld
            ? flip
            : Mathf.Max(0f, -Mathf.Cos(Mathf.PI * flip));
        transform.localPosition = basePosition + Vector3.up * (bodyHeight * lift);

        // 땅에 닿은 뒤에는 팔다리를 건드리지 않는다. 착지 피격 자세(CharacterHitReaction의 HardLanding)가 보이게.
        if (!movement.IsHeld && movement.IsGrounded)
        {
            return;
        }

        // 팔: X 음수(-)가 앞쪽 위. -165도면 머리 위로 쭉 뻗은 모양 = 거꾸로일 때 땅 쪽으로 늘어진 모양.
        float flail = Mathf.Sin(swayTime * 9f) * armFlailAngle * swayWeight;
        float arm = -armDangleAngle * flip;
        leftArm.localRotation = Quaternion.Euler(arm + flail, 0f, -12f * flip);
        rightArm.localRotation = Quaternion.Euler(arm - flail, 0f, 12f * flip);

        // 왼다리는 밧줄에 걸려 쭉 펴진 채(걷기 자세 그대로), 오른다리만 구부린다.
        rightLeg.localRotation = Quaternion.Euler(-freeLegBendAngle * flip, 0f, 8f * flip);
    }

    private void StopPose()
    {
        isActive = false;
        flip = 0f;
        swayTime = 0f;
        transform.localPosition = basePosition;
        transform.localRotation = baseRotation;
        // 팔다리 각도는 CharacterLimbAnimator가 다음 프레임에 다시 덮어쓰므로 되돌리지 않아도 된다.
    }
}
