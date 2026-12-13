// =============================================================================
// ICrewHealthEvents.cs
// 역할: "맞음 / 쓰러짐 / 다시 일어남" 소식을 주는 쪽의 약속(인터페이스).
//       캐릭터의 움찔 자세(CharacterHitReaction)와 쓰러지는 동작(CharacterDeathMotion)이 이 소식을 듣고 움직인다.
// 붙이는 곳: 붙이지 않는다. 아래 두 스크립트가 이 약속을 지킨다.
//   - PlayerHealth: 내 캐릭터. 내 PC에서 체력을 계산해서 소식을 낸다.
//   - NetworkCrewAvatar: 남의 캐릭터. 그 사람 PC가 보내 준 소식을 그대로 다시 낸다.
// 이렇게 하면 움찔·쓰러짐 스크립트를 하나도 고치지 않고 남의 캐릭터에도 붙여 쓸 수 있다.
// (ICrewMotionSource가 걷기 동작에 하는 일과 같은 방식)
// =============================================================================
using System;

public interface ICrewHealthEvents
{
    /// <summary>피해를 받았을 때 (쓰러지는 마지막 한 방도 포함). 쓰러짐(Died)보다 먼저 온다.</summary>
    event Action<DamageInfo> Damaged;

    /// <summary>쓰러졌을 때</summary>
    event Action<DeathCause> Died;

    /// <summary>다시 일어났을 때</summary>
    event Action Respawned;
}
