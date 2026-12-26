// =============================================================================
// PlayerKeyPayload.cs
// 역할: 참가자가 방에 들어올 때 방장에게 함께 보내는 "고유 열쇠"를 바이트로 바꾸고 되읽는다.
//       방장은 이 열쇠로 "아까 나갔다 다시 온 사람"을 알아보고 마지막 지역을 되찾아 준다 (ReconnectProgressBook).
// 붙이는 곳: 붙이지 않는다. NetworkSessionLauncher가 접속할 때(보내기)와 받을 때(읽기) 부른다.
// 호환: 맨 앞 두 바이트(표시 'MK')가 맞고 열쇠 길이가 정해진 범위일 때만 받는다. 열쇠를 안 보내는 옛 버전 참가자는
//       그냥 열쇠 없이 들어온다 (그 사람은 다시 들어와도 시작 캠프에서 시작한다). 형식을 바꾸면 표시를 올린다.
// =============================================================================
using System.Text;

public static class PlayerKeyPayload
{
    private const byte Marker0 = (byte)'M';
    private const byte Marker1 = (byte)'K';
    private const int MinKeyLength = 8;
    private const int MaxKeyLength = 64;

    /// <summary>열쇠 글자를 바이트로 만든다. 열쇠가 비었거나 너무 길면 빈 바이트(= 열쇠 없음).</summary>
    public static byte[] Encode(string key)
    {
        if (string.IsNullOrEmpty(key) || key.Length < MinKeyLength || key.Length > MaxKeyLength)
        {
            return new byte[0];
        }
        byte[] text = Encoding.ASCII.GetBytes(key);
        byte[] payload = new byte[text.Length + 2];
        payload[0] = Marker0;
        payload[1] = Marker1;
        System.Array.Copy(text, 0, payload, 2, text.Length);
        return payload;
    }

    /// <summary>받은 바이트에서 열쇠를 읽는다. 형식이 아니면 false.</summary>
    public static bool TryDecode(byte[] payload, out string key)
    {
        key = null;
        if (payload == null || payload.Length < 2 + MinKeyLength || payload.Length > 2 + MaxKeyLength
            || payload[0] != Marker0 || payload[1] != Marker1)
        {
            return false;
        }
        for (int i = 2; i < payload.Length; i++)
        {
            if (payload[i] < 0x21 || payload[i] > 0x7E)
            {
                return false; // 보이는 글자(영문·숫자·기호)만 열쇠로 쓴다
            }
        }
        key = Encoding.ASCII.GetString(payload, 2, payload.Length - 2);
        return true;
    }
}
