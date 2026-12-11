// =============================================================================
// CharacterDeathMotion.cs
// 역할: 체력이 0이 되어 쓰러질 때의 동작. 귀엽고 우스꽝스럽게(PEAK 같은 느낌) 넘어진다.
//         1) 휘청: 팔을 허우적거리고 몸이 좌우로 흔들린다
//         2) 털썩: 발을 축으로 앞으로 엎어진다 (점점 빨라지게 = 실제로 넘어지는 느낌)
//         3) 튕김: 땅에 닿고 한 번 살짝 튀었다가 가라앉는다
//         4) 축 늘어짐: 팔은 머리 위로 뻗고 다리는 벌어지고, 가면은 옆으로 돌아간 채 멈춘다
//       부활하면 원래 자세로 돌려놓고 걷기 동작(CharacterLimbAnimator)을 다시 켠다.
// 붙이는 곳: 플레이어 아래 "Visual" 오브젝트 (CharacterLimbAnimator와 같은 곳).
//            네트워크 대원 프리팹의 "Visual"에도 붙는다 (남의 캐릭터가 맞고 쓰러지는 모습).
//
// 왜 물리 래그돌(Rigidbody 여러 개) 대신 코드로 하나:
//   - 우리 캐릭터는 뼈대가 없는 조각 모양이라 래그돌을 만들려면 조각마다 Rigidbody와 관절이 필요하다.
//   - 물리는 매번 결과가 달라서 멀티플레이에서 다른 사람 화면과 맞추기 어렵고, 가끔 몸이 튀거나 땅에 박힌다.
//   - 코드로 하면 숫자 몇 개로 느낌을 고칠 수 있고, 저사양에서도 비용이 거의 없다.
//
// 낙사(맵 밖으로 떨어짐)는 몸이 화면 밖이라 이 동작을 하지 않는다.
// =============================================================================
using UnityEngine;

[DefaultExecutionOrder(100)]
[RequireComponent(typeof(CharacterLimbAnimator))]
public class CharacterDeathMotion : MonoBehaviour
{
    [Header("1) 휘청")]
    [SerializeField, Tooltip("휘청거리는 시간 (초)")]
    private float staggerTime = 0.4f;

    [SerializeField, Tooltip("휘청거릴 때 몸이 좌우로 흔들리는 각도 (도)")]
    private float staggerSwayAngle = 10f;

    [SerializeField, Tooltip("팔을 허우적거리는 각도 (도)")]
    private float flailArmAngle = 70f;

    [SerializeField, Tooltip("팔을 허우적거리는 빠르기 (초당 횟수)")]
    private float flailFrequency = 4f;

    [Header("2) 털썩")]
    [SerializeField, Tooltip("앞으로 엎어지는 데 걸리는 시간 (초)")]
    private float fallTime = 0.45f;

    [SerializeField, Tooltip("엎어진 뒤 몸을 땅 위로 띄우는 높이 (미터). 배와 가면이 땅에 파묻히지 않을 만큼")]
    private float lyingLift = 0.42f;

    [SerializeField, Tooltip("뒤로 벌러덩 넘어질 때 더 띄우는 높이 (미터). 등의 배낭 두께만큼")]
    private float backFallExtraLift = 0.25f;

    [Header("3) 튕김")]
    [SerializeField, Tooltip("땅에 닿고 튀어 오르는 각도 (도)")]
    private float bounceAngle = 9f;

    [SerializeField, Tooltip("튀었다가 가라앉는 시간 (초)")]
    private float bounceTime = 0.35f;

    [Header("4) 축 늘어진 자세")]
    [SerializeField, Tooltip("엎어진 채 팔을 머리 위로 뻗는 각도 (도). 180이면 머리 위로 똑바로")]
    private float limpArmReach = 150f;

    [SerializeField, Tooltip("엎어진 채 팔을 옆으로 벌리는 각도 (도)")]
    private float limpArmSpread = 30f;

    [SerializeField, Tooltip("엎어진 채 다리를 벌리는 각도 (도)")]
    private float limpLegSpread = 14f;

    [SerializeField, Tooltip("가면이 옆으로 돌아가는 각도 (도). 볼을 땅에 댄 느낌")]
    private float limpHeadTurn = 35f;

    // 지금 어느 단계인지. enum = 이름 붙인 번호 목록 (VBA의 Enum과 같다).
    private enum Phase { None, Stagger, Fall, Bounce, Limp }

    private ICrewHealthEvents health; // 내 캐릭터면 PlayerHealth, 남의 캐릭터면 NetworkCrewAvatar
    private CharacterLimbAnimator limbs;
    private CharacterHitReaction hitReaction;
    private Transform upperBody;
    private Transform head;
    private Transform leftArm;
    private Transform rightArm;
    private Transform leftLeg;
    private Transform rightLeg;

