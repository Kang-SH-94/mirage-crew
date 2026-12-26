// =============================================================================
// CrewGhostForm.cs
// 역할: 쓰러진 뒤 "몸은 그 자리에 남고, 유령이 빠져나오는" 모습을 만든다.
//         1) 쓰러지는 동작(CharacterDeathMotion)이 끝날 즈음, 몸(Visual)을 대원에게서 떼어 땅에 그대로 남긴다.
//         2) 대원 오브젝트(움직이는 쪽)는 이제 유령이다. 반투명 유령 모양(ghostVisual)이 있으면 보여 주고 둥실 흔든다.
//         3) 다시 살아나면(Respawned) 유령 모양을 숨기고 몸을 원래 자리(대원 아래)로 되돌린다.
// 붙이는 곳: 대원 오브젝트의 맨 위 (내 플레이어: PlayerHealth와 같은 곳, 남의 대원: NetworkCrewAvatar와 같은 곳).
//            body에 "Visual"을 연결한다. 남의 대원은 ghostVisual과 blockingCollider도 연결한다 (빌더가 채운다).
//
// 내 플레이어와 남의 대원이 다른 점:
//   - 내 플레이어: 1인칭이라 내 유령 모양은 보여 주지 않는다 (카메라를 가린다). 대신 남겨진 내 몸은 머리·가면까지
//     다 보이게 되돌린다 (1인칭에서 숨겨 두었던 조각, FirstPersonBodyHider).
//   - 남의 대원: 반투명 유령 모양이 은은하게 보인다. 유령은 살아 있는 사람을 막지 않도록 몸 충돌을 끈다.
//
// 멀티플레이: 이 스크립트는 판정을 하지 않는다. "쓰러졌다/살아났다" 소식(ICrewHealthEvents)만 듣고 모습을 바꾼다.
//   그래서 남의 PC에서도 같은 시간 뒤에 같은 모습이 된다. 유령의 위치는 원래 대원 위치 동기화가 그대로 맡는다.
// =============================================================================
using UnityEngine;

public class CrewGhostForm : MonoBehaviour
{
    [Header("연결 (빌더가 채운다)")]
    [SerializeField, Tooltip("쓰러지면 땅에 남길 몸 (대원 아래 Visual)")]
    private Transform body;

    [SerializeField, Tooltip("유령일 때 보여 줄 반투명 모양. 내 플레이어(1인칭)는 비워 둔다")]
    private GameObject ghostVisual;

    [SerializeField, Tooltip("유령일 때 끌 몸 충돌 (남의 대원의 충돌 캡슐). 유령이 살아 있는 사람 길을 막지 않게. 없으면 비워 둔다")]
    private Collider blockingCollider;

    [Header("시간")]
    [SerializeField, Tooltip("쓰러진 뒤 유령이 빠져나오기까지 걸리는 시간 (초). 쓰러지는 동작(약 1.2초)이 끝난 뒤가 자연스럽다. PlayerHealth의 같은 값과 맞춘다")]
    private float leaveBodyDelay = 1.6f;

    [SerializeField, Range(0.2f, 1f), Tooltip("유령 모양 크기 배율. 1이면 산 대원과 같은 크기, 작을수록 작은 도깨비불처럼 보인다")]
    private float ghostScale = 0.5f;

    [Header("유령 움직임 (은은하게)")]
    [SerializeField, Tooltip("유령이 위아래로 둥실거리는 높이 (미터)")]
    private float bobHeight = 0.08f;

    [SerializeField, Tooltip("둥실거리는 빠르기 (초당 횟수). 느리게 해야 눈이 편하다")]
    private float bobSpeed = 0.6f;

    private ICrewHealthEvents healthEvents;
    private FirstPersonBodyHider bodyHider;  // 내 플레이어에만 있다
    private Transform bodyParent;
    private Vector3 ghostVisualBasePosition;

    private CrewAppearance bodyAppearance;   // 남의 대원에만 있다 (가면 모양 번호)
    private CrewAppearance ghostAppearance;  // 유령 모양에도 같은 가면을 씌운다

    private bool isDowned;
    private bool hasLeftBody;
    private bool colliderWasEnabled;
    private float leaveBodyAtTime;
    private float ghostTime;

    /// <summary>몸을 떠나 유령 모습이 되었는지.</summary>
    public bool HasLeftBody => hasLeftBody;

