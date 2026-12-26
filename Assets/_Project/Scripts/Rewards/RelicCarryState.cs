// =============================================================================
// RelicCarryState.cs
// 역할: 이 PC의 내가 지금 유물을 들고 있는지를 알려 주는 작은 공용 값. "진실의 유물" 효과(환각 가짜가 더 흔들려 보임)가 읽는다.
// 붙이는 곳: 붙이지 않는다. static 클래스라서 RelicCarryState.LocalCarrying으로 읽는다.
//
// 왜 따로 두나: 유물(HeavyRelic)은 환각 화면(HallucinationWobble)을 몰라도 되고, 환각 화면도 유물을 몰라도 된다.
// 둘이 이 값 하나만 보고 연결되면 각자 고치기 쉽다. 내 화면에서만 쓰는 값이라 남에게 보내지 않는다.
// =============================================================================
using System;
using Unity.Scripting.LifecycleManagement;

// [AutoStaticsCleanup] + partial: Play를 누를 때마다 static 값을 처음 상태로 되돌린다. (Localization.cs 설명 참고)
[AutoStaticsCleanup]
public static partial class RelicCarryState
{
    /// <summary>내가 유물을 안고 있는 동안 true.</summary>
    public static bool LocalCarrying { get; private set; }

    /// <summary>들었다/내려놓았다가 바뀔 때.</summary>
    public static event Action<bool> Changed;

    public static void SetLocalCarrying(bool carrying)
    {
        if (LocalCarrying == carrying)
        {
            return;
        }
        LocalCarrying = carrying;
        Changed?.Invoke(carrying);
    }
}