    // 부활할 때 되돌려 놓을 원래 자세
    private Vector3 basePosition;
    private Quaternion baseRotation;
    private Vector3 baseScale;
    private Vector3 upperBodyBasePosition;

    private Phase phase = Phase.None;
    private float phaseTime;
    private float fallDirectionSign = 1f; // 앞(+1)으로 엎어진다. 뒤로 밀려 쓰러지면 -1(뒤로 벌러덩)

    private void Awake()
    {
        limbs = GetComponent<CharacterLimbAnimator>();
        TryGetComponent(out hitReaction); // 없어도 된다
        health = GetComponentInParent<ICrewHealthEvents>();
        upperBody = limbs.UpperBody;
        head = limbs.Head;
        leftArm = limbs.LeftArm;
        rightArm = limbs.RightArm;
        leftLeg = limbs.LeftLeg;
        rightLeg = limbs.RightLeg;

        if (health == null || upperBody == null || head == null ||
            leftArm == null || rightArm == null || leftLeg == null || rightLeg == null)
        {
            Debug.LogWarning("[CharacterDeathMotion] 플레이어 체력이나 몸 조각을 찾지 못했습니다. Mirage Crew → Build Test Map으로 다시 만들어 보세요.");
            enabled = false;
            return;
        }

        basePosition = transform.localPosition;
        baseRotation = transform.localRotation;
        baseScale = transform.localScale;
        upperBodyBasePosition = upperBody.localPosition;
    }

    private void OnEnable()
    {
        if (health != null)
        {
            health.Damaged += OnDamaged;
            health.Died += OnDied;
            health.Respawned += OnRespawned;
        }
    }

    private void OnDisable()
    {
        if (health != null)
        {
            health.Damaged -= OnDamaged;
            health.Died -= OnDied;
            health.Respawned -= OnRespawned;
        }
    }

    // 마지막 한 방의 방향을 기억해 둔다. 뒤에서 맞아 앞으로 밀리면 앞으로, 앞에서 맞으면 뒤로 넘어진다.
    // (Damaged가 Died보다 먼저 불린다)
    private void OnDamaged(DamageInfo info)
    {
        if (info.pushDirection.sqrMagnitude > 0f)
        {
            float forward = Vector3.Dot(info.pushDirection, transform.forward);
            fallDirectionSign = forward >= -0.3f ? 1f : -1f;
        }
        else
        {
            // 방향을 모르면 앞으로 엎어진다. 배낭이 등에 얹힌 모습이 제일 귀엽다.
            fallDirectionSign = 1f;
        }
    }

    private void OnDied(DeathCause cause)
    {
        if (cause == DeathCause.Fall)
        {
            return;
        }

        // 걷기 동작과 움찔 동작을 멈춰야 이 스크립트가 팔다리를 마음대로 움직일 수 있다.
        limbs.enabled = false;
        if (hitReaction != null)
        {
            hitReaction.enabled = false;
        }
        transform.localScale = baseScale; // 착지 눌림이 남아 있으면 지운다

        phase = Phase.Stagger;
        phaseTime = 0f;
    }

    private void OnRespawned()
    {
        phase = Phase.None;

        transform.localPosition = basePosition;
        transform.localRotation = baseRotation;
        transform.localScale = baseScale;
        upperBody.localPosition = upperBodyBasePosition;
        upperBody.localRotation = Quaternion.identity;
        head.localRotation = Quaternion.identity;

        // 팔다리 각도는 CharacterLimbAnimator가 다음 프레임에 덮어쓰므로 따로 되돌리지 않아도 된다.
        limbs.enabled = true;
        if (hitReaction != null)
        {
            hitReaction.enabled = true;
        }
    }

    private void LateUpdate()
    {
        if (phase == Phase.None || phase == Phase.Limp)
        {
            // 멈춘 자세는 이미 적용되어 있으므로 매 프레임 할 일이 없다.
            return;
        }

        phaseTime += Time.deltaTime;

        switch (phase)
        {
            case Phase.Stagger:
                ApplyStagger(Mathf.Clamp01(phaseTime / staggerTime));
                if (phaseTime >= staggerTime)
                {
                    NextPhase(Phase.Fall);
                }
                break;

            case Phase.Fall:
                ApplyFall(Mathf.Clamp01(phaseTime / fallTime));
                if (phaseTime >= fallTime)
                {
                    NextPhase(Phase.Bounce);
                }
                break;

            case Phase.Bounce:
                float t = Mathf.Clamp01(phaseTime / bounceTime);
                ApplyBounce(t);
                if (t >= 1f)
                {
                    NextPhase(Phase.Limp);
                }
                break;
        }
    }

    private void NextPhase(Phase next)
    {
        phase = next;
        phaseTime = 0f;
    }

