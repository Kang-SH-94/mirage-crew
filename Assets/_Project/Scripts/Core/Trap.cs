// =============================================================================
// Trap.cs
// 역할: 진짜 함정의 규칙. 플레이어가 밟으면 발동하고, 맞는 순간에 피해·넉백·발 묶기·느려짐을 주고,
//       흙먼지·파편·소리·화면 흔들림을 낸다. 사람이 떠나면 잠시 뒤 다시 장전된다.
// 붙이는 곳: 함정 오브젝트 맨 위(루트). Trigger Collider가 있어야 한다.
//            움직임은 같은 오브젝트의 TrapMotion(가시 발판, 올가미 등 종류별 스크립트)이 맡는다.
//            (Mirage Crew → Build Test Map이 TrapShapeBuilder로 모양과 함께 자동으로 붙인다)
//
// 역할 나누기:
//   - Trap(이 파일) = 진짜 함정만 가진다. 누가 밟았는지, 맞았는지, 피해는 얼마인지 = 나중에 서버가 판단할 부분.
//   - TrapMotion = 눈에 보이는 움직임만. 환각의 가짜 함정(PhantomObject)도 같은 모양을 쓰지만 이 파일은 없다.
//   환각에 걸려 진짜 함정이 눈에서 사라져도(Renderer 꺼짐) 이 스크립트는 그대로라서 밟으면 아프다.
//
// 발동 순서: 밟음 → TrapMotion.Play (가시가 솟거나 통나무가 내려오기 시작) → ImpactDelay초 뒤 "맞는 순간"
//            → 그때 아직 맞는 범위 안에 있으면 피해. (통나무는 빨리 지나가면 피할 수 있다)
//
// "떨어져서 아픈" 함정은 피해를 주는 때가 다르다 (보는 사람이 왜 아픈지 알 수 있게):
//   - 꺼지는 땅: 밟음 → 덮개와 함께 깊은 구덩이로 떨어짐 → 바닥(말뚝)에 "착지하는 순간" 피해.
//   - 올가미:    밟음 → 발목이 낚여 거꾸로 매달림(피해 없음) → 밧줄이 풀려 머리부터 떨어짐 → 착지하는 순간 피해.
//
// "맞는 구역" 함정 (벽 창, 굴러오는 바위, 포자 버섯): TrapMotion.UsesStrikeZone이 true면, 맞는 순간 밟은 사람 대신
//   구역(상자) 안에 있는 사람 모두가 맞는다. 뒤에서 누가 밟으면 앞사람이 다친다 → 실수인지 일부러인지 의심 (심리전).
//
// 함정 찾기 단서 (실력으로 찾는 방법, 사용자 요청 2026-12-13): 덮개가 있는 함정(가시 발판, 구덩이, 이빨 덫, 벽 창 발판)은
//   - 돌을 던져 덮개 위에 떨어뜨리면 속이 빈 듯한 "텅" 소리가 나고 덮개가 살짝 움찔한다 (돌이 가벼워 함정은 터지지 않는다).
//   - 덮개 둘레를 걸을 때 발소리가 아주 조금 다르다 (IsNearArmedCover: 발소리를 내는 CrewAudio가 묻는다).
//   가짜 함정(환각)과 함정이 아닌 땅은 소리가 평범해서, 진짜와 가짜를 가르는 단서도 된다.
//
// 성능: 기다릴 일이 있을 때만 Update를 켠다. 가만히 있는 함정은 Update가 돌지 않는다.
// =============================================================================
using System;
using System.Collections.Generic;
using UnityEngine;

[RequireComponent(typeof(Collider))]
public class Trap : MonoBehaviour
{
    [Header("종류")]
    [SerializeField, Tooltip("함정 종류. 아래 숫자의 기본값은 종류마다 TrapShapeBuilder가 채운다")]
    private TrapKind kind = TrapKind.SpikePlate;

    [Header("피해")]
    [SerializeField, Tooltip("맞았을 때 주는 피해량 (체력 100 기준)")]
    private int damage = 25;

    [SerializeField, Tooltip("옆으로 밀어내는 힘 (초당 미터). 0이면 밀지 않는다")]
    private float knockbackForce = 4f;

    [SerializeField, Tooltip("위로 튀어 오르게 하는 힘 (초당 미터). 0이면 튀지 않는다")]
    private float knockbackUpwardForce = 5f;

    [SerializeField, Tooltip("맞는 순간 함정의 '맞는 지점'에서 이 거리(미터) 안에 있어야 맞는다. 0이면 밟은 사람은 무조건 맞는다")]
    private float hitRadius = 0f;

    [Header("발 묶기 / 느려짐")]
    [SerializeField, Tooltip("맞은 뒤 움직일 수 없는 시간 (초). 올가미, 구덩이 착지")]
    private float immobilizeDuration = 0f;

