// =============================================================================
// SignalCooldown.cs
// 역할: 신호탄·위조 표식·진실의 가루를 한 사람이 너무 자주 쓰지 못하게 "다시 쓸 수 있는 시간"을 사람(자리 번호)마다 센다.
//       서버(방장 PC)가 판정한다. 참가자가 요청을 연타해 화면을 신호로 뒤덮는 것을 막는다. 순수 계산이다.
// 붙이는 곳: 붙이지 않는다. RewardAuthority가 하나 들고 있다. 자동 테스트가 확인한다.
// =============================================================================

public class SignalCooldown
{
    private readonly float[] nextAllowedTime;

    public SignalCooldown(int slotCount)
    {
        nextAllowedTime = new float[slotCount < 1 ? 1 : slotCount];
    }

    /// <summary>
    /// 지금(now, 초) 써도 되면 true로 돌려주고 다음 허용 시각을 갱신한다. 아직이면 false (아무것도 바뀌지 않는다).
    /// 범위 밖 자리 번호는 거절한다.
    /// </summary>
    public bool TryUse(int slot, float now, float cooldownSeconds)
    {
        if (slot < 0 || slot >= nextAllowedTime.Length || now < nextAllowedTime[slot])
        {
            return false;
        }
        nextAllowedTime[slot] = now + (cooldownSeconds < 0f ? 0f : cooldownSeconds);
        return true;
    }

    /// <summary>새 판을 시작할 때 모두 비운다.</summary>
    public void Reset()
    {
        for (int i = 0; i < nextAllowedTime.Length; i++)
        {
            nextAllowedTime[i] = 0f;
        }
    }
}
