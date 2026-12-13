// =============================================================================
// HiddenValueMask.cs
// 역할: 방장 PC 메모리에 들고 있는 숨은 값(예: 신기루 종류)을 그대로 두지 않고 살짝 섞어서 둔다.
// 붙이는 곳: 어디에도 붙이지 않는다. 서버 역할 스크립트가 하나씩 만들어 쓴다.
//
// 왜:
//   방장 방식(리슨 서버)에서는 정답이 방장 PC 메모리에 있다. 화면에는 절대 안 보이지만,
//   메모리를 뒤지는 치트 도구로 "2" 같은 값을 쉽게 찾지 못하게 판마다 바뀌는 열쇠로 섞어 둔다.
//   완벽한 보안은 아니다 (친구끼리 하는 게임에서 쉬운 엿보기만 막는 정도). 대신 거의 비용이 없다.
//
// 섞기: 값 XOR 열쇠 XOR (번호 × 큰 수). XOR은 같은 열쇠로 한 번 더 하면 원래 값으로 돌아온다.
// =============================================================================
public class HiddenValueMask
{
    private int key;

    public HiddenValueMask(int seed)
    {
        Reseed(seed);
    }

    /// <summary>판(또는 지역)이 바뀔 때 새 열쇠로 바꾼다. 이전에 섞어 둔 값은 다시 섞어야 한다.</summary>
    public void Reseed(int seed)
    {
        // 씨앗을 그대로 쓰지 않고 한 번 섞어서 열쇠로 쓴다.
        unchecked
        {
            key = (seed * 1103515245 + 12345) ^ 0x5A17C3E9;
        }
    }

    /// <summary>값을 섞는다. id: 이 값이 붙은 번호 (같은 값이라도 번호마다 다르게 섞인다)</summary>
    public int Mask(int value, int id)
    {
        unchecked
        {
            return value ^ key ^ (id * 73856093);
        }
    }

    /// <summary>섞은 값을 원래대로 되돌린다.</summary>
    public int Unmask(int maskedValue, int id)
    {
        return Mask(maskedValue, id); // XOR은 두 번 하면 원래대로 돌아온다
    }
}
