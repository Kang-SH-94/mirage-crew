// =============================================================================
// MonsterView.cs
// 역할: 몬스터 한 마리의 "보이는 몸". 서버 역할이 정한 위치·방향·상태를 받아 부드럽게 따라가고,
//       상태에 맞는 자세(MonsterPose)를 그린다. 판단은 하지 않는다 (CLAUDE.md 7번).
// 붙이는 곳: 몬스터 오브젝트의 루트 (몬스터 만들기 도구 MonsterShapeBuilder가 붙인다).
//            자식 "Visual" 아래에 몸 조각이 있고, 같은 오브젝트에 종류별 자세 스크립트(MonsterPose)가 있다.
//
// 진짜 몬스터: 씬에 미리 놓여 있다. 번호(id) = MonsterDirector 목록의 순서.
// 가짜 몬스터(환각): 꺼진 채 대기하는 "풀"의 몸이다. 서버가 그 사람에게만 "몇 번 몬스터가 여기 있다"를 보내면
//                    MonsterDirector가 같은 종류의 빈 몸을 골라 켠다. 몸 자체에는 진짜·가짜 표시가 없다.
//
// 부드럽게 따라가기: 네트워크로는 1초에 10번 정도만 위치가 온다. 그 사이를 매 프레임 조금씩 따라가서
//                    뚝뚝 끊기지 않게 한다. 서버 PC에서는 매 프레임 정확한 값이 바로 들어온다.
// 성능: 카메라에서 멀면(기본 60m) 자세 계산을 건너뛴다. 안개 너머라 어차피 안 보인다.
// =============================================================================
using UnityEngine;

public class MonsterView : MonoBehaviour
{
    [SerializeField, Tooltip("몬스터 종류. 만들기 도구가 정한다")]
    private MonsterKind kind;

    [SerializeField, Tooltip("몸 조각들의 부모. 사라질 때 이것만 줄이고 끈다")]
    private Transform visual;

    [SerializeField, Tooltip("종류별 자세 스크립트 (같은 오브젝트에 붙어 있다)")]
    private MonsterPose pose;

    [SerializeField, Tooltip("받은 위치를 따라가는 빠르기. 클수록 바로 붙지만 끊겨 보일 수 있다")]
    private float followSharpness = 12f;

    [SerializeField, Tooltip("카메라에서 이보다 멀면 자세 계산을 쉰다 (미터)")]
    private float animateDistance = 60f;

    [SerializeField, Tooltip("사라질 때(굴로 숨기, 신기루 흩어짐) 걸리는 시간 (초). 번쩍이지 않고 천천히 줄어든다")]
    private float vanishSeconds = 0.6f;

    [SerializeField, Tooltip("빛먹이 무리만: 화로 불에 타 사라질 때 튀는 불티 (몸 부모 밖에 있어 몸이 사라져도 남는다). 다른 몬스터는 비워 둔다")]
    private ParticleSystem burnEffect;

    [SerializeField, Tooltip("빛먹이 무리만: 화로 불에 타는 데 걸리는 시간 (초). 이 동안 한 마리씩 달아오르고 오그라들며 사라진다 (몸을 통째로 줄이지 않는다)")]
    private float burnSeconds = 1.6f;

    [SerializeField, Tooltip("자세 계산에 쓰는 빠르기 상한 (m/s). 순간이동한 프레임에 다리가 미친 듯이 도는 것을 막는다")]
    private float maxAnimatedSpeed = 14f;

    [Header("비탈에 맞추기 (여우·산양)")]
    [SerializeField, Tooltip("비탈에서 몸을 눕히는 최대 각도 (도)")]
    private float maxGroundTilt = 40f;

    [SerializeField, Tooltip("카메라에서 이보다 멀면 땅을 재지 않는다 (미터)")]
    private float groundTiltDistance = 30f;

    private float groundPitch;   // 지금 몸을 앞뒤로 눕힌 각도 (도, +면 머리가 아래)
    private float groundHeight;  // 앞뒤 땅 높이 평균에 맞춰 몸을 옮긴 높이 (m)

    private Vector3 targetPosition;
    private float targetYaw;
    private MonsterState state = MonsterState.Idle;
    private float stateStartTime;
    private float vanishTimer;     // 0보다 크면 사라지는 중
    private bool burning;          // 사라지는 이유가 화로 불에 탄 것인지 (그러면 몸을 통째로 줄이지 않고 자세 쪽이 한 마리씩 태운다)
    private bool hidden;
    private Vector3 visualScale = Vector3.one;
    private Vector3 lastPosition;
    private Transform cameraTransform;

    public MonsterKind Kind => kind;
    public MonsterState State => state;

    /// <summary>
    /// 내 화면의 몬스터가 행동(몰려가기·덤비기, MonsterState.Act)을 시작했다. (종류, 위치)
    /// 처음 만난 몬스터의 대처법 안내(FirstTimeHints)가 듣는다. 화면에 보이는 것만 알리므로 숨은 정보가 새지 않는다.
    /// 상태가 바뀔 때만 불려 매 프레임 비용은 없다.
    /// </summary>
    public static event System.Action<MonsterKind, Vector3> LocalActStarted;

