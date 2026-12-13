// =============================================================================
// MonsterEffectReceiver.cs
// 역할: 몬스터가 "나에게" 한 일을 내 캐릭터에 적용한다. 들이받힘(피해+밀려남), 흉내 상자에 붙잡힘·풀려남,
//       랜턴 꺼짐, 여우에게 털림·돈 주머니 되찾음 안내.
// 붙이는 곳: 플레이어 오브젝트 (몬스터 시스템 만들기 도구가 붙이고 연결한다).
//
// 판단은 하지 않는다. 몬스터 서버 역할(MonsterDirector)이 정한 결과를 받기만 한다 (CLAUDE.md 7번).
//   - 혼자 하기·방장 PC: 서버 역할이 같은 PC에 있어서 바로 부른다.
//   - 참가자 PC: 방장 PC가 내 통로(MonsterNetworkChannel)로 나에게만 보낸 것을 서버 역할 쪽이 받아 여기로 넘긴다.
// 체력은 각자 자기 PC가 계산하는 구조라(NetworkCrewAvatar 설명 참고) 피해도 내 PC에서 넣는다.
// =============================================================================
using System;
using UnityEngine;

public class MonsterEffectReceiver : MonoBehaviour
{
    [SerializeField, Tooltip("피해를 넣을 체력")]
    private PlayerHealth health;

    [SerializeField, Tooltip("밀려남·붙잡힘을 적용할 이동")]
    private PlayerMovement movement;

    [SerializeField, Tooltip("꺼뜨릴 랜턴")]
    private LanternRaise lantern;

    [SerializeField, Tooltip("붙잡히면 하던 행동(상자 열기 등)을 끊으려고 쓴다")]
    private PlayerInteractor interactor;

    /// <summary>몬스터에게 맞았다 (무적 시간이 아니어서 실제로 피해가 들어갔을 때만). (때린 몬스터, 피해량)</summary>
    public event Action<MonsterKind, int> Hit;

    /// <summary>여우에게 털렸다. 넘겨주는 값: 잃은 금액 (나만 안다).</summary>
    public event Action<int> Stolen;

    /// <summary>돈 주머니를 주웠다. 넘겨주는 값: 얻은 금액 (나만 안다).</summary>
    public event Action<int> Recovered;

    /// <summary>흉내 상자에 붙잡히거나(true) 풀려났을 때(false).</summary>
    public event Action<bool> GrabbedChanged;

    /// <summary>나를 물고 있는 흉내 상자 번호. 안 물려 있으면 -1.</summary>
    public int GrabbedByMonsterId { get; private set; } = -1;

    public LanternRaise Lantern => lantern;

    /// <summary>들이받히거나 밀쳐졌다.</summary>
    public void ApplyHit(MonsterKind attacker, int damage, Vector3 source, HitStyle style, Vector3 impulse)
    {
        if (health == null || !health.TakeDamage(damage, source, style))
        {
            return; // 무적 시간이거나 이미 쓰러짐: 밀려나지도 않는다 (함정과 같은 규칙)
        }
        // "무엇에 당했는지"를 소리로도 알린다 (테스트 지적: 뭘 당했는지 모르겠다). 글자는 MonsterNoticeView가 띄운다.
        string sound = HitSoundOf(attacker);
        if (sound != null)
        {
            AudioDirector.PlaySfx2D(sound, 0.9f);
        }
        Hit?.Invoke(attacker, damage);
        if (impulse.sqrMagnitude > 0.01f && movement != null)
        {
            movement.ApplyKnockback(impulse);
        }
    }

    /// <summary>흉내 상자에 붙잡혔다: holdPoint(땅 위 점)에 선 채로 움직일 수 없다.</summary>
    public void BeginGrab(int monsterId, Vector3 holdPoint)
    {
        if (movement == null || (health != null && health.IsDead))
        {
            return;
        }
        if (interactor != null && interactor.Active != null)
        {
            interactor.Active.Interrupt(interactor); // 열던 것(흉내 상자 열기)을 끝낸다
        }
        GrabbedByMonsterId = monsterId;
        AudioDirector.PlaySfx2D(SfxNames.MimicChomp, 1f);
        // 올가미용 "매달림"을 똑바로 선 자세(거꾸로 0)로 쓴다: 발목 자리 = 땅 위 점
        movement.BeginHold(holdPoint);
        movement.SetHoldAnkle(holdPoint, 0f);
        GrabbedChanged?.Invoke(true);
    }

    /// <summary>풀려났다. impulse = 뱉어질 때 밀려나는 힘 (구해 줬으면 zero).</summary>
    public void EndGrab(Vector3 impulse)
    {
        if (GrabbedByMonsterId < 0)
        {
            return;
        }
        GrabbedByMonsterId = -1;
        if (movement != null)
        {
            movement.EndHold();
            if (impulse.sqrMagnitude > 0.01f)
            {
                movement.ApplyKnockback(impulse);
            }
        }
        GrabbedChanged?.Invoke(false);
    }

    public void SnuffLantern(float seconds)
    {
        if (lantern != null)
        {
            lantern.Snuff(seconds);
        }
        AudioDirector.PlaySfx2D(SfxNames.SwarmSnuff, 0.8f);
    }

    public void NotifyStolen(int amount)
    {
        AudioDirector.PlaySfx2D(SfxNames.FoxSnatch, 0.9f); // 동전 짤랑 + 종종걸음: 털렸다는 걸 귀로도 안다
        Stolen?.Invoke(amount);
    }

    public void NotifyRecovered(int amount)
    {
        AudioDirector.PlaySfx2D(SfxNames.Coin, 0.8f);
        Recovered?.Invoke(amount);
    }

    // 몬스터마다 맞을 때 나는 소리. 빛먹이는 불 꺼짐 소리(SnuffLantern)가 따로 나서 겹치지 않게 뺀다.
    private static string HitSoundOf(MonsterKind attacker)
    {
        switch (attacker)
        {
            case MonsterKind.HornGoat: return SfxNames.GoatRam;
            case MonsterKind.WatcherStatue: return SfxNames.StatueGrind;
            case MonsterKind.MimicChest: return SfxNames.MimicChomp;
            default: return null;
        }
    }

    private void Update()
    {
        // 붙잡힌 채 쓰러지면(다른 함정 등) 붙잡힘을 정리한다. 숫자 비교 하나라 매 프레임 해도 가볍다.
        if (GrabbedByMonsterId >= 0 && health != null && health.IsDead)
        {
            EndGrab(Vector3.zero);
        }
    }
}
