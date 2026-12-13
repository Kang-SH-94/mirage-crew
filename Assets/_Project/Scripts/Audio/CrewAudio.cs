// =============================================================================
// CrewAudio.cs
// 역할: 대원 한 명의 몸에서 나는 소리: 발소리, 점프, 착지, 맞는 소리, 쓰러짐, 다시 일어남.
//       내 캐릭터와 다른 사람 캐릭터가 똑같이 쓴다 (다른 사람의 발소리도 3D로 들린다).
// 붙이는 곳: 직접 붙이지 않는다. CharacterLimbAnimator가 시작할 때 대원 오브젝트에 자동으로 붙인다.
//
// 어떻게 알아내나:
//   - 속도와 땅에 있는지는 ICrewMotionSource (내 캐릭터는 PlayerMovement, 남은 NetworkCrewAvatar)에서 읽는다.
//   - 맞음·쓰러짐은 ICrewHealthEvents 이벤트에서 받는다. 네트워크로 따로 보내는 소리 정보는 없다.
//   - 발소리는 "걸은 거리"가 보폭만큼 쌓일 때마다 한 번 낸다. 빨리 뛰면 보폭이 길어 소리 간격이 짧아진다.
//
// 성능: Update에서 하는 일은 곱셈·덧셈 몇 번이다. 소리를 낼 때만 AudioDirector에 한 줄 부탁한다.
// =============================================================================
using UnityEngine;

public class CrewAudio : MonoBehaviour
{
    [SerializeField, Tooltip("한 걸음 사이의 거리 (미터). 걸은 거리가 이만큼 쌓이면 발소리 한 번")]
    private float walkStride = 1.6f;

    [SerializeField, Tooltip("달릴 때 한 걸음 사이의 거리 (미터). 걷기보다 길다")]
    private float sprintStride = 2.1f;

    [SerializeField, Range(0f, 1f), Tooltip("발소리 크기. 발소리는 계속 나는 소리라 작게 둔다")]
    private float stepVolume = 0.45f;

    [SerializeField, Range(0f, 1f), Tooltip("달릴 때 발소리에 곱하는 배율 (달리면 조금 더 크게 들린다)")]
    private float sprintVolumeBoost = 1.3f;

    [SerializeField, Range(0f, 1f), Tooltip("점프·착지 소리 크기")]
    private float jumpLandVolume = 0.6f;

    [SerializeField, Tooltip("이 속도(미터/초)보다 느리면 걷는 것으로 치지 않는다 (제자리에서 서성일 때 소리 방지)")]
    private float minWalkSpeed = 0.6f;

    [SerializeField, Tooltip("공중에 이 시간(초) 이상 떠 있었을 때만 착지 소리를 낸다 (작은 턱을 내려올 때 쿵쿵거림 방지)")]
    private float minAirTimeForLanding = 0.18f;

    [SerializeField, Tooltip("땅을 떠난 뒤 이 시간(초)이 지나야 점프 소리를 낸다 (경사에서 땅 판정이 깜빡일 때 소리 방지)")]
    private float jumpSoundDelay = 0.06f;

    [SerializeField, Range(0f, 1f), Tooltip("맞는 소리, 쓰러지는 소리, 일어나는 소리 크기")]
    private float healthSoundVolume = 0.8f;

    private ICrewMotionSource motion;
    private ICrewHealthEvents health;
    private float distanceAccumulator;
    private bool wasGrounded = true;
    private float airTime;
    private int stepCounter;
    private bool jumpSoundPlayed;

