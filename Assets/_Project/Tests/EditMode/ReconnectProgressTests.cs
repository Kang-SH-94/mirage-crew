// =============================================================================
// ReconnectProgressTests.cs  (자동 테스트, 에디터 전용)
// 역할: 다시 들어온 대원이 마지막 지역을 되찾는 기억표(ReconnectProgressBook)와 열쇠 바이트(PlayerKeyPayload)를 확인한다.
// =============================================================================
using NUnit.Framework;

public class ReconnectProgressTests
{
    private const string KeyA = "0123456789abcdef0123456789abcdef";

    [Test]
    public void Book_RecallsLastProgress_AndNeverGoesDown()
    {
        ReconnectProgressBook book = new ReconnectProgressBook();
        book.Remember(KeyA, 2);
        book.Remember(KeyA, 1); // 내려가는 값은 무시

        Assert.IsTrue(book.TryRecall(KeyA, out int progress));
        Assert.AreEqual(2, progress);
    }

    [Test]
    public void Book_UnknownOrEmptyKey_HasNoRecord()
    {
        ReconnectProgressBook book = new ReconnectProgressBook();
        book.Remember(null, 3);
        book.Remember("", 3);

        Assert.IsFalse(book.TryRecall("other-key-123", out _));
        Assert.IsFalse(book.TryRecall(null, out _));
    }

    [Test]
    public void Book_Clear_ForgetsEveryone()
    {
        ReconnectProgressBook book = new ReconnectProgressBook();
        book.Remember(KeyA, 3);

        book.Clear();

        Assert.IsFalse(book.TryRecall(KeyA, out _));
    }

    [Test]
    public void Payload_RoundTrips()
    {
        byte[] bytes = PlayerKeyPayload.Encode(KeyA);

        Assert.IsTrue(PlayerKeyPayload.TryDecode(bytes, out string key));
        Assert.AreEqual(KeyA, key);
    }

    [Test]
    public void Payload_OldClientWithoutKey_IsAcceptedAsNoKey()
    {
        Assert.IsFalse(PlayerKeyPayload.TryDecode(new byte[0], out _));
        Assert.IsFalse(PlayerKeyPayload.TryDecode(null, out _));
    }

    [Test]
    public void Payload_RejectsWrongMarkerOrOddBytes()
    {
        byte[] bytes = PlayerKeyPayload.Encode(KeyA);
        bytes[0] = (byte)'X';
        Assert.IsFalse(PlayerKeyPayload.TryDecode(bytes, out _), "표시가 다르다");

        byte[] withControl = PlayerKeyPayload.Encode(KeyA);
        withControl[5] = 0x07;
        Assert.IsFalse(PlayerKeyPayload.TryDecode(withControl, out _), "안 보이는 글자");
    }

    [Test]
    public void Payload_TooShortOrTooLongKey_BecomesNoKey()
    {
        Assert.AreEqual(0, PlayerKeyPayload.Encode("abc").Length);
        Assert.AreEqual(0, PlayerKeyPayload.Encode(new string('a', 100)).Length);
        Assert.AreEqual(0, PlayerKeyPayload.Encode(null).Length);
    }
}