    [SerializeField, Tooltip("맞은 뒤 느려지는 시간 (초). 독침")]
    private float slowDuration = 0f;

    [SerializeField, Tooltip("느려졌을 때 속도 배율. 0.5면 절반 속도")]
    private float slowMultiplier = 0.6f;

    [Header("떨어짐 (꺼지는 땅, 올가미)")]
    [SerializeField, Tooltip("켜면 '맞는 순간'에 바로 피해를 주지 않고, 떨어져서 땅에 닿는 순간 피해를 준다")]
    private bool damageOnLanding = false;

    [SerializeField, Tooltip("발목을 낚아채 매달아 두는 함정인지 (올가미). 매달리는 위치와 시간은 TrapMotion이 정한다")]
    private bool holdsVictim = false;

    [SerializeField, Tooltip("구덩이 벽의 바위 턱 충돌체 묶음. 함정이 숨어 있을 때는 꺼 둔다 (켜 두면 덮개 위를 걷다 턱에 걸린다)")]
    private GameObject escapeRamp;

    [Header("다시 장전")]
    [SerializeField, Tooltip("켜면 밟은 사람이 떠나고 시간이 지난 뒤 다시 숨은 상태로 돌아간다. 끄면 한 번만 발동한다")]
    private bool rearms = true;

    [SerializeField, Tooltip("발동 후 다시 장전되기까지 최소 시간 (초). 움직임이 다 끝날 만큼은 길어야 한다")]
    private float rearmDelay = 8f;

    [Header("연출 (흙먼지, 파편, 소리, 화면 흔들림)")]
    [SerializeField, Tooltip("맞는 순간 흙먼지 크기. 1이면 사람 한 명 정도")]
    private float dustSize = 0.8f;

    [SerializeField, Tooltip("맞는 순간 흙먼지 덩어리 수")]
    private int dustCount = 8;

    [SerializeField, Tooltip("파편 색 (흙, 나뭇잎, 나무 조각). 채도 낮게")]
    private Color debrisColor = new Color(0.62f, 0.53f, 0.45f, 1f);

    [SerializeField, Tooltip("파편 개수. 0이면 파편 없음")]
    private int debrisCount = 10;

    [SerializeField, Tooltip("화면 흔들림 세기 0~1. 설정에서 흔들림을 끄면 무시된다")]
    private float cameraShakeStrength = 0.3f;

    [SerializeField, Tooltip("발동하는 순간 소리 (딸깍, 줄 끊어짐 등). 비워 두면 소리 없음")]
    private AudioClip triggerSound;

    [SerializeField, Tooltip("맞는 순간 소리 (푹, 쿵 등). 비워 두면 소리 없음")]
    private AudioClip impactSound;

    [SerializeField, Range(0f, 1f), Tooltip("소리 크기")]
    private float soundVolume = 0.8f;

    /// <summary>
    /// 함정이 발동한 순간 (밟은 사람의 위치를 함께 알려 준다). 환각 시스템이 숨겨 둔 함정을 드러내거나,
    /// 나중에 "누가 함정을 밟았다" 알림을 띄울 때 쓴다.
    /// </summary>
    public event Action<Trap, Vector3> Triggered;

    /// <summary>함정 종류.</summary>
    public TrapKind Kind => kind;

    /// <summary>지금 밟으면 발동하는 상태인지.</summary>
    public bool IsArmed => state == TrapState.Armed;

    private enum TrapState
    {
        Armed,             // 숨어서 기다리는 중
        WaitingForImpact,  // 발동했고, 맞는 순간을 기다리는 중
        Holding,           // 올가미에 매달아 둔 중
        WaitingForLanding, // 떨어지는 중. 땅에 닿는 순간을 기다린다
        Striking,          // 맞는 구역이 위험한 동안 (벽 창이 나와 있는 시간). 구역에 들어온 사람이 맞는다
        Sprung,            // 끝남. 다시 장전을 기다리는 중
    }

    private TrapState state = TrapState.Armed;
    private TrapMotion motion;        // 없을 수도 있다 (움직임 없는 함정)
    private Collider triggerCollider;

    // 이번 발동에서 밟은 사람. 맞는 순간까지 기억한다.
    private PlayerHealth victimHealth;
    private PlayerMovement victimMovement;
    private Collider victimCollider;

    private float impactTime;
    private float rearmTime;
    private float landingStartTime;
    private float strikeEndTime;
    private Vector3 strikeImpactPoint;

    // 돌이 덮개 위에 떨어졌을 때 덮개가 움찔하는 연출 (눈에 띄지 않게 아주 작고 짧게: 눈 피로 규칙, 번쩍임 없음)
    private const float TwitchSeconds = 0.3f;
    private const float TwitchDepth = 0.012f;      // 1.2cm 눌렸다 올라온다
    private const float HollowTapMargin = 0.1f;    // 돌이 덮개 가장자리에서 이만큼 벗어나도 덮개 위로 본다
    private Transform visualRoot;                  // 환각이 숨기는 겉모습 묶음 ("Visual")
    private Vector3 visualRestPosition;
    private float twitchEndTime = -1f;