    /// <summary>
    /// 내 화면의 빛먹이 무리가 화로 불에 날아들어 타 버렸다 (위치). 안내 글(MonsterNoticeView)이 듣는다.
    /// 화면에 보이는 일만 알리므로 숨은 정보가 새지 않는다. 무리가 사라지는 순간 한 번만 불린다.
    /// </summary>
    public static event System.Action<Vector3> LocalSwarmBurned;

    /// <summary>가짜 풀에서 빌려 쓰는 중이면 그 번호. 진짜 몬스터나 빈 몸이면 -1.</summary>
    public int FakeId { get; set; } = -1;

    private void Awake()
    {
        if (visual != null)
        {
            visualScale = visual.localScale;
        }
        targetPosition = transform.position;
        targetYaw = transform.eulerAngles.y;
        lastPosition = targetPosition;
    }

    private void Start()
    {
        cameraTransform = Camera.main != null ? Camera.main.transform : null; // 한 번만 찾는다
    }

    /// <summary>
    /// 서버가 정한 값을 받는다. snap = true면 따라가지 않고 바로 그 자리로 (처음 나타날 때, 서버 PC 자신).
    /// </summary>
    public void ApplyState(Vector3 position, float yaw, MonsterState newState, bool snap)
    {
        targetPosition = position;
        targetYaw = yaw;
        if (snap || hidden)
        {
            // lastPosition은 여기서 바꾸지 않는다. 서버 PC는 매 프레임 snap으로 들어오는데, 여기서 같이 맞추면
            // Update가 잰 빠르기가 늘 0이 되어 다리가 움직이지 않고 몸만 미끄러졌다 (테스트에서 나온 버그).
            transform.SetPositionAndRotation(position, Quaternion.Euler(0f, yaw, 0f));
        }
        if (newState == state)
        {
            return;
        }
        MonsterState previous = state;
        state = newState;
        stateStartTime = Time.time;
        if (!hidden)
        {
            PlayStateSound(previous, newState, position);
            if (newState == MonsterState.Act)
            {
                LocalActStarted?.Invoke(kind, position); // ?. = 듣는 곳이 없으면 부르지 않는다
            }
        }

        if (newState == MonsterState.Gone)
        {
            vanishTimer = vanishSeconds; // 천천히 줄어들며 사라진다
            burning = false;
            if (!hidden && kind == MonsterKind.LightEaters && FireBrazier.AnyLitNear(position + Vector3.up, BurnCheckRadius))
            {
                burning = true;
                vanishTimer = burnSeconds;
                PlayBurn(position); // 불에 날아들어 탔다 (화로 곁에서 사라졌다). 상태가 바뀔 때 한 번만 찾는다
            }
        }
        else if (hidden || vanishTimer > 0f)
        {
            Show(position, yaw); // 다시 나타났다 (여우가 굴에서 나옴)
        }
    }

    // 상태가 바뀔 때 주변에 들리는 소리. 예고(산양 발 구르기)와 결과(바위에 박힘, 물기)를 귀로도 알 수 있게 한다.
    // 모든 PC에서 같은 상태가 오므로 다 같이 듣는다. 가짜 몬스터 소리는 그 몸이 있는 사람(환각에 걸린 사람)만 듣는다.
    private void PlayStateSound(MonsterState previous, MonsterState next, Vector3 position)
    {
        string sound = null;
        if (next == MonsterState.Stunned || next == MonsterState.Flinch)
        {
            // 산양이 바위에 박힌 경우는 쿵, 돌에 맞은 경우는 딱
            sound = kind == MonsterKind.HornGoat && previous == MonsterState.Act ? SfxNames.GoatRam : SfxNames.StoneHit;
        }
        else if (kind == MonsterKind.HornGoat && next == MonsterState.Alert)
        {
            sound = SfxNames.GoatStomp;
        }
        else if (kind == MonsterKind.WatcherStatue && next == MonsterState.Act)
        {
            sound = SfxNames.StatueGrind;
        }
        else if (kind == MonsterKind.MimicChest && next == MonsterState.Grabbing)
        {
            sound = SfxNames.MimicChomp;
        }
        else if (kind == MonsterKind.SandFox && next == MonsterState.Flee && previous == MonsterState.Act)
        {
            sound = SfxNames.FoxSnatch; // 훔치고 달아난다
        }
        if (sound != null)
        {
            AudioDirector.PlaySfx(sound, position, 0.9f);
        }
    }

    // 화로 불꽃에서 이 거리 안에서 사라졌으면 "불에 탔다"로 본다 (무리는 불꽃 둘레 2m 안에서 탄다)
    private const float BurnCheckRadius = 3f;

    private void PlayBurn(Vector3 position)
    {
        AudioDirector.PlaySfx(SfxNames.SwarmBurn, position, 0.9f);
        LocalSwarmBurned?.Invoke(position);
        FireBrazier.FlareNear(position + Vector3.up, BurnCheckRadius); // 불꽃이 잠깐 부드럽게 커진다
        if (burnEffect != null)
        {
            burnEffect.Play(true); // 불똥 + 재 연기(자식)를 한 번 낸다 (반복 없음)
        }
    }

