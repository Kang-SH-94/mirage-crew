// =============================================================================
// FireBrazier.cs
// 역할: 동굴의 꺼진 옛 화로. 랜턴 불을 옮겨 붙이면(E 길게) 크게 타오르고, 근처 빛먹이 무리가 그 불로 날아들어 타 버린다 (영원히 사라짐).
//       테스트 요청 (2026-12-13): "빛을 보면 달려들고, 불을 보면 달려들어 죽는다. 불 붙이는 방법은 너무 어렵지 않게."
//       그래서 따로 재료 없이, 켜진 랜턴만 들고 있으면 1초 눌러 붙인다. 한 번 붙은 불은 꺼지지 않는다.
//       랜턴 불 없이 누르면 "랜턴 불이 있어야 한다"는 안내만 뜬다 (무엇이 필요한지 해 보고 알게 한다).
// 붙이는 곳: 화로 오브젝트 루트 (몬스터 시스템 만들기 도구가 동굴·시험 맵의 빛먹이 무리 근처에 놓는다).
//
// 불이 붙었는지는 방장(혼자 하기 포함) PC가 정하고 모두에게 맞춘다 (MonsterDirector.LightBrazier). 이 스크립트는 보여 주기만 한다.
// 심리전: 불을 붙이면 무리가 불 쪽으로 방을 가로질러 날아간다. 그 길에 있는 동료가 랜턴을 들고 있으면 덮칠 수 있어서,
//         "지금 붙여도 되나, 누가 미끼가 되나"를 정하게 된다. 일부러 동료 쪽으로 무리를 끌고 가는 방해도 된다.
// =============================================================================
using System.Collections.Generic;
using UnityEngine;

public class FireBrazier : Interactable
{
    // 씬에 켜져 있는 화로 목록. 몬스터 화면(MonsterView)이 "이 무리가 불에 타서 사라졌나"를 볼 때 쓴다.
    // 화로는 지역에 몇 개뿐이라 목록을 도는 비용이 작고, 상태가 바뀔 때만 찾는다 (매 프레임 아님).
    private static readonly List<FireBrazier> active = new List<FireBrazier>(8);

    [Header("연결 (만들기 도구가 채움)")]
    [SerializeField, Tooltip("몬스터 서버 역할 (불 붙인 것을 알린다)")]
    private MonsterDirector director;

    [SerializeField, Tooltip("불이 붙으면 켜는 것들 (불꽃, 불티·연기 파티클, 불빛, 달아오른 숯). 꺼진 동안은 숨긴다")]
    private GameObject[] fireParts;

    [SerializeField, Tooltip("꺼진 동안만 보이는 것들 (검은 숯). 불이 붙으면 숨긴다")]
    private GameObject[] coldParts;

    [SerializeField, Tooltip("불꽃 가운데 (무리가 날아드는 곳, 손을 뻗는 곳)")]
    private Transform firePoint;

    [Header("붙이기")]
    [SerializeField, Tooltip("E를 누르고 있어야 하는 시간 (초). 짧게 둬서 어렵지 않게")]
    private float holdSeconds = 1f;

    private int index = -1;
    private bool lit;
    private PlayerInteractor user;
    private float holdTime;

    // 상호작용 후보 검사(CanInteract)는 자주 불리므로, 그 사람의 랜턴은 처음 한 번만 찾아 둔다.
    private PlayerInteractor cachedWho;
    private LanternRaise cachedLantern;

    // 빛먹이 무리가 타 들어올 때 불꽃이 잠깐 부드럽게 커진다 (번쩍이지 않게 불빛 세기만 천천히 +35%, 소리 없음)
    private const float FlareSeconds = 0.9f;
    private const float FlareExtra = 0.35f;
    private Light[] flameLights;
    private float[] baseLightIntensity;
    private float flareTime = -1f;

    /// <summary>position에서 radius 안의 불붙은 화로를 잠깐 키운다 (빛먹이가 탈 때). 화면 효과만.</summary>
    public static void FlareNear(Vector3 position, float radius)
    {
        for (int i = 0; i < active.Count; i++)
        {
            FireBrazier brazier = active[i];
            if (brazier.lit && (brazier.FirePosition - position).sqrMagnitude <= radius * radius)
            {
                brazier.StartFlare();
            }
        }
    }

    private void StartFlare()
    {
        if (flameLights == null)
        {
            // 처음 한 번만 불빛을 찾아 둔다 (매 프레임 아님)
            System.Collections.Generic.List<Light> found = new System.Collections.Generic.List<Light>(2);
            for (int i = 0; fireParts != null && i < fireParts.Length; i++)
            {
                if (fireParts[i] != null)
                {
                    found.AddRange(fireParts[i].GetComponentsInChildren<Light>(true));
                }
            }
            flameLights = found.ToArray();
            baseLightIntensity = new float[flameLights.Length];
            for (int i = 0; i < flameLights.Length; i++)
            {
                baseLightIntensity[i] = flameLights[i].intensity;
            }
        }
        flareTime = 0f;
        enabled = true; // 커지는 동안만 Update를 돌린다
    }