    // 살아 있는 함정 목록. 돌 소리·발소리 단서가 "가까운 덮개"를 찾을 때 쓴다 (매번 Find하지 않고 여기서 돈다, 맵 하나에 수십 개).
    private static readonly List<Trap> AllTraps = new List<Trap>();

    // 돌 단서가 통하는 함정: 흙·돌 덮개 밑이 비어 있는 종류. 줄·바위·버섯은 덮개가 아니라서 제외.
    private bool HasCover => kind == TrapKind.SpikePlate || kind == TrapKind.Pitfall
                             || kind == TrapKind.JawTrap || kind == TrapKind.SpearWall;

    // 떨어지기 시작하고 이 시간 안에는 착지로 치지 않는다 (밟은 순간에는 아직 땅에 서 있으므로).
    private const float MinFallTime = 0.12f;
    // 이 시간 안에 땅에 닿지 않으면 (맵 밖으로 떨어지는 등) 피해 없이 끝낸다.
    private const float MaxFallTime = 4f;
    // Reset은 Inspector에서 컴포넌트를 처음 붙이거나 Reset 메뉴를 누를 때 에디터에서만 불린다.
    // Is Trigger를 깜빡하는 실수를 막으려고 자동으로 켜 준다.
    private void Reset()
    {
        GetComponent<Collider>().isTrigger = true;
    }

    private void Awake()
    {
        triggerCollider = GetComponent<Collider>();
        TryGetComponent(out motion);
        visualRoot = transform.Find("Visual");
        if (visualRoot != null)
        {
            visualRestPosition = visualRoot.localPosition;
        }
        AllTraps.Add(this);
        SetEscapeRampActive(false);
    }

    // 던진 돌 알림을 받을 돌 풀. 함정마다 걸지 않고 맵에 하나만 걸어 둔다 (함정이 수십 개라서).
    private static StoneProjectilePool hookedPool;

    // Awake가 아니라 Start에서 찾는다: 돌 풀이 함정보다 늦게 깨어날 수 있어서, 모든 Awake가 끝난 뒤에 찾아야 한다.
    private void Start()
    {
        // 기다릴 일이 없으면 Update를 끈다. Awake에서 끄면 꺼진 컴포넌트의 Start가 불리지 않아 돌 알림 연결이 빠지므로 여기서 끈다.
        enabled = false;
        if (hookedPool == null)
        {
            hookedPool = FindFirstObjectByType<StoneProjectilePool>(); // 맵 시작 때 한 번 (풀이 없으면 다음 함정이 다시 시도)
            if (hookedPool != null)
            {
                hookedPool.Impacted += OnAnyStoneImpact;
            }
        }
    }

    private void OnDestroy()
    {
        AllTraps.Remove(this);
    }

    // 돌이 어디에든 부딪혔다: 모든 함정에게 알린다. 소리 크기는 부딪힌 빠르기로 (12m/s 이상이면 가장 크게).
    private static void OnAnyStoneImpact(Vector3 position, float speed)
    {
        float loudness = Mathf.Clamp01(speed / 12f);
        for (int i = 0; i < AllTraps.Count; i++)
        {
            AllTraps[i].OnStoneTapped(position, loudness);
        }
    }

    // 던진 돌이 땅에 닿았다: 내 덮개 위이고 아직 숨어 있으면 "텅" 소리와 움찔. 터지지는 않는다 (돌은 가볍다).
    private void OnStoneTapped(Vector3 position, float loudness)
    {
        if (state != TrapState.Armed || !HasCover || triggerCollider == null)
        {
            return;
        }
        Bounds bounds = triggerCollider.bounds;
        if (position.x < bounds.min.x - HollowTapMargin || position.x > bounds.max.x + HollowTapMargin
            || position.z < bounds.min.z - HollowTapMargin || position.z > bounds.max.z + HollowTapMargin
            || position.y < bounds.min.y - 0.3f || position.y > bounds.min.y + 0.8f)
        {
            return;
        }
        AudioDirector.PlaySfx(SfxNames.StoneTapHollow, position, 0.3f + 0.5f * loudness);
        if (visualRoot != null)
        {
            twitchEndTime = Time.time + TwitchSeconds;
            enabled = true; // Update가 움찔을 그린다. 끝나면 스스로 끈다
        }
    }

