// =============================================================================
// HallucinationViewData.cs
// 역할: 서버 역할(HallucinationAuthority)이 화면 쪽(HallucinationView)에 보내는 "보여 줄 목록".
// 붙이는 곳: 어디에도 붙이지 않는다. 데이터 묶음이다.
//
// 여기에는 "이 플레이어가 환각에 걸렸다"는 값이 없다. 그리고 각 물체에 "가짜"라는 표시도 없다.
//   - hiddenTrapIds: 이 플레이어 화면에서 그리지 않을 진짜 함정 번호
//   - sightings: 이 플레이어 화면에만 추가로 그릴 물체 (종류, 위치, 번호)
// 멀티플레이를 붙이면 이 묶음이 네트워크로 그 플레이어에게만 간다. (CLAUDE.md 7번)
// =============================================================================
using System.Collections.Generic;
using UnityEngine;

// 화면에 그릴 물체의 종류. "가짜 함정"이 아니라 그냥 "함정"이다. 진짜인지는 서버만 안다.
public enum SightingKind
{
    Trap = 0,
    Treasure = 1,
    Fence = 2,    // 길을 막는 울타리 (몸으로 밀고 들어가면 신기루처럼 사라진다)
}

// 화면 쪽에서 물체를 만졌을 때 서버가 돌려주는 결과.
public enum SightingTouchResult
{
    Nothing = 0,    // 아무 일 없음 (이미 처리됐거나 모르는 번호)
    Dispel = 1,     // 신기루였다: 천천히 사라지게 한다 (가짜 함정)
    MirageTrap = 2, // 신기루 함정이었다: 모래로 부서지며 만진 사람이 다친다 (가짜 보물).
                    // 피해는 서버 역할이 이미 줬고, 화면 쪽은 부서지는 연출만 한다.
    SecretTreasure = 3, // 진짜였다: 환각자 눈에만 보이던 숨은 보물. 골드는 서버 역할이 이미 줬고, 화면 쪽은 줍는 연출만 한다.
}

// struct: 작은 값 묶음. class와 달리 목록에 넣고 빼도 가비지(메모리 청소 대상)가 생기지 않는다.
public struct Sighting
{
    public int id;
    public SightingKind kind;
    public Vector3 position;
    public float yawDegrees; // 위에서 본 회전 각도 (도)

    public Sighting(int id, SightingKind kind, Vector3 position, float yawDegrees)
    {
        this.id = id;
        this.kind = kind;
        this.position = position;
        this.yawDegrees = yawDegrees;
    }
}

public class HallucinationViewData
{
    public readonly List<int> hiddenTrapIds = new List<int>(8);
    public readonly List<Sighting> sightings = new List<Sighting>(8);

    // 오래 머문 지역(RegionLingerPressure)에서 쓰는 "덧붙이기" 소식:
    //   additive = true면 지금 화면을 지우지 않고 sightings를 더하고, removedSightingIds를 땅속으로 가라앉힌다.
    //   deepenLevel > 0이면 "신기루가 짙어졌다" 안내를 띄운다. 모두에게 같은 때 오므로(가짜가 안 늘어난 사람에게도)
    //   이 소식만으로는 내 눈에 무엇이 늘었는지 알 수 없다.
    public bool additive;
    public byte deepenLevel;
    public readonly List<int> removedSightingIds = new List<int>(4);

    // 지역마다 새로 만들지 않고 비워서 다시 쓴다.
    public void Clear()
    {
        hiddenTrapIds.Clear();
        sightings.Clear();
        removedSightingIds.Clear();
        additive = false;
        deepenLevel = 0;
    }
}
