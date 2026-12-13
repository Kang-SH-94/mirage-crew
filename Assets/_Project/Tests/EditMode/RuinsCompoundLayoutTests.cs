// =============================================================================
// RuinsCompoundLayoutTests.cs
// 역할: 확대 유적 배치도(RuinsCompoundLayout)의 규칙을 지킨다: 문 크기, 압력판 간격, 퍼즐 자리, 계단 칸 높이.
// 실행: Window(창) → General(일반) → Test Runner(테스트 실행기) → EditMode → Run All(모두 실행)
// =============================================================================
using NUnit.Framework;

public class RuinsCompoundLayoutTests
{
    [Test]
    public void AllRooms_AreInsideOuterWall()
    {
        foreach (RuinsCompoundLayout.Room r in RuinsCompoundLayout.Rooms)
        {
            Assert.IsTrue(RuinsCompoundLayout.IsInsideOuterWall(r), r.name + " 이(가) 바깥 담 밖이다");
            Assert.Less(r.x0, r.x1, r.name); Assert.Less(r.z0, r.z1, r.name);
        }
    }

    [Test]
    public void AllDoors_FitTheCrewBody()
    {
        foreach (RuinsCompoundLayout.Door d in RuinsCompoundLayout.Doors)
        {
            Assert.IsTrue(RuinsCompoundLayout.IsDoorBigEnough(d), d.name + " 문이 대원 몸보다 작다");
        }
    }

    [Test]
    public void PressurePlates_AreTooFarApartForOnePerson()
    {
        Assert.GreaterOrEqual(RuinsCompoundLayout.Distance(RuinsCompoundLayout.PlateA, RuinsCompoundLayout.PlateB),
            RuinsCompoundLayout.MinPlateDistance);
    }

    [Test]
    public void PuzzleSpots_AreInsideTheirRooms()
    {
        Assert.IsTrue(RuinsCompoundLayout.IsInRoom("Antechamber", RuinsCompoundLayout.PlateA));
        Assert.IsTrue(RuinsCompoundLayout.IsInRoom("Antechamber", RuinsCompoundLayout.PlateB));
        Assert.IsTrue(RuinsCompoundLayout.IsInRoom("Antechamber", RuinsCompoundLayout.PushStone));
        Assert.IsTrue(RuinsCompoundLayout.IsInRoom("Library", RuinsCompoundLayout.HintTablet));
        Assert.IsTrue(RuinsCompoundLayout.IsInRoom("Crypt", RuinsCompoundLayout.DialShrine));
        Assert.IsTrue(RuinsCompoundLayout.IsInRoom("Crypt", RuinsCompoundLayout.CryptTreasure));
        Assert.IsTrue(RuinsCompoundLayout.IsInRoom("Sanctum", RuinsCompoundLayout.BigTreasure));
    }

    [Test]
    public void Stairs_HaveSmallEnoughRisers()
    {
        int steps = RuinsCompoundLayout.StairStepCount(RuinsCompoundLayout.PlatformFloorY);
        Assert.LessOrEqual(RuinsCompoundLayout.PlatformFloorY / steps, RuinsCompoundLayout.MaxStairRiser + 0.0001f);
        int down = RuinsCompoundLayout.StairStepCount(RuinsCompoundLayout.CryptFloorY);
        Assert.LessOrEqual(-RuinsCompoundLayout.CryptFloorY / down, RuinsCompoundLayout.MaxStairRiser + 0.0001f);
    }

    [Test]
    public void StairRun_IsLongEnoughForTheClimb()
    {
        // 계단 길이 8m로 4.5m를 오르면 기울기 약 29도 (50도 벽 규칙보다 한참 완만)
        float run = RuinsCompoundLayout.StairZ1 - RuinsCompoundLayout.StairZ0;
        Assert.GreaterOrEqual(run / RuinsCompoundLayout.PlatformFloorY, 1.5f);
    }

    [Test]
    public void BuiltAreaDominatesTheCompound()
    {
        Assert.GreaterOrEqual(RuinsCompoundLayout.BuiltFraction(), 0.4f);
    }

    [Test]
    public void LibraryStair_FitsInsideLibraryAndClimbsToItsFloor()
    {
        float run = RuinsCompoundLayout.LibraryStairZ1 - RuinsCompoundLayout.LibraryStairZ0;
        int steps = RuinsCompoundLayout.StairStepCount(RuinsCompoundLayout.PlatformFloorY);
        Assert.GreaterOrEqual(run / steps, 0.3f, "계단 디딤판이 너무 좁다");
        RuinsCompoundLayout.Room library = RuinsCompoundLayout.FindRoom("Library");
        Assert.IsTrue(library.Contains(RuinsCompoundLayout.LibraryStairX0, RuinsCompoundLayout.LibraryStairZ0));
        Assert.IsTrue(library.Contains(RuinsCompoundLayout.LibraryStairX1, RuinsCompoundLayout.LibraryStairZ1));
        // 힌트 비석은 계단 꼭대기보다 북쪽 (계단 구멍 위에 서지 않는다)
        Assert.Greater(RuinsCompoundLayout.HintTablet[1], RuinsCompoundLayout.LibraryStairZ1);
    }
}
