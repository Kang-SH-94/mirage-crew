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
// 성능: 기다릴 일이 있을 때만 Update를 켠다. 가만히 있는 함정은 Update가 돌지 않는다.
// =============================================================================
using System;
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

        // 기다릴 일이 없으면 Update를 끈다.
        enabled = false;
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

        if (motion != null)
        {
            motion.Play(victimPosition);
        }
        PlaySound(triggerSound, transform.position);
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
        if (state == TrapState.WaitingForImpact)
        {
            if (Time.time >= impactTime)
            {
                Impact();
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

        if (victimHealth != null && IsInHitRange(victimPosition, impactPoint))
        {
            HitVictim(victimPosition, impactPoint);
        }

        PlayImpactEffects(impactPoint);

        state = TrapState.Sprung;
        rearmTime = Time.time + rearmDelay;
        // 다시 장전하지 않는 함정은 더 기다릴 일이 없다.
        enabled = rearms;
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
        // 무적 시간이거나 이미 쓰러졌으면 피해가 안 들어가고, 그러면 넉백·발 묶기도 하지 않는다.
        // 맞은 위치(impactPoint)를 넘겨서 몸이 맞은 쪽으로 젖혀지게 한다.
        if (!victimHealth.TakeDamage(damage, impactPoint))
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
        PlaySound(impactSound, impactPoint);
        CameraShake.Shake(impactPoint, cameraShakeStrength);
    }

    private void PlaySound(AudioClip clip, Vector3 position)
    {
        if (clip != null && TrapImpactEffects.Instance != null)
        {
            TrapImpactEffects.Instance.PlaySound(clip, position, soundVolume);
        }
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

    private void Rearm()
    {
        if (motion != null)
        {
            motion.ResetToArmed();
        }
        victimHealth = null;
        victimMovement = null;
        victimCollider = null;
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
                // 피해는 작고, 발이 묶여서 뒤따르는 사람과 거리가 벌어지는 게 벌.
                damage = 10;
                immobilizeDuration = 1.6f;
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
                // 떨어지는 충격 + 잠깐 못 움직임. 구덩이에서 점프로 기어 나와야 한다.
                damage = 20;
                immobilizeDuration = 0.6f;
                hitRadius = 1.15f; // 구덩이 가장자리를 스치기만 하고 안 빠졌으면 안 맞는다
                dustSize = 1f;
                dustCount = 10;
                debrisColor = new Color(0.60f, 0.52f, 0.42f, 1f); // 무너진 흙과 가지
                debrisCount = 14;
                cameraShakeStrength = 0.4f;
                break;
        }
    }
}
