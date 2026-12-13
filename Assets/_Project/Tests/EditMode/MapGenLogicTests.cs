// =============================================================================
// MapGenLogicTests.cs
// 역할: 맵 씨앗(MapSeed)과 보호 구역(ProtectedZoneSet) 규칙을 확인한다.
// 실행: Window(창) → General(일반) → Test Runner(테스트 실행기) → EditMode → Run All(모두 실행)
// =============================================================================
using NUnit.Framework;

public class MapGenLogicTests
{
    [Test]
    public void SameSeedAndStage_GivesSameSequence()
    {
        System.Random a = new MapSeed(1234).Stream("canyon/rocks");
        System.Random b = new MapSeed(1234).Stream("canyon/rocks");
        for (int i = 0; i < 20; i++)
        {
            Assert.AreEqual(a.Next(), b.Next());
        }
    }

    [Test]
    public void DifferentStages_GiveDifferentSequences()
    {
        MapSeed seed = new MapSeed(1234);
        Assert.AreNotEqual(seed.StreamSeed("canyon/rocks"), seed.StreamSeed("canyon/trees"));
    }

    [Test]
    public void DifferentSeeds_GiveDifferentStreams()
    {
        Assert.AreNotEqual(new MapSeed(1).StreamSeed("rocks"), new MapSeed(2).StreamSeed("rocks"));
    }

    [Test]
    public void Circle_BlocksInsideAndNearbyObject()
    {
        ProtectedZoneSet zones = new ProtectedZoneSet();
        zones.AddCircle(10f, 10f, 2f, "출구");
        Assert.IsTrue(zones.Blocks(11f, 10f, 0f, out string label));
        Assert.AreEqual("출구", label);
        Assert.IsTrue(zones.Blocks(12.5f, 10f, 1f, out _), "반지름 1m 바위는 가장자리에 닿는다");
        Assert.IsFalse(zones.Blocks(14f, 10f, 1f, out _));
    }

    [Test]
    public void Path_BlocksAlongEverySegment()
    {
        ProtectedZoneSet zones = new ProtectedZoneSet();
        zones.AddPath(new[] { 0f, 0f, 0f, 10f, 10f, 10f }, 1.5f, "길");
        Assert.AreEqual(2, zones.SegmentCount);
        Assert.IsTrue(zones.Blocks(1f, 5f, 0f, out _), "첫 구간 옆 1m");
        Assert.IsTrue(zones.Blocks(5f, 11f, 0f, out _), "둘째 구간 옆 1m");
        Assert.IsFalse(zones.Blocks(5f, 5f, 0f, out _), "두 구간 사이 빈 땅");
        Assert.IsFalse(zones.Blocks(0f, -3f, 0f, out _), "길 끝 너머");
    }
}