    /// <summary>
    /// 이 자리 둘레(덮개 가장자리에서 margin미터 안)에 아직 숨어 있는 덮개 함정이 있는지.
    /// 발소리가 살짝 달라지는 단서에 쓴다. 맵에 함정이 수십 개라 한 걸음에 한 번 도는 비용은 무시할 만하다.
    /// </summary>
    public static bool IsNearArmedCover(Vector3 position, float margin)
    {
        for (int i = 0; i < AllTraps.Count; i++)
        {
            Trap trap = AllTraps[i];
            if (trap.state != TrapState.Armed || !trap.HasCover || trap.triggerCollider == null)
            {
                continue;
            }
            Bounds bounds = trap.triggerCollider.bounds;
            if (position.x >= bounds.min.x - margin && position.x <= bounds.max.x + margin
                && position.z >= bounds.min.z - margin && position.z <= bounds.max.z + margin
                && Mathf.Abs(position.y - bounds.min.y) < 1.2f)
            {
                return true;
            }
        }
        return false;
    }

    // 덮개가 눌렸다 올라오는 움찔 (사인 곡선 한 번). 끝나면 제자리로 돌려놓고 Update를 끈다.
    private void UpdateTwitch()
    {
        float left = twitchEndTime - Time.time;
        if (left <= 0f || visualRoot == null)
        {
            if (visualRoot != null)
            {
                visualRoot.localPosition = visualRestPosition;
            }
            twitchEndTime = -1f;
            enabled = false;
            return;
        }
        float t = 1f - left / TwitchSeconds; // 0 → 1
        visualRoot.localPosition = visualRestPosition + Vector3.down * (TwitchDepth * Mathf.Sin(t * Mathf.PI));
    }

    // 무언가가 함정에 "처음 들어온 순간" 한 번만 불린다. (꺼진 컴포넌트에도 유니티가 불러 준다)
    // 매 프레임이 아니므로 TryGetComponent를 써도 괜찮다.
    private void OnTriggerEnter(Collider other)
    {
        if (state != TrapState.Armed)
        {
            return;
        }
        // TryGetComponent: 컴포넌트가 있으면 true와 함께 꺼내 준다. 없을 때 가비지도 안 생긴다.
        if (!other.TryGetComponent(out PlayerHealth health) || health.IsDead)
        {
            return;
        }
        other.TryGetComponent(out victimMovement);
        victimHealth = health;
        victimCollider = other;
        Spring();
    }

    // 발동: 움직임을 시작하고, 맞는 순간을 예약한다.
    private void Spring()
    {
        Vector3 victimPosition = GetVictimFeetPosition();
        state = TrapState.WaitingForImpact;
        // 구덩이가 열렸으니 빠져나올 경사로를 밟을 수 있게 한다.
        SetEscapeRampActive(true);
        if (motion != null)
        {
            motion.Play(victimPosition);
        }
        if (triggerSound != null)
        {
            PlaySound(triggerSound, transform.position);
        }
        else
        {
            PlayDefaultSound(false, transform.position);
        }
        Triggered?.Invoke(this, victimPosition);

        float delay = motion != null ? motion.ImpactDelay : 0f;
        if (delay <= 0f)
        {
            Impact();
            return;
        }
        impactTime = Time.time + delay;
        enabled = true;
    }

    private void Update()
    {
        if (state == TrapState.Armed)
        {
            UpdateTwitch(); // 숨어 있는 동안 Update가 켜졌다면 돌 소리 움찔 때문이다
            return;
        }
        if (state == TrapState.WaitingForImpact)
        {
            if (Time.time >= impactTime)
            {
                Impact();
            }
            return;
        }

        if (state == TrapState.Holding)
        {
            UpdateHolding();
            return;
        }

        if (state == TrapState.WaitingForLanding)
        {
            UpdateWaitingForLanding();
            return;
        }

        if (state == TrapState.Striking)
        {
            // 창이 나와 있는 동안 구역에 새로 들어온 사람도 맞는다 (이미 맞은 사람은 한 번만)
            HitEveryoneInStrikeZone(strikeImpactPoint);
            if (Time.time >= strikeEndTime)
            {
                FinishSprung();
            }
            return;
        }
        if (state == TrapState.Sprung && Time.time >= rearmTime && !IsVictimNearby())
        {
            Rearm();
        }
    }