    // 1) 휘청: 두 팔을 번갈아 허우적, 몸은 좌우로 흔들, 가면은 반대로 흔들.
    private void ApplyStagger(float t)
    {
        float wave = Mathf.Sin(phaseTime * flailFrequency * Mathf.PI * 2f);
        float sway = wave * staggerSwayAngle;

        upperBody.localRotation = Quaternion.Euler(-6f * fallDirectionSign * t, 0f, sway);
        head.localRotation = Quaternion.Euler(0f, 0f, -sway * 1.4f);

        // 팔을 위로 크게 들고 번갈아 휘젓는다 (X 음수 = 앞쪽 위)
        leftArm.localRotation = Quaternion.Euler(-flailArmAngle - wave * 30f, 0f, -35f);
        rightArm.localRotation = Quaternion.Euler(-flailArmAngle + wave * 30f, 0f, 35f);

        // 무릎이 풀린 듯 다리를 살짝 벌린다
        leftLeg.localRotation = Quaternion.Euler(0f, 0f, -6f * t);
        rightLeg.localRotation = Quaternion.Euler(0f, 0f, 6f * t);
    }

    // 2) 털썩: 발바닥(Visual 기준점)을 축으로 앞(또는 뒤)으로 90도 넘어간다.
    private void ApplyFall(float t)
    {
        // t*t: 처음엔 천천히, 갈수록 빨라진다. 실제로 몸이 넘어질 때 중력 때문에 이렇게 된다.
        float eased = t * t;
        SetBodyTilt(90f * eased, eased);

        // 넘어지면서 팔을 머리 쪽으로 뻗는다 (손으로 땅을 짚으려는 느낌)
        BlendLimbsToward(eased);
    }

    // 3) 튕김: 땅에 닿은 뒤 한 번 살짝 들렸다가 가라앉는다.
    private void ApplyBounce(float t)
    {
        // sin(π·t)는 0 → 1 → 0으로 한 번 솟는 모양. (1-t)를 곱해 끝으로 갈수록 작아지게 한다.
        float bounce = Mathf.Sin(t * Mathf.PI) * (1f - t) * bounceAngle;
        SetBodyTilt(90f - bounce, 1f);
        BlendLimbsToward(1f);

        // 마지막에 가면이 툭 옆으로 돌아간다
        float headTurn = Mathf.SmoothStep(0f, 1f, t) * limpHeadTurn;
        head.localRotation = Quaternion.Euler(0f, headTurn, 0f);
    }

    // 몸 전체(Visual)를 앞뒤로 기울이고, 기운 만큼 땅 위로 띄운다.
    private void SetBodyTilt(float angle, float liftWeight)
    {
        transform.localRotation = baseRotation * Quaternion.Euler(angle * fallDirectionSign, 0f, 0f);
        Vector3 position = basePosition;
        float lift = fallDirectionSign > 0f ? lyingLift : lyingLift + backFallExtraLift;
        position.y += lift * liftWeight;
        transform.localPosition = position;
    }

    // 지금 팔다리 자세에서 "축 늘어진 자세"로 weight(0~1)만큼 다가간다.
    private void BlendLimbsToward(float weight)
    {
        // 뒤로 넘어질 때는 팔을 머리 위가 아니라 양옆으로 벌린다 (만세 자세가 뒤집혀 보이지 않게)
        float reach = fallDirectionSign > 0f ? -limpArmReach : -40f;
        float spread = fallDirectionSign > 0f ? limpArmSpread : 70f;

        Quaternion leftArmTarget = Quaternion.Euler(reach, 0f, -spread);
        Quaternion rightArmTarget = Quaternion.Euler(reach, 0f, spread);
        Quaternion leftLegTarget = Quaternion.Euler(0f, 0f, -limpLegSpread);
        Quaternion rightLegTarget = Quaternion.Euler(0f, 0f, limpLegSpread);

        // Slerp는 매 프레임 "지금 값"에서 출발하므로, weight를 작게 나눠서 부드럽게 따라가게 한다.
        float follow = Mathf.Clamp01(weight * 0.35f + 0.08f);
        leftArm.localRotation = Quaternion.Slerp(leftArm.localRotation, leftArmTarget, follow);
        rightArm.localRotation = Quaternion.Slerp(rightArm.localRotation, rightArmTarget, follow);
        leftLeg.localRotation = Quaternion.Slerp(leftLeg.localRotation, leftLegTarget, follow);
        rightLeg.localRotation = Quaternion.Slerp(rightLeg.localRotation, rightLegTarget, follow);
        upperBody.localRotation = Quaternion.Slerp(upperBody.localRotation, Quaternion.identity, follow);
        head.localRotation = Quaternion.Slerp(head.localRotation, Quaternion.identity, follow);
    }
}