    private void Awake()
    {
        // 시작할 때 한 번만 찾는다.
        healthEvents = GetComponent<ICrewHealthEvents>();
        if (body == null)
        {
            Transform visual = transform.Find("Visual");
            body = visual;
        }
        if (healthEvents == null || body == null)
        {
            Debug.LogWarning("[CrewGhostForm] 체력 소식이나 몸(Visual)을 찾지 못했습니다. 맵을 다시 만들어 보세요.");
            enabled = false;
            return;
        }
        bodyParent = body.parent;
        body.TryGetComponent(out bodyHider);
        body.TryGetComponent(out bodyAppearance);
        if (ghostVisual != null)
        {
            ghostVisual.TryGetComponent(out ghostAppearance);
            ghostVisualBasePosition = ghostVisual.transform.localPosition;
            ghostVisual.SetActive(false);
        }
    }

    private void OnEnable()
    {
        if (healthEvents != null)
        {
            healthEvents.Died += OnDied;
            healthEvents.Respawned += OnRespawned;
        }
    }

    private void OnDisable()
    {
        if (healthEvents != null)
        {
            healthEvents.Died -= OnDied;
            healthEvents.Respawned -= OnRespawned;
        }
    }

    private void OnDied(DeathCause cause)
    {
        // 몸이 처음부터 꺼져 있으면(내 PC에 생긴 "내 대원" 복사본: 진짜 내 캐릭터가 따로 보인다) 아무것도 하지 않는다.
        // 여기서 유령 모양을 켜면 내 카메라 앞에 내 유령이 겹쳐 보인다.
        if (!body.gameObject.activeInHierarchy && !hasLeftBody)
        {
            return;
        }
        isDowned = true;
        // 떨어져 죽었으면 몸은 맵 밖이라 바로 유령이 된다 (기다릴 동작이 없다).
        leaveBodyAtTime = Time.time + (cause == DeathCause.Fall ? 0f : leaveBodyDelay);
        if (cause == DeathCause.Fall)
        {
            // 맵 밖으로 떨어진 몸은 보여 줄 수 없으니 숨긴다.
            body.gameObject.SetActive(false);
        }
    }

    private void OnRespawned()
    {
        if (!isDowned)
        {
            return; // 쓰러진 적이 없거나, 위에서 건너뛴 "내 대원" 복사본
        }
        isDowned = false;
        bool leftBody = hasLeftBody;
        hasLeftBody = false;

        // 몸을 대원 아래로 되돌린다. false = "지금 놓인 월드 위치를 지키지 말고, 대원 기준 위치 값을 그대로 쓴다".
        // 기준 위치(발밑)·자세는 CharacterDeathMotion이 같은 순간 원래대로 되돌린다.
        body.SetParent(bodyParent, false);
        body.gameObject.SetActive(true);
        if (bodyHider != null)
        {
            bodyHider.SetHidden(true); // 1인칭: 다시 머리·가면을 숨긴다
        }
        if (ghostVisual != null)
        {
            ghostVisual.SetActive(false);
        }
        if (leftBody && blockingCollider != null)
        {
            blockingCollider.enabled = colliderWasEnabled; // 원래 켜져 있을 때만 다시 켠다
        }
    }

    private void Update()
    {
        if (!isDowned)
        {
            return;
        }

        if (!hasLeftBody)
        {
            if (Time.time >= leaveBodyAtTime)
            {
                LeaveBody();
            }
            return;
        }

        // 유령 모양 둥실둥실: 느린 사인 하나. 깜빡이거나 번쩍이지 않는다.
        if (ghostVisual != null)
        {
            ghostTime += Time.deltaTime;
            Vector3 position = ghostVisualBasePosition;
            position.y += Mathf.Sin(ghostTime * bobSpeed * Mathf.PI * 2f) * bobHeight;
            ghostVisual.transform.localPosition = position;
        }
    }

    private void LeaveBody()
    {
        hasLeftBody = true;
        ghostTime = 0f;

        if (body.gameObject.activeSelf)
        {
            // 몸을 대원에게서 떼어 지금 자리에 남긴다. true = "지금 월드 위치·자세를 그대로 지킨다".
            // (부모가 없어지면 대원이 움직여도 몸은 따라가지 않는다. 새 메모리를 만들지 않는다)
            body.SetParent(null, true);
            if (bodyHider != null)
            {
                bodyHider.SetHidden(false); // 남겨진 내 몸은 가면까지 다 보이게
            }
        }
        if (ghostVisual != null)
        {
            // 유령도 그 사람 가면 모양이어야 누구 유령인지 안다
            if (ghostAppearance != null && bodyAppearance != null)
            {
                ghostAppearance.ApplyLook(bodyAppearance.CurrentLook);
            }
            ghostVisual.transform.localScale = Vector3.one * ghostScale; // 작은 불빛처럼 (유령일 때는 크기를 줄인다)
            ghostVisual.SetActive(true);
        }
        if (blockingCollider != null)
        {
            colliderWasEnabled = blockingCollider.enabled;
            blockingCollider.enabled = false;
        }
    }
}