    // 맞는 순간: 범위 안이면 피해와 효과를 준다. 빗나가도 먼지와 소리는 난다.
    private void Impact()
    {
        Vector3 victimPosition = GetVictimFeetPosition();
        Vector3 impactPoint = motion != null ? motion.GetImpactPoint(victimPosition) : transform.position;

        // 맞는 구역을 쓰는 함정(벽 창, 굴러오는 바위, 포자 버섯): 밟은 사람이 아니라 구역 안 사람 모두가 맞는다.
        if (motion != null && motion.UsesStrikeZone)
        {
            strikeHitCount = 0; // 이번 발동에서 맞은 사람 목록을 비운다
            HitEveryoneInStrikeZone(impactPoint);
            PlayImpactEffects(impactPoint);
            if (motion.StrikeWindow > 0f)
            {
                strikeImpactPoint = impactPoint;
                strikeEndTime = Time.time + motion.StrikeWindow;
                state = TrapState.Striking;
                return; // Update가 계속 돌아야 하므로 enabled는 그대로 둔다
            }
            FinishSprung();
            return;
        }

        // 올가미: 발목을 낚아채 매달기 시작. 이때는 피해가 없다 (떨어질 때 아프다).
        if (holdsVictim && motion != null && victimMovement != null && victimHealth != null && !victimHealth.IsDead)
        {
            victimMovement.BeginHold(victimPosition);
            PlayImpactEffects(impactPoint);
            state = TrapState.Holding;
            enabled = true;
            return;
        }

        // 꺼지는 땅: 몸이 구덩이 바닥에 닿을 때까지 기다린다.
        if (damageOnLanding && victimMovement != null)
        {
            StartWaitingForLanding();
            return;
        }
        if (victimHealth != null && IsInHitRange(victimPosition, impactPoint))
        {
            HitVictim(victimPosition, impactPoint);
        }

        PlayImpactEffects(impactPoint);
        // 다시 장전하지 않는 함정은 더 기다릴 일이 없다 (FinishSprung 안에서 Update를 끈다).
        FinishSprung();
    }

    // 매달아 둔 동안: TrapMotion이 알려 주는 발목 위치로 몸을 옮긴다. 밧줄이 풀리면 떨어지기 시작.
    private void UpdateHolding()
    {
        // 그사이 쓰러지거나 부활해서(순간이동) 매달림이 풀렸으면 그만둔다.
        if (victimHealth == null || victimHealth.IsDead || !victimMovement.IsHeld)
        {
            if (victimMovement != null && victimMovement.IsHeld)
            {
                victimMovement.EndHold();
            }
            FinishSprung();
            return;
        }

        if (motion.TryGetHoldAnkle(out Vector3 anklePosition, out float upsideDown))
        {
            victimMovement.SetHoldAnkle(anklePosition, upsideDown);
            return;
        }

        // 밧줄이 풀렸다 → 거꾸로 떨어진다.
        victimMovement.EndHold();
        StartWaitingForLanding();
    }

    private void StartWaitingForLanding()
    {
        state = TrapState.WaitingForLanding;
        landingStartTime = Time.time;
        enabled = true;
    }

    // 떨어지는 동안: 땅에 닿는 순간 피해. (구덩이는 바닥 말뚝, 올가미는 머리부터 쿵)
    private void UpdateWaitingForLanding()
    {
        float fallTime = Time.time - landingStartTime;
        if (victimHealth == null || victimHealth.IsDead || fallTime > MaxFallTime)
        {
            FinishSprung();
            return;
        }
        if (fallTime < MinFallTime || !victimMovement.IsGrounded)
        {
            return;
        }

        // 떨어진 자리가 곧 맞은 자리. 흙먼지도 거기서 피어오른다.
        Vector3 landingPoint = GetVictimFeetPosition();
        Vector3 rangeCenter = motion != null ? motion.GetImpactPoint(landingPoint) : transform.position;
        if (IsInHitRange(landingPoint, rangeCenter))
        {
            HitVictim(landingPoint, landingPoint);
        }
        PlayImpactEffects(landingPoint);
        FinishSprung();
    }

    private void FinishSprung()
    {
        state = TrapState.Sprung;
        rearmTime = Time.time + rearmDelay;
        enabled = rearms;
    }

    private void SetEscapeRampActive(bool isActive)
    {
        if (escapeRamp != null)
        {
            escapeRamp.SetActive(isActive);
        }
    }
    // 밟은 사람의 발 위치. 플레이어 오브젝트의 기준점은 몸 한가운데라서, 충돌체의 가장 아래(발바닥)를 쓴다.
    // (올가미가 발목을 감고, 독침이 가슴 높이를 겨누려면 발 위치가 정확해야 한다)
    private Vector3 GetVictimFeetPosition()
    {
        if (victimCollider == null)
        {
            return transform.position;
        }
        Bounds bounds = victimCollider.bounds;
        return new Vector3(bounds.center.x, bounds.min.y, bounds.center.z);
    }

    private bool IsInHitRange(Vector3 victimPosition, Vector3 impactPoint)
    {
        if (hitRadius <= 0f)
        {
            return true;
        }
        // 수평 거리만 본다 (키 큰 사람, 점프 중인 사람도 공평하게).
        Vector3 offset = victimPosition - impactPoint;
        offset.y = 0f;
        return offset.sqrMagnitude <= hitRadius * hitRadius;
    }

    private void HitVictim(Vector3 victimPosition, Vector3 impactPoint)
    {
        HitPlayer(victimHealth, victimMovement, victimPosition, impactPoint);
    }

    // 맞는 구역 검사에 쓰는 칸. 미리 만들어 두고 돌려 쓴다 (발동할 때마다 새 배열을 만들지 않게).
    private static readonly Collider[] ZoneHits = new Collider[16];
    // 이번 발동에서 이미 맞은 사람. 구역이 한동안 위험한 함정(벽 창)에서 같은 사람이 매 프레임 맞지 않게 한다.
    private readonly PlayerHealth[] strikeHitList = new PlayerHealth[8];
    private int strikeHitCount;

