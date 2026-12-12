// =============================================================================
// CampMarkSaveTests.cs  (자동 테스트, 에디터 전용)
// 역할: 기록 돌 저장 데이터(CampMarkSave)의 규칙을 자동으로 확인한다. 특히 버전 번호와 옛 파일 옮기기 (CLAUDE.md 10번).
// 실행: Unity 메뉴 Window(창) → General(일반) → Test Runner(테스트 실행기) → EditMode 탭 → Run All(모두 실행)
// =============================================================================
using NUnit.Framework;

public class CampMarkSaveTests
{
    [Test]
    public void NewSave_HasCurrentVersion_AndNoMarks()
    {
        CampMarkSave save = new CampMarkSave();
        Assert.AreEqual(CampMarkSave.CurrentVersion, save.version);
        Assert.AreEqual(0, save.GetMark(1));
    }

    [Test]
    public void SetMark_StoresPerStone_AndOverwrites()
    {
        CampMarkSave save = new CampMarkSave();
        save.SetMark(1, 2);
        save.SetMark(2, 4);
        Assert.AreEqual(2, save.GetMark(1));
        Assert.AreEqual(4, save.GetMark(2));

        save.SetMark(1, 3);
        Assert.AreEqual(3, save.GetMark(1));
        Assert.AreEqual(2, save.stoneIds.Length, "같은 돌은 칸을 늘리지 않고 덮어쓴다");
    }

    [Test]
    public void SetMark_ZeroErases_AndOutOfRangeBecomesZero()
    {
        CampMarkSave save = new CampMarkSave();
        save.SetMark(1, 2);
        save.SetMark(1, 0);
        Assert.AreEqual(0, save.GetMark(1));

        save.SetMark(1, 3);
        save.SetMark(1, 99);
        Assert.AreEqual(0, save.GetMark(1), "범위 밖은 지움으로 본다");

        save.SetMark(7, 0);
        Assert.AreEqual(1, save.stoneIds.Length, "없던 돌에 '없음'을 적지 않는다");
    }

    [Test]
    public void NextMark_CyclesThroughAllMarks_ThenErases()
    {
        int mark = 0;
        int[] expected = { 1, 2, 3, 4, 0, 1 };
        for (int i = 0; i < expected.Length; i++)
        {
            mark = CampMarkRules.NextMark(mark);
            Assert.AreEqual(expected[i], mark);
        }
        Assert.AreEqual(0, CampMarkRules.NextMark(-5), "이상한 값은 없음으로");
        Assert.AreEqual(0, CampMarkRules.NextMark(42));
    }

    // ---------------------------------------------------------------- 버전과 옛 파일

    [Test]
    public void Upgrade_NullFile_GivesEmptySave()
    {
        CampMarkSave save = CampMarkSave.Upgrade(null, out bool newer);
        Assert.IsFalse(newer);
        Assert.AreEqual(CampMarkSave.CurrentVersion, save.version);
    }

    [Test]
    public void Upgrade_UnversionedOldFile_KeepsItsMarks()
    {
        // 버전 칸이 없던(0으로 읽히는) 옛 파일: 내용은 그대로 두고 버전만 올린다
        CampMarkSave old = new CampMarkSave { version = 0, stoneIds = new[] { 1, 2 }, marks = new[] { 3, 4 } };
        CampMarkSave save = CampMarkSave.Upgrade(old, out bool newer);

        Assert.IsFalse(newer);
        Assert.AreEqual(CampMarkSave.CurrentVersion, save.version);
        Assert.AreEqual(3, save.GetMark(1));
        Assert.AreEqual(4, save.GetMark(2));
    }

    [Test]
    public void Upgrade_NewerVersionFile_IsFlagged_AndNotUsed()
    {
        CampMarkSave future = new CampMarkSave { version = CampMarkSave.CurrentVersion + 1, stoneIds = new[] { 1 }, marks = new[] { 2 } };
        CampMarkSave save = CampMarkSave.Upgrade(future, out bool newer);

        Assert.IsTrue(newer, "더 새 버전 파일이라고 알린다 (부른 쪽이 덮어쓰지 않게)");
        Assert.AreEqual(0, save.GetMark(1));
    }

    [Test]
    public void Upgrade_BrokenArrays_AreTrimmedOrReset()
    {
        CampMarkSave mismatched = new CampMarkSave { stoneIds = new[] { 1, 2, 3 }, marks = new[] { 2 } };
        CampMarkSave trimmed = CampMarkSave.Upgrade(mismatched, out _);
        Assert.AreEqual(1, trimmed.stoneIds.Length);
        Assert.AreEqual(2, trimmed.GetMark(1));

        CampMarkSave missing = new CampMarkSave { stoneIds = null, marks = null };
        CampMarkSave reset = CampMarkSave.Upgrade(missing, out _);
        Assert.AreEqual(0, reset.GetMark(1));
        Assert.IsNotNull(reset.stoneIds);
    }
}
