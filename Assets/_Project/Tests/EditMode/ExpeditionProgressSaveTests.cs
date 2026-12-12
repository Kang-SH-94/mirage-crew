// =============================================================================
// ExpeditionProgressSaveTests.cs
// 역할: 판 사이에 남는 진행(기억 조각, 탈출 횟수, 혼자 최고 기록) 저장 규칙의 자동 테스트.
//       특히 옛 저장 파일이 깨지지 않는지(CLAUDE.md 10번)를 확인한다.
// 붙이는 곳: 붙이지 않는다. Window(창) → General(일반) → Test Runner(테스트 실행기) → EditMode에서 돌린다.
// =============================================================================
using NUnit.Framework;

public class ExpeditionProgressSaveTests
{
    [Test]
    public void CarryOver_FloorsAndIgnoresNegative()
    {
        Assert.AreEqual(9, ExpeditionProgressSave.CarryOver(99, 0.1f));
        Assert.AreEqual(1, ExpeditionProgressSave.CarryOver(10, 0.1f));
        Assert.AreEqual(0, ExpeditionProgressSave.CarryOver(-5, 0.1f));
        Assert.AreEqual(0, ExpeditionProgressSave.CarryOver(100, 0f));
    }

    [Test]
    public void RecordEscape_AddsAndKeepsSoloBest()
    {
        ExpeditionProgressSave save = new ExpeditionProgressSave();
        Assert.AreEqual(13, save.RecordEscape(130, 0.1f, true, 900f));
        Assert.AreEqual(5, save.RecordEscape(50, 0.1f, true, 1000f)); // 더 느림: 기록 유지
        Assert.AreEqual(900f, save.bestSoloEscapeSeconds);
        save.RecordEscape(10, 0.1f, false, 600f); // 멀티는 혼자 기록에 안 들어감
        Assert.AreEqual(900f, save.bestSoloEscapeSeconds);
        save.RecordEscape(10, 0.1f, true, 800f);
        Assert.AreEqual(800f, save.bestSoloEscapeSeconds);
        Assert.AreEqual(4, save.escapeCount);
        Assert.AreEqual(13 + 5 + 1 + 1, save.memoryShards);
        Assert.AreEqual(200, save.lifetimeGold);
    }

    [Test]
    public void Upgrade_OldFileWithoutVersion_KeepsValues()
    {
        // 버전 칸이 없던 파일: JsonUtility는 없는 칸을 0으로 채우므로 version 0으로 읽힌다
        ExpeditionProgressSave loaded = new ExpeditionProgressSave { version = 0, memoryShards = 42, escapeCount = 3 };
        ExpeditionProgressSave upgraded = ExpeditionProgressSave.Upgrade(loaded, out bool newer);
        Assert.IsFalse(newer);
        Assert.AreEqual(ExpeditionProgressSave.CurrentVersion, upgraded.version);
        Assert.AreEqual(42, upgraded.memoryShards);
        Assert.AreEqual(3, upgraded.escapeCount);
    }

    [Test]
    public void Upgrade_NewerFile_IsNotUsed()
    {
        ExpeditionProgressSave loaded = new ExpeditionProgressSave { version = ExpeditionProgressSave.CurrentVersion + 1, memoryShards = 99 };
        ExpeditionProgressSave upgraded = ExpeditionProgressSave.Upgrade(loaded, out bool newer);
        Assert.IsTrue(newer);
        Assert.AreEqual(0, upgraded.memoryShards);
    }

    [Test]
    public void Upgrade_FixesHandEditedNegatives()
    {
        ExpeditionProgressSave loaded = new ExpeditionProgressSave { memoryShards = -3, bestSoloEscapeSeconds = -1f };
        ExpeditionProgressSave upgraded = ExpeditionProgressSave.Upgrade(loaded, out _);
        Assert.AreEqual(0, upgraded.memoryShards);
        Assert.AreEqual(0f, upgraded.bestSoloEscapeSeconds);
    }

    [Test]
    public void Upgrade_NullGivesEmpty()
    {
        ExpeditionProgressSave upgraded = ExpeditionProgressSave.Upgrade(null, out bool newer);
        Assert.IsFalse(newer);
        Assert.AreEqual(0, upgraded.memoryShards);
    }

    [Test]
    public void Upgrade_Version1_FillsStoryListsAndSkipsOpeningForVeterans()
    {
        // 버전 1 파일에는 이야기 칸이 없다 (JsonUtility가 null로 둘 수 있다)
        ExpeditionProgressSave veteran = new ExpeditionProgressSave { version = 1, escapeCount = 2, readJournalIds = null, seenHintIds = null };
        ExpeditionProgressSave upgraded = ExpeditionProgressSave.Upgrade(veteran, out _);
        Assert.AreEqual(2, upgraded.version);
        Assert.IsNotNull(upgraded.readJournalIds);
        Assert.IsNotNull(upgraded.seenHintIds);
        Assert.IsTrue(upgraded.openingSeen, "이미 탈출해 본 사람은 첫 장면을 건너뛴다");

        ExpeditionProgressSave newcomer = ExpeditionProgressSave.Upgrade(new ExpeditionProgressSave { version = 1 }, out _);
        Assert.IsFalse(newcomer.openingSeen);
    }

    [Test]
    public void MarkJournalAndHint_OnlyFirstTimeIsNew()
    {
        ExpeditionProgressSave save = new ExpeditionProgressSave();
        Assert.IsTrue(save.MarkJournalRead("haran1"));
        Assert.IsFalse(save.MarkJournalRead("haran1"));
        Assert.IsFalse(save.MarkJournalRead(""));
        Assert.IsTrue(save.HasReadJournal("haran1"));
        Assert.IsTrue(save.MarkHintSeen("jump"));
        Assert.IsFalse(save.MarkHintSeen("jump"));
        Assert.IsTrue(save.HasSeenHint("jump"));
        Assert.IsFalse(save.HasSeenHint("lantern"));
    }
}
