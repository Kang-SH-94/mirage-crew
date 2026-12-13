// =============================================================================
// HitStyle.cs
// 역할: "어떻게 맞았는지" 종류. 맞는 종류마다 캐릭터의 움찔 자세(CharacterHitReaction)가 달라진다.
// 붙이는 곳: 붙이지 않는다 (다른 스크립트가 쓰는 종류 목록과 도움 함수).
//
// 왜 필요한가: 테스트에서 "맞으면 다 뒤로 물러나기만 한다"는 피드백이 있었다.
//   가시는 발밑에서 솟으니 펄쩍, 통나무는 옆으로 크게 꺾임, 독침은 따끔하게 움츠리기처럼
//   맞는 방식에 맞는 자세를 보여 줘야 뒤에서 봐도 무슨 일이 났는지 알 수 있다 (CLAUDE.md 11번).
// =============================================================================

/// <summary>맞는 방식. 화면 효과(자세)만 바꾸고, 피해량 계산에는 쓰지 않는다.</summary>
public enum HitStyle
{
    Push = 0,        // 기본: 맞은 반대쪽으로 젖혀짐 (방향을 모르는 피해)
    PopUp = 1,       // 발밑에서 솟아 찌름: 펄쩍 뛰며 다리를 움츠리고 팔을 위로 (가시 발판)
    HeavySwing = 2,  // 크게 옆으로 얻어맞음: 몸이 크게 옆으로 꺾이고 한 발이 들림 (흔들 통나무)
    Sting = 3,       // 작고 따끔함: 어깨를 움츠리고 맞은 쪽으로 몸을 비틀며 손으로 감쌈 (독침)
    HardLanding = 4, // 떨어져서 쿵: 몸이 납작 눌리고 다리가 벌어지고 팔이 땅을 짚듯 퍼짐
                     // (구덩이 바닥 착지, 올가미에 매달렸다 떨어짐. 피해가 "착지하는 순간" 들어가는 함정)
}

/// <summary>HitStyle 도움 함수. static class = 오브젝트 없이 바로 부르는 함수 모음.</summary>
public static class HitStyleUtility
{
    /// <summary>함정 종류에 맞는 맞는 방식을 돌려준다. 새 함정을 추가하면 여기에 한 줄 더한다.</summary>
    public static HitStyle FromTrapKind(TrapKind kind)
    {
        switch (kind)
        {
            case TrapKind.SpikePlate: return HitStyle.PopUp;
            case TrapKind.Snare: return HitStyle.HardLanding; // 피해는 매달렸다가 떨어져 착지할 때 들어간다
            case TrapKind.SwingingLog: return HitStyle.HeavySwing;
            case TrapKind.DartRock: return HitStyle.Sting;
            case TrapKind.Pitfall: return HitStyle.HardLanding; // 구덩이 바닥에 떨어지는 순간
            case TrapKind.JawTrap: return HitStyle.Sting;        // 발목을 물림: 움츠리기
            case TrapKind.RollingBoulder: return HitStyle.HeavySwing; // 옆에서 크게 받힘
            case TrapKind.SporePuff: return HitStyle.Sting;      // 기침하며 움츠리기
            case TrapKind.SpearWall: return HitStyle.HeavySwing; // 옆 벽에서 찔림
            default: return HitStyle.Push;
        }
    }
}
