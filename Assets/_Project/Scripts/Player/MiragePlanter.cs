// =============================================================================
// MiragePlanter.cs
// 역할: 내가 신기루일 때만 쓰는 방해 행동 "가짜 함정 심기"의 손 동작과 입력.
//       B 키를 누르고 있으면 앞쪽 땅(손 닿는 거리)에 두 손을 짚고 무언가를 묻는다. 1.6초 버티면 끝.
//       끝나면 서버 역할(MirageSabotageAuthority)에 "여기"를 알리고, 판정은 서버가 한다.
// 붙이는 곳: 플레이어 오브젝트 (PlayerInteractor, PlayerHealth와 같이). 신기루 역할 만들기 도구가 붙인다.
//
// 심리전: 심는 자세(두 손으로 땅 짚기)는 남의 화면에도 그대로 보인다(ActionPoseNetworkChannel).
//   몰래 하려면 사람들 눈을 피해야 하고, 들키면 "방금 거기서 뭐 했어?" 하는 의심을 받는다 (CLAUDE.md 0번).
//   움직이지 못하고 버텨야 해서 맞거나 키를 떼면 취소된다.
// 신기루가 아니면 아무것도 하지 않는다 (키를 눌러도 반응이 없어서 남이 보고 알아챌 수 없다).
// 성능: 평소에는 bool 하나와 키 하나만 본다. 레이캐스트는 키를 누른 순간 한 번.
// =============================================================================
using UnityEngine;
using UnityEngine.InputSystem;

public class MiragePlanter : MonoBehaviour
{
    [SerializeField, Min(0.2f), Tooltip("심는 데 버티는 시간 (초). 길수록 들킬 위험이 크다")]
    private float holdSeconds = 1.6f;

    [SerializeField, Min(1f), Tooltip("심을 땅을 찾는 거리 (미터). 손 닿는 곳만")]
    private float aimDistance = 3.5f;

    [SerializeField, Range(0f, 60f), Tooltip("이보다 가파른 곳(도)에는 심지 않는다 (함정 판이 벽에 붙지 않게)")]
    private float maxSlopeDegrees = 32f;

    [Header("연결 (신기루 역할 만들기 도구가 채운다)")]
    [SerializeField, Tooltip("내 손 동작과 이동 잠금")]
    private PlayerInteractor interactor;

    [SerializeField, Tooltip("쓰러졌는지, 맞았는지")]
    private PlayerHealth health;

    [SerializeField, Tooltip("내가 신기루인지 묻는다")]
    private MirageRoleAuthority roles;

    [SerializeField, Tooltip("심기 요청을 보낼 곳")]
    private MirageSabotageAuthority sabotage;

    private bool planting;
    private float plantTime;
    private Vector3 plantPoint;
    private float plantYaw;
    private Transform poseTarget; // 손이 닿을 보이지 않는 점 (시작할 때 한 번 만든다)

    private void Awake()
    {
        poseTarget = new GameObject("MiragePlantPoint").transform;
        poseTarget.SetParent(transform.parent, false); // 내 몸을 따라 돌지 않게 몸 밖에 둔다
    }

    private void OnEnable()
    {
        if (health != null)
        {
            health.Damaged += HandleDamaged;
        }
    }

    private void OnDisable()
    {
        if (health != null)
        {
            health.Damaged -= HandleDamaged;
        }
        Cancel();
    }

    private void Update()
    {
        if (roles == null || !roles.IsLocalMirage || GameplayInputGate.IsMenuOpen)
        {
            if (planting)
            {
                Cancel();
            }
            return;
        }
        Keyboard keyboard = Keyboard.current;
        if (keyboard == null)
        {
            return;
        }
        if (!planting)
        {
            if (keyboard.bKey.wasPressedThisFrame)
            {
                TryBegin();
            }
            return;
        }
        if (!keyboard.bKey.isPressed || (health != null && health.IsDead))
        {
            Cancel();
            return;
        }
        plantTime += Time.deltaTime;
        if (plantTime >= holdSeconds)
        {
            Finish();
        }
    }

    private void TryBegin()
    {
        // 다른 일을 하는 중이면(상자, 유물, 손에 든 보물) 심지 않는다
        if (interactor == null || interactor.Active != null || interactor.CarriedRelic != null
            || (interactor.HeldLoot != null && interactor.HeldLoot.IsHolding) || (health != null && health.IsDead))
        {
            return;
        }
        // 추방된 신기루는 심을 수 없다 (방장도 한 번 더 막는다). 손을 짚기 전에 이유를 알려 준다.
        if (ExileVoteAuthority.IsLocalPlayerExiled)
        {
            if (PlayerInventory.Local != null)
            {
                PlayerInventory.Local.ShowNotice("mirage.plant.exiled");
            }
            return;
        }
        Camera view = Camera.main; // 누른 순간 한 번만 찾는다
        if (view == null)
        {
            return;
        }
        Ray ray = new Ray(view.transform.position, view.transform.forward);
        if (!Physics.Raycast(ray, out RaycastHit hit, aimDistance, ~0, QueryTriggerInteraction.Ignore)
            || Vector3.Angle(hit.normal, Vector3.up) > maxSlopeDegrees)
        {
            if (PlayerInventory.Local != null)
            {
                PlayerInventory.Local.ShowNotice("mirage.plant.aim");
            }
            return;
        }
        plantPoint = hit.point;
        Vector3 flat = hit.point - transform.position;
        flat.y = 0f;
        plantYaw = flat.sqrMagnitude > 0.0001f ? Quaternion.LookRotation(flat).eulerAngles.y : transform.eulerAngles.y;
        poseTarget.SetPositionAndRotation(plantPoint, Quaternion.Euler(0f, plantYaw, 0f));

        planting = true;
        plantTime = 0f;
        interactor.Movement.SetActionLocked(true);
        if (interactor.Pose != null)
        {
            // 두 손으로 땅을 짚는 자세. 줍기(한 손)와 실루엣이 달라 뒤에서 봐도 "무언가 하고 있다"가 보인다
            interactor.Pose.SetPose(ActionPoseKind.TwoHandGrip, poseTarget);
        }
    }

    private void Finish()
    {
        EndPose();
        if (sabotage != null)
        {
            sabotage.RequestPlant(plantPoint, plantYaw);
        }
    }

    private void Cancel()
    {
        if (planting)
        {
            EndPose();
        }
    }

    private void EndPose()
    {
        planting = false;
        if (interactor != null)
        {
            interactor.Movement.SetActionLocked(false);
            if (interactor.Pose != null)
            {
                interactor.Pose.ClearPose();
            }
        }
    }

    private void HandleDamaged(DamageInfo info)
    {
        Cancel(); // 맞으면 손을 뗀다
    }
}
