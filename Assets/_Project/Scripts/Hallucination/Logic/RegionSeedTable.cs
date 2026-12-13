// =============================================================================
// RegionSeedTable.cs
// 역할: 지역마다 "환각을 정하는 씨앗"을 한 번만 정해 두는 표. 사람마다 따로 지역을 넘나드는 원정에서 쓴다.
//   같은 지역에는 누가 먼저 들어오든 같은 씨앗이 쓰인다 (그 지역의 후보 자리와 짝이 맞고, 늦게 들어온 사람도 같은 지역을 본다).
//   누가 환각에 걸릴지는 씨앗에 사람 번호를 섞어서(HallucinationSeeds.ForPlayer) 사람마다 따로 정해진다.
// 붙이는 곳: 붙이지 않는다. HallucinationAuthority(방장·혼자 PC)가 하나 들고 있다.
// 왜 엔진 없는 클래스인가: "같은 지역은 같은 씨앗" 규칙을 자동 테스트로 지키려고 (CLAUDE.md 12번).
// 숨은 정보: 씨앗은 서버(방장 PC)만 안다. 참가자에게는 자기 몫의 결과 목록만 간다.
// =============================================================================
using System.Collections.Generic;

public class RegionSeedTable
{
    private readonly Dictionary<int, int> seedByRegion = new Dictionary<int, int>(8);

    /// <summary>이 지역의 씨앗. 아직 없으면 newSeed를 그 지역 씨앗으로 정하고 돌려준다.</summary>
    public int GetOrCreate(int region, int newSeed)
    {
        if (seedByRegion.TryGetValue(region, out int existing))
        {
            return existing;
        }
        seedByRegion.Add(region, newSeed);
        return newSeed;
    }

    /// <summary>이 지역의 씨앗을 정해진 값으로 적는다 (모두가 같이 새 지역을 시작할 때).</summary>
    public void Set(int region, int seed)
    {
        seedByRegion[region] = seed;
    }

    /// <summary>새 판이나 새 지역 시작 때 모두 비운다.</summary>
    public void Clear()
    {
        seedByRegion.Clear();
    }

    public bool Contains(int region)
    {
        return seedByRegion.ContainsKey(region);
    }
}
