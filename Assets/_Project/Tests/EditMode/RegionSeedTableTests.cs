// =============================================================================
// RegionSeedTableTests.cs  (자동 테스트, 에디터 전용)
// 역할: 지역별 환각 씨앗표(RegionSeedTable)가 약속대로 되는지 확인한다.
// 확인하는 것: 같은 지역은 처음 정한 씨앗을 계속 쓴다, 다른 지역은 따로다, 비우면 새로 정한다,
//              같은 씨앗이라도 사람 번호가 다르면 환각 씨앗이 다르다.
// =============================================================================
using NUnit.Framework;

public class RegionSeedTableTests
{
    [Test]
    public void SameRegion_KeepsFirstSeed_ForLaterEntrants()
    {
        RegionSeedTable table = new RegionSeedTable();

        int first = table.GetOrCreate(2, 111);
        int later = table.GetOrCreate(2, 999);

        Assert.AreEqual(111, first);
        Assert.AreEqual(111, later, "늦게 들어온 사람도 같은 지역 씨앗");
    }

    [Test]
    public void DifferentRegions_HaveSeparateSeeds()
    {
        RegionSeedTable table = new RegionSeedTable();

        table.GetOrCreate(1, 11);
        table.GetOrCreate(2, 22);

        Assert.AreEqual(11, table.GetOrCreate(1, 0));
        Assert.AreEqual(22, table.GetOrCreate(2, 0));
    }

    [Test]
    public void Set_OverridesAndClearForgets()
    {
        RegionSeedTable table = new RegionSeedTable();
        table.GetOrCreate(0, 5);

        table.Set(0, 8);
        Assert.AreEqual(8, table.GetOrCreate(0, 1));

        table.Clear();
        Assert.IsFalse(table.Contains(0));
        Assert.AreEqual(3, table.GetOrCreate(0, 3), "비운 뒤에는 새로 정한다");
    }

    [Test]
    public void SameRegionSeed_StillGivesEachPlayerTheirOwnSeed()
    {
        int regionSeed = new RegionSeedTable().GetOrCreate(1, 12345);

        Assert.AreNotEqual(HallucinationSeeds.ForPlayer(regionSeed, 1), HallucinationSeeds.ForPlayer(regionSeed, 2));
    }
}