    // 구역(상자) 안의 살아 있는 플레이어 모두에게 피해. 한 사람이 충돌체를 여러 개 가져도, 한 번 발동에 한 번만 맞는다.
    // 나중에 멀티플레이에서는 이 판단을 서버(방장 PC)만 한다 (Trap = 서버가 판단할 부분).
    private void HitEveryoneInStrikeZone(Vector3 impactPoint)
    {
        motion.GetStrikeZone(out Vector3 center, out Vector3 halfExtents, out Quaternion rotation);
        int count = Physics.OverlapBoxNonAlloc(center, halfExtents, ZoneHits, rotation,
            Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
        for (int i = 0; i < count; i++)
        {
            if (!ZoneHits[i].TryGetComponent(out PlayerHealth health) || health.IsDead
                || System.Array.IndexOf(strikeHitList, health, 0, strikeHitCount) >= 0
                || strikeHitCount >= strikeHitList.Length)
            {
                continue;
            }
            strikeHitList[strikeHitCount++] = health;
            ZoneHits[i].TryGetComponent(out PlayerMovement movement);
            Bounds bounds = ZoneHits[i].bounds;
            HitPlayer(health, movement, new Vector3(bounds.center.x, bounds.min.y, bounds.center.z), impactPoint);
        }
        // 다음 검사 때 지난 충돌체가 남아 있지 않게 비운다 (참조를 쥐고 있지 않게)
        System.Array.Clear(ZoneHits, 0, count);
    }

    // 매개변수 이름이 필드(victimHealth 등)와 같으면 이 함수 안에서는 매개변수가 우선한다. 구역 함정은 여러 명을 차례로 넘긴다.
    private void HitPlayer(PlayerHealth health, PlayerMovement victimMovement, Vector3 victimPosition, Vector3 impactPoint)
    {
        // 무적 시간이거나 이미 쓰러졌으면 피해가 안 들어가고, 그러면 넉백·발 묶기도 하지 않는다.
        // 맞은 위치(impactPoint)를 넘겨서 몸이 맞은 쪽으로 젖혀지게 한다.
        if (!health.TakeDamage(damage, impactPoint, HitStyleUtility.FromTrapKind(kind)))
        {
            return;
        }
        if (victimMovement == null)
        {
            return;
        }

        if (knockbackForce > 0f || knockbackUpwardForce > 0f)
        {
            Vector3 direction = motion != null
                ? motion.GetKnockbackDirection(victimPosition)
                : GetAwayDirection(victimPosition);
            victimMovement.ApplyKnockback(direction * knockbackForce + Vector3.up * knockbackUpwardForce);
        }
        if (immobilizeDuration > 0f)
        {
            victimMovement.Immobilize(immobilizeDuration);
        }
        if (slowDuration > 0f)
        {
            victimMovement.ApplySlow(slowMultiplier, slowDuration);
        }
    }

    private Vector3 GetAwayDirection(Vector3 victimPosition)
    {
        Vector3 direction = victimPosition - transform.position;
        direction.y = 0f;
        return direction.sqrMagnitude > 0.0001f ? direction.normalized : -transform.forward;
    }

    private void PlayImpactEffects(Vector3 impactPoint)
    {
        TrapImpactEffects effects = TrapImpactEffects.Instance;
        if (effects != null)
        {
            effects.PlayDust(impactPoint, dustSize, dustCount);
            if (debrisCount > 0)
            {
                effects.PlayDebris(impactPoint, debrisColor, debrisCount);
            }
        }
        if (impactSound != null)
        {
            PlaySound(impactSound, impactPoint);
        }
        else
        {
            PlayDefaultSound(true, impactPoint);
        }
        CameraShake.Shake(impactPoint, cameraShakeStrength);
    }

    private void PlaySound(AudioClip clip, Vector3 position)
    {
        if (clip != null && TrapImpactEffects.Instance != null)
        {
            TrapImpactEffects.Instance.PlaySound(clip, position, soundVolume);
        }
    }

    // Inspector에 소리를 따로 넣지 않았을 때 쓰는 기본 소리 (Resources/Audio/Sfx).
    // 발동 소리는 종류마다 다르고, 맞는 소리는 모두 "쿵" 하나를 쓴다.
    private void PlayDefaultSound(bool isImpact, Vector3 position)
    {
        string name;
        if (isImpact)
        {
            name = SfxNames.TrapHit;
        }
        else
        {
            switch (kind)
            {
                case TrapKind.SpikePlate: name = SfxNames.TrapSpike; break;
                case TrapKind.Snare: name = SfxNames.TrapSnare; break;
                case TrapKind.SwingingLog: name = SfxNames.TrapLog; break;
                case TrapKind.DartRock: name = SfxNames.TrapDart; break;
                case TrapKind.JawTrap: name = SfxNames.TrapJaw; break;
                case TrapKind.RollingBoulder: name = SfxNames.TrapBoulder; break;
                case TrapKind.SporePuff: name = SfxNames.TrapSpore; break;
                case TrapKind.SpearWall: name = SfxNames.TrapSpear; break;
                default: name = SfxNames.TrapPitfall; break;
            }
        }
        AudioDirector.PlaySfx(name, position, soundVolume);
    }

    // 밟은 사람이 아직 함정 근처에 있으면 다시 장전하지 않는다 (발밑에서 덮개가 다시 생기는 일을 막는다).
    // OnTriggerExit을 쓰지 않는 이유: 부활할 때처럼 순간이동하면 Exit이 안 불릴 수 있다.
    private bool IsVictimNearby()
    {
        if (victimHealth == null || !victimHealth.isActiveAndEnabled)
        {
            return false;
        }
        Bounds bounds = triggerCollider.bounds;
        // 함정 범위 + 사람 몸 반지름 + 여유 0.3m 밖으로 나가야 "떠났다"로 본다.
        float victimRadius = victimCollider != null ? victimCollider.bounds.extents.x : 0.5f;
        float clearRadius = Mathf.Max(bounds.extents.x, bounds.extents.z) + victimRadius + 0.3f;
        Vector3 offset = victimHealth.transform.position - bounds.center;
        offset.y = 0f;
        return offset.sqrMagnitude < clearRadius * clearRadius;
    }

    /// <summary>
    /// 판을 처음부터 다시 시작할 때 모든 함정을 숨어 있는 처음 모습으로 되돌린다.
    /// 다시 장전하지 않는 함정(꺼진 땅, 닫힌 덫, 굴러간 바위, 올가미)도 포함한다: 그런 함정은 한 판 안에서만 "한 번 쓰면 끝"이다.
    /// 왜 정적 함수인가: 함정이 맵에 수십 개라 RunDirector가 하나씩 찾지 않고 이미 가진 목록(AllTraps)을 한 번 돈다.
    /// </summary>
    public static void ResetAllForNewRun()
    {
        for (int i = 0; i < AllTraps.Count; i++)
        {
            AllTraps[i].ForceRearm();
        }
    }

    private void ForceRearm()
    {
        twitchEndTime = -1f;
        if (visualRoot != null)
        {
            visualRoot.localPosition = visualRestPosition; // 움찔하던 중이었으면 제자리로
        }
        Rearm();
    }

    private void Rearm()
    {
        if (motion != null)
        {
            motion.ResetToArmed();
        }
        victimHealth = null;
        victimMovement = null;
        victimCollider = null;
        SetEscapeRampActive(false);
        state = TrapState.Armed;
        enabled = false;
    }

    /// <summary>
    /// 종류에 맞는 기본 숫자를 채운다. 맵 만들기 도구(에디터)가 함정을 만들 때 부른다.
    /// 여기 숫자는 처음값일 뿐이고, 만든 뒤에는 Inspector에서 함정마다 바꿀 수 있다.
    /// </summary>
    public void ApplyDefaults(TrapKind trapKind)
    {
        kind = trapKind;
        // 공통 기본값
        knockbackForce = 0f;
        knockbackUpwardForce = 0f;
        hitRadius = 0f;
        immobilizeDuration = 0f;
        slowDuration = 0f;
        damageOnLanding = false;
        holdsVictim = false;
        rearms = true;   // 기본은 다시 장전 (가시 발판, 독침, 흔들 통나무: 장치가 제자리로 돌아가는 함정)
        rearmDelay = 8f;
        debrisCount = 10;

        switch (trapKind)
        {
            case TrapKind.SpikePlate:
                // 가장 흔한 함정. 아프고 위로 튕겨 "밟았다"가 확실히 느껴지게.
                damage = 30;
                knockbackForce = 3f;
                knockbackUpwardForce = 6f;
                dustSize = 0.8f;
                dustCount = 8;
                debrisColor = new Color(0.62f, 0.55f, 0.43f, 1f); // 마른 흙과 낙엽
                cameraShakeStrength = 0.35f;
                break;

            case TrapKind.Snare:
                // 발목이 낚여 거꾸로 매달렸다가(약 2초, 동료와 거리가 벌어지는 게 진짜 벌) 머리부터 떨어진다.
                // 피해는 떨어져 땅에 닿을 때만 조금. 매달리는 순간은 아프지 않다.
                damage = 8;
                holdsVictim = true;
                damageOnLanding = true;
                rearms = false; // 한 번 튕긴 가지는 선 채로, 풀린 고리는 매달린 채로 남는다 (다시 휘어 숨지 않는다)
                immobilizeDuration = 0.5f; // 떨어진 뒤 정신 차리는 시간
                rearmDelay = 6f;
                dustSize = 0.5f;
                dustCount = 4;
                debrisColor = new Color(0.58f, 0.66f, 0.50f, 1f); // 풀잎
                debrisCount = 6;
                cameraShakeStrength = 0.15f;
                break;

            case TrapKind.SwingingLog:
                // 가장 센 한 방. 대신 줄을 건드리고 바로 지나가면 피할 수 있다 (hitRadius).
                damage = 35;
                knockbackForce = 11f;
                knockbackUpwardForce = 4.5f;
                hitRadius = 2.4f; // 걸어서 지나가면 맞고, 줄을 건드리자마자 달려 나가면 피한다
                rearmDelay = 9f;
                dustSize = 1.1f;
                dustCount = 10;
                debrisColor = new Color(0.69f, 0.60f, 0.49f, 1f); // 나무 껍질 조각
                cameraShakeStrength = 0.6f;
                break;

            case TrapKind.DartRock:
                // 아프진 않지만 한동안 느려진다.
                damage = 10;
                knockbackForce = 1.5f;
                slowDuration = 3f;
                slowMultiplier = 0.55f;
                dustSize = 0.4f;
                dustCount = 3;
                debrisCount = 0;
                cameraShakeStrength = 0.1f;
                break;

            case TrapKind.Pitfall:
                // 2.4m 깊이 구덩이 바닥의 뾰족한 말뚝에 떨어지는 충격 + 잠깐 못 움직임.
                // 벽이 가팔라 한 번에 못 나오고, 한쪽 벽의 바위 턱을 한 칸씩 뛰어올라야 한다 (시간 손해).
                // 한 번 꺼진 땅은 그대로 구멍으로 남는다 (지형이 크게 바뀌는 함정은 되돌리지 않는다).
                damage = 20;
                damageOnLanding = true;
                rearms = false;
                immobilizeDuration = 0.8f;
                hitRadius = 2.2f; // 구덩이 안에 떨어졌으면 맞는다 (가운데 기준 수평 거리)
                dustSize = 1f;
                dustCount = 10;
                debrisColor = new Color(0.60f, 0.52f, 0.42f, 1f); // 무너진 흙과 가지
                debrisCount = 14;
                cameraShakeStrength = 0.4f;
                break;

            case TrapKind.JawTrap:
                // 아픔은 작고, 오래 묶인다. 동료가 기다려 줄지 떠날지가 갈리는 함정 (심리전).
                // 닫힌 덫은 그대로 남는다 (누가 여기서 물렸다는 흔적).
                damage = 12;
                immobilizeDuration = 3.5f;
                rearms = false;
                dustSize = 0.4f;
                dustCount = 4;
                debrisColor = new Color(0.55f, 0.47f, 0.38f, 1f); // 낙엽
                debrisCount = 8;
                cameraShakeStrength = 0.2f;
                break;

            case TrapKind.RollingBoulder:
                // 크게 밀려나고 꽤 아프다. 대신 "우지끈" 소리 뒤 약 1초가 있어 멈추거나 물러서면 피한다.
                // 굴러간 바위는 그 자리에 남는다.
                damage = 30;
                knockbackForce = 9f;
                knockbackUpwardForce = 3.5f;
                rearms = false;
                dustSize = 1.1f;
                dustCount = 10;
                debrisColor = new Color(0.63f, 0.52f, 0.43f, 1f); // 흙과 돌가루
                debrisCount = 12;
                cameraShakeStrength = 0.5f;
                break;

            case TrapKind.SporePuff:
                // 기침 조금(피해 4) + 오래 느려짐. 피해가 0이면 느려짐도 안 걸리므로(TakeDamage 규칙) 아주 조금 준다.
                // 버섯은 한참 뒤 다시 부푼다 (자라는 것이라 되돌아오는 함정).
                damage = 4;
                slowDuration = 5f;
                slowMultiplier = 0.55f;
                rearmDelay = 15f; // 쪼그라든 채 9초 + 다시 부푸는 4초보다 길게
                dustSize = 0.6f;
                dustCount = 4;
                debrisColor = new Color(0.72f, 0.68f, 0.74f, 1f); // 연보라 잿빛 포자
                debrisCount = 6;
                cameraShakeStrength = 0f; // 연기일 뿐이라 흔들지 않는다
                break;

            case TrapKind.SpearWall:
                // 벽 앞에 있던 사람이 길 쪽으로 밀려난다. 장치라서 다시 장전된다.
                damage = 22;
                knockbackForce = 5f;
                knockbackUpwardForce = 1.5f;
                rearmDelay = 6f;
                dustSize = 0.6f;
                dustCount = 5;
                debrisColor = new Color(0.60f, 0.56f, 0.50f, 1f); // 돌가루
                debrisCount = 6;
                cameraShakeStrength = 0.3f;
                break;
        }
    }
}
