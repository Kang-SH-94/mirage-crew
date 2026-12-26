// =============================================================================
// CorpseLootTarget.cs
// 역할: 쓰러진 대원의 몸 곁에서 "[E 길게] 배낭 뒤지기". 누르는 동안 조준점 둘레 게이지가 차고(몸을 숙여 두 손을 댄다),
//       다 차면 그때 방장에게 열어 보기를 요청한다 (창은 내용이 도착하면 CorpseLootWindow가 연다). 창 안에는 게이지가 없다.
//       손을 떼거나, 멀어지거나, 맞으면 멈춘다 (아무 일도 없다).
// 붙이는 곳: 네트워크 대원 프리팹의 몸(Visual) 아래 "CorpseBag" 빈 오브젝트 (NetworkSetupBuilder가 붙인다). 남의 대원에서만 쓰인다.
//            몸 아래에 있어야 하는 이유: 쓰러지면 몸이 대원(유령)에서 떨어져 땅에 남는다 (CrewGhostForm).
//            그러면 이 물체도 몸을 따라 땅에 남아서, 유령이 떠다녀도 시체 곁에서만 안내가 뜬다.
//
// 왜 길게 누르나: 뒤지는 동안 몸을 숙이는 큰 자세가 남의 화면에 보인다 (CLAUDE.md 11번). "남이 보고 있을지 모르는데 뒤질까"를
//   고르는 순간이 게이지 구간에 생긴다 (게임의 본질: 의심하고, 속이고, 확인하는 순간).
// 성능: 누르는 동안만 Update가 돈다.
// =============================================================================
using UnityEngine;

public class CorpseLootTarget : Interactable
{
    private CorpseLootNetworkChannel channel;
    private CorpseLootAuthority authority;
    private CrewGhostForm ghostForm;
    private bool isRemote;
    private PlayerInteractor user;
    private float holdTime;

    public override float Progress01 => user != null && authority != null
        ? Mathf.Clamp01(holdTime / authority.Rules.SearchSeconds) : -1f;

    private void Awake()
    {
        // 꺼 두는 일은 Start 맨 앞이 아니라 여기서 한다: 이 스크립트는 Start가 없어서 괜찮다 (CLAUDE.md 2번 Awake 규칙은 Start가 있을 때의 문제)
        enabled = false;
    }

    /// <summary>대원이 네트워크에 생길 때 통로가 부른다. 남의 대원이면 내 상호작용 후보에 넣는다.</summary>
    public void Setup(CorpseLootNetworkChannel ownerChannel, CorpseLootAuthority lootAuthority, bool remote, CrewGhostForm form)
    {
        channel = ownerChannel;
        authority = lootAuthority;
        ghostForm = form;
        isRemote = remote;
        if (!remote || authority == null)
        {
            return;
        }
        PlayerInteractor interactor = FindAnyObjectByType<PlayerInteractor>(); // 대원이 생길 때 한 번
        if (interactor != null)
        {
            interactor.AddCandidate(this);
        }
    }

    public override string GetPromptKey(PlayerInteractor who)
    {
        return "interact.corpse";
    }

    public override bool CanInteract(PlayerInteractor who)
    {
        // 몸이 이미 유령에게서 떨어져 땅에 남았을 때만 (쓰러지는 동작 중에는 아직 아니다)
        return isRemote && authority != null && channel != null && channel.IsDowned
            && ghostForm != null && ghostForm.HasLeftBody
            && who.CarriedRelic == null && who.CarriedStatue == null
            && !IsUserDead(who);
    }

    // 나도 쓰러졌으면(유령) 남의 배낭을 못 뒤진다. 가끔(E 후보 고를 때) 부르는 함수라 GetComponent를 써도 괜찮다.
    private static bool IsUserDead(PlayerInteractor who)
    {
        return who.TryGetComponent(out PlayerHealth health) && health.IsDead;
    }

    public override void BeginInteraction(PlayerInteractor who)
    {
        user = who;
        holdTime = 0f;
        who.BeginAction(false, Vector3.zero, transform.position);
        if (who.Pose != null)
        {
            who.Pose.SetPose(ActionPoseKind.TwoHandGrip, transform); // 몸을 숙여 두 손으로 배낭을 뒤진다
        }
        enabled = true;
    }

    private void Update()
    {
        if (user == null)
        {
            enabled = false;
            return;
        }
        if (!user.IsInteractHeld || !CanInteract(user))
        {
            Finish(); // 손을 뗐거나 멀어졌다: 아무 일도 없다
            return;
        }
        holdTime += Time.deltaTime;
        if (holdTime >= authority.Rules.SearchSeconds)
        {
            Finish();
            authority.RequestOpen(channel.OwnerId);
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