    private void UpdateFlare()
    {
        flareTime += Time.deltaTime;
        float t = Mathf.Clamp01(flareTime / FlareSeconds);
        float bump = Mathf.Sin(Mathf.PI * t); // 천천히 커졌다 천천히 돌아온다
        for (int i = 0; i < flameLights.Length; i++)
        {
            if (flameLights[i] != null)
            {
                flameLights[i].intensity = baseLightIntensity[i] * (1f + FlareExtra * bump);
            }
        }
        if (t >= 1f)
        {
            flareTime = -1f;
        }
    }

    public bool IsLit => lit;
    public Vector3 FirePosition => firePoint != null ? firePoint.position : transform.position + Vector3.up * 0.6f;
    public override float Progress01 => user != null ? Mathf.Clamp01(holdTime / holdSeconds) : -1f;

    private void OnEnable()
    {
        active.Add(this);
    }

    private void OnDisable()
    {
        active.Remove(this);
    }

    /// <summary>position에서 radius 안에 불붙은 화로가 있는지 (화면 효과용. 판정은 MonsterDirector가 한다).</summary>
    public static bool AnyLitNear(Vector3 position, float radius)
    {
        for (int i = 0; i < active.Count; i++)
        {
            FireBrazier brazier = active[i];
            if (brazier.lit && (brazier.FirePosition - position).sqrMagnitude <= radius * radius)
            {
                return true;
            }
        }
        return false;
    }

    /// <summary>MonsterDirector가 시작할 때 몇 번 화로인지 알려 주고, 처음엔 꺼진 모습으로 둔다.</summary>
    public void Setup(MonsterDirector owner, int brazierIndex)
    {
        director = owner;
        index = brazierIndex;
        SetLit(false);
    }

    /// <summary>불이 붙은 모습 / 꺼진 모습. 방장이 정한 결과를 받아 보여 준다.</summary>
    public void SetLit(bool isLit)
    {
        lit = isLit;
        ShowParts(fireParts, isLit);
        ShowParts(coldParts, !isLit);
    }

    private static void ShowParts(GameObject[] parts, bool show)
    {
        if (parts == null)
        {
            return;
        }
        for (int i = 0; i < parts.Length; i++)
        {
            if (parts[i] != null)
            {
                parts[i].SetActive(show);
            }
        }
    }

    public override string GetPromptKey(PlayerInteractor who)
    {
        return "interact.lightBrazier";
    }

    // 랜턴 불이 없어도 누를 수는 있다: 누르면 무엇이 필요한지 안내한다 (BeginInteraction).
    public override bool CanInteract(PlayerInteractor who)
    {
        return !lit && director != null && who.CarriedRelic == null;
    }

    // 켜진 랜턴을 손에 들고 있는지 (불꽃이 있어야 옮겨 붙일 수 있다)
    private bool HasLanternFlame(PlayerInteractor who)
    {
        if (cachedWho != who)
        {
            cachedWho = who;
            cachedLantern = who.GetComponent<LanternRaise>(); // 사람이 바뀔 때만 (매 프레임 아님)
        }
        return cachedLantern != null && cachedLantern.HasFlame;
    }

    public override void BeginInteraction(PlayerInteractor who)
    {
        if (!HasLanternFlame(who))
        {
            // 불을 옮길 랜턴 불이 없다: 안내만 하고 끝낸다 (누를 때 한 번이라 GetComponent 비용은 괜찮다)
            PlayerInventory inventory = who.GetComponent<PlayerInventory>();
            if (inventory != null)
            {
                inventory.ShowNotice("notice.brazierNeedsLantern");
            }
            who.FinishInteraction(this);
            return;
        }
        user = who;
        holdTime = 0f;
        who.BeginAction(false, Vector3.zero, FirePosition);
        if (who.Pose != null)
        {
            who.Pose.SetPose(ActionPoseKind.OneHandReach, firePoint != null ? firePoint : transform); // 화로 속으로 손을 뻗는다
        }
        enabled = true;
    }

    private void Start()
    {
        enabled = false; // 누르는 동안만 Update를 돌린다 (Awake가 아니라 Start에서 끈다: CLAUDE.md 2번)
    }

    private void Update()
    {
        if (flareTime >= 0f)
        {
            UpdateFlare();
        }
        if (user == null)
        {
            enabled = flareTime >= 0f; // 불꽃이 커지는 중이면 계속 돈다
            return;
        }
        if (!user.IsInteractHeld || !CanInteract(user))
        {
            Finish(); // 손을 뗐거나 랜턴이 꺼졌다
            return;
        }
        holdTime += Time.deltaTime;
        if (holdTime >= holdSeconds)
        {
            Finish();
            director.LightBrazier(index);
        }
    }

    public override void Interrupt(PlayerInteractor who)
    {
        Finish();
    }

    private void Finish()
    {
        PlayerInteractor finished = user;
        user = null;
        enabled = false;
        if (finished != null)
        {
            if (finished.Pose != null)
            {
                finished.Pose.ClearPose();
            }
            finished.FinishInteraction(this);
        }
    }
}
