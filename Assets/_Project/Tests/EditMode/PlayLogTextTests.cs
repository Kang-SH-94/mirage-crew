// =============================================================================
// PlayLogTextTests.cs
// 역할: 플레이 기록 글(PlayLogText)의 줄 모양, 같은 오류 거르기, 오래된 파일 고르기 자동 테스트.
// 붙이는 곳: 붙이지 않는다. Window(창) → General(일반) → Test Runner(테스트 실행기) → EditMode에서 돌린다.
// =============================================================================
using NUnit.Framework;

public class PlayLogTextTests
{
    [Test]
    public void Line_HasTimePlaceAndOneLineDetail()
    {
        string line = PlayLogText.Line(207.9f, "맞음", "첫 줄\r\n둘째 줄", 12.34f, 1f, -40.2f, 95.4f);
        Assert.AreEqual("[03:27] 맞음 | 첫 줄 둘째 줄 | 자리 12.3, 1.0, -40.2 | 방향 95", line);
    }

    [Test]
    public void SameError_IsWrittenOnlyAtPowersOfTen()
    {
        PlayLogText log = new PlayLogText();
        int written = 0;
        for (int i = 0; i < 1000; i++)
        {
            written += log.ShouldWriteError("NullReferenceException", out _) ? 1 : 0;
        }
        Assert.AreEqual(4, written, "1, 10, 100, 1000번째");
        Assert.IsTrue(log.ShouldWriteError("다른 오류", out int count));
        Assert.AreEqual(1, count);
    }

    [Test]
    public void EndlessDifferentErrors_StopAtLimit()
    {
        PlayLogText log = new PlayLogText();
        int written = 0;
        for (int i = 0; i < 5000; i++)
        {
            written += log.ShouldWriteError("오류 " + i, out _) ? 1 : 0;
        }
        Assert.AreEqual(200, written);
    }

    [Test]
    public void FirstUsefulFrame_PrefersOurCode()
    {
        string stack = "UnityEngine.Object.Foo ()\nRunDirector.Update () (at Assets/_Project/Scripts/Run/RunDirector.cs:283)\n";
        Assert.AreEqual("RunDirector.Update () (at Assets/_Project/Scripts/Run/RunDirector.cs:283)", PlayLogText.FirstUsefulFrame(stack));
        Assert.AreEqual(string.Empty, PlayLogText.FirstUsefulFrame(null));
    }

    [Test]
    public void FilesToDelete_KeepsNewest()
    {
        string[] files = { "20261227-0900.txt", "20261225-0900.txt", "20261226-0900.txt" };
        Assert.AreEqual(new[] { "20261225-0900.txt" }, PlayLogText.FilesToDelete(files, 2));
        Assert.AreEqual(0, PlayLogText.FilesToDelete(files, 3).Length);
    }
}