    private void Show(Vector3 position, float yaw)
    {
        hidden = false;
        vanishTimer = 0f;
        burning = false;
        if (visual != null)
        {
            visual.localScale = visualScale;
            visual.gameObject.SetActive(true);
        }
        transform.SetPositionAndRotation(position, Quaternion.Euler(0f, yaw, 0f));
        lastPosition = position;
    }

    /// <summary>가짜 풀: 빈 몸으로 되돌린다 (꺼 둔다).</summary>
    public void ReturnToPool()
    {
        FakeId = -1;
        state = MonsterState.Idle;
        hidden = false;
        vanishTimer = 0f;
        if (visual != null)
        {
            visual.localScale = visualScale;
            visual.gameObject.SetActive(true);
        }
        gameObject.SetActive(false);
    }

    private void Update()
    {
        float deltaTime = Time.deltaTime;
        if (hidden)
        {
            return;
        }

        if (vanishTimer > 0f)
        {
            vanishTimer -= deltaTime;
            if (visual != null && !burning)
            {
                visual.localScale = visualScale * Mathf.Clamp01(vanishTimer / Mathf.Max(0.01f, vanishSeconds));
            }
            if (vanishTimer <= 0f)
            {
                hidden = true;
                if (visual != null)
                {
                    visual.gameObject.SetActive(false);
                }
                if (FakeId >= 0)
                {
                    ReturnToPool(); // 신기루가 사라졌다: 다음 가짜를 위해 풀로 돌아간다
                }
                return;
            }
        }

        // 받은 자리로 부드럽게. 1 - Exp(-k·dt)는 프레임 수가 달라도 같은 빠르기로 따라가게 하는 공식이다.
        float blend = 1f - Mathf.Exp(-followSharpness * deltaTime);
        Vector3 position = Vector3.Lerp(transform.position, targetPosition, blend);
        float yaw = Mathf.LerpAngle(transform.eulerAngles.y, targetYaw, blend);
        transform.SetPositionAndRotation(position, Quaternion.Euler(0f, yaw, 0f));

        // 이번 프레임에 실제로 움직인 거리로 빠르기를 잰다 (높이 변화는 뺀다).
        // 나타나기·순간이동처럼 한 번에 멀리 뛴 프레임은 걸음이 튀지 않게 상한을 둔다.
        Vector3 moved = position - lastPosition;
        moved.y = 0f;
        float speed = deltaTime > 0f ? Mathf.Min(moved.magnitude / deltaTime, maxAnimatedSpeed) : 0f;
        lastPosition = position;

        if (pose == null)
        {
            return;
        }
        if (cameraTransform != null
            && (cameraTransform.position - position).sqrMagnitude > animateDistance * animateDistance)
        {
            return;
        }
        FollowGroundSlope(position, blend);
        pose.Animate(state, Time.time - stateStartTime, speed, Time.time);
    }

    // 비탈에 선 네 발 몬스터의 몸을 땅에 맞춰 눕힌다. 몸이 늘 수평이면 비탈에서 앞발은 묻히고 뒷발은 뜬다.
    // Raycast 2번이라 가까운 몬스터만 한다. 몸(visual)만 돌리므로 위치·방향 판정에는 영향이 없다.
    private void FollowGroundSlope(Vector3 position, float blend)
    {
        float half = pose.HalfBodyLength;
        if (half <= 0f || visual == null)
        {
            return;
        }
        float targetPitch = 0f;
        float targetHeight = 0f;
        bool isNear = cameraTransform != null
            && (cameraTransform.position - position).sqrMagnitude < groundTiltDistance * groundTiltDistance;
        Vector3 forward = transform.forward * half;
        if (isNear && TryGetGroundHeight(position + forward, out float front) && TryGetGroundHeight(position - forward, out float back))
        {
            targetPitch = Mathf.Clamp(Mathf.Atan2(back - front, half * 2f) * Mathf.Rad2Deg, -maxGroundTilt, maxGroundTilt);
            targetHeight = Mathf.Clamp((front + back) * 0.5f - position.y, -GroundProbeReach, GroundProbeReach);
        }
        groundPitch = Mathf.Lerp(groundPitch, targetPitch, blend);
        groundHeight = Mathf.Lerp(groundHeight, targetHeight, blend);
        visual.localRotation = Quaternion.Euler(groundPitch, 0f, 0f);
        visual.localPosition = Vector3.up * groundHeight;
    }

    private const float GroundProbeReach = 0.5f; // 발밑 위아래로 땅을 찾는 거리 (m). 넘는 턱(0.5m)과 같다

    private static bool TryGetGroundHeight(Vector3 point, out float height)
    {
        bool found = Physics.Raycast(point + Vector3.up * GroundProbeReach, Vector3.down, out RaycastHit hit, GroundProbeReach * 2f,
            Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
        height = found ? hit.point.y : 0f;
        return found;
    }
}