    private void Awake()
    {
        motion = GetComponentInParent<ICrewMotionSource>();
        health = GetComponentInParent<ICrewHealthEvents>();
        if (motion == null)
        {
            enabled = false;
        }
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

    // 물속에 있는 동안 물 구역(ShallowWaterZone)이 짧게 계속 알려 준다. 들어옴/나감 횟수로 세지 않는 이유는
    // 순간이동·부활 뒤에도 상태가 깨지지 않게 하려는 것이다 (CLAUDE.md 트리거 규칙).
    private float wadingUntilTime;
    private bool wasWading;

    /// <summary>물 구역이 "지금 물속을 걷는 중"이라고 알린다. 이 대원 자신의 소리에만 쓰인다.</summary>
    public void NoteWading(float duration)
    {
        wadingUntilTime = Mathf.Max(wadingUntilTime, Time.time + duration);
    }

    private bool IsWading()
    {
        return Time.time < wadingUntilTime;
    }

    private void Update()
    {
        bool wading = IsWading();
        if (wading != wasWading)
        {
            wasWading = wading;
            AudioDirector.PlaySfx(wading ? SfxNames.WaterEnter : SfxNames.WaterExit, transform.position, jumpLandVolume * 0.8f);
        }
        bool grounded = motion.IsGrounded;
        Vector3 position = transform.position;

        if (grounded)
        {
            if (!wasGrounded)
            {
                if (airTime >= minAirTimeForLanding)
                {
                    AudioDirector.PlaySfx(LandName(), position, jumpLandVolume);
                }
                distanceAccumulator = 0f; // 착지 직후에 발소리가 바로 겹치지 않게
            }
            airTime = 0f;
            jumpSoundPlayed = false;
            WalkStep(position);
        }
        else
        {
            airTime += Time.deltaTime;
            // 땅을 떠난 지 아주 짧은 시간(jumpSoundDelay) 뒤에 한 번만 점프 소리를 낸다.
            // 경사에서 땅 판정이 한 프레임 깜빡일 때 소리가 나지 않게 하려는 것이다.
            if (!jumpSoundPlayed && airTime >= jumpSoundDelay)
            {
                jumpSoundPlayed = true;
                AudioDirector.PlaySfx(SfxNames.Jump, position, jumpLandVolume * 0.7f);
            }
        }
        wasGrounded = grounded;
    }

    private void WalkStep(Vector3 position)
    {
        float speed = motion.HorizontalSpeed;
        if (speed < minWalkSpeed)
        {
            // 멈추면 다음 첫 걸음이 바로 나도록 반 보폭만큼 채워 둔다
            distanceAccumulator = Mathf.Max(distanceAccumulator, walkStride * 0.5f);
            return;
        }
        bool sprinting = speed > (motion.WalkSpeed + motion.SprintSpeed) * 0.5f;
        distanceAccumulator += speed * Time.deltaTime;
        float stride = sprinting ? sprintStride : walkStride;
        if (distanceAccumulator < stride)
        {
            return;
        }
        distanceAccumulator -= stride;
        stepCounter++;
        // 같은 변형이 연달아 나오지 않게 번호를 돌린다 (랜덤보다 반복이 덜 거슬린다)
        AudioDirector.PlaySfxVariant(StepName(), stepCounter % SfxNames.StepVariants, position,
            stepVolume * (sprinting ? sprintVolumeBoost : 1f));
    }

    private string StepName()
    {
        if (IsWading())
        {
            return SfxNames.StepWater;
        }
        switch (AudioDirector.CurrentSurface)
        {
            case AudioDirector.Surface.Stone: return SfxNames.StepStone;
            case AudioDirector.Surface.Wet: return SfxNames.StepWet;
            default: return SfxNames.StepDirt;
        }
    }

    private static string LandName()
    {
        switch (AudioDirector.CurrentSurface)
        {
            case AudioDirector.Surface.Stone: return SfxNames.LandStone;
            case AudioDirector.Surface.Wet: return SfxNames.LandWet;
            default: return SfxNames.LandDirt;
        }
    }

    private void OnDamaged(DamageInfo info)
    {
        AudioDirector.PlaySfx(SfxNames.Hurt, transform.position, healthSoundVolume);
    }

    private void OnDied(DeathCause cause)
    {
        AudioDirector.PlaySfx(SfxNames.Death, transform.position, healthSoundVolume);
    }

    private void OnRespawned()
    {
        AudioDirector.PlaySfx(SfxNames.Respawn, transform.position, healthSoundVolume);
    }
}
