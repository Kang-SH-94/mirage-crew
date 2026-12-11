// =============================================================================
// ICrewMotionSource.cs
// 역할: "이 대원이 지금 얼마나 빨리 움직이고, 땅에 서 있는지"를 알려 주는 약속(인터페이스).
// 붙이는 곳: 어디에도 붙이지 않는다. 아래 두 스크립트가 이 약속을 지킨다.
//   - PlayerMovement      : 내가 조종하는 캐릭터 (키보드 입력으로 움직인 값)
//   - NetworkCrewAvatar   : 다른 사람 캐릭터 (네트워크로 받은 값)
//
// 왜 필요한가:
//   팔다리를 흔드는 CharacterLimbAnimator는 "속도와 땅에 있는지"만 알면 된다.
//   이 약속을 거치면 내 캐릭터와 다른 사람 캐릭터가 같은 팔다리 코드를 그대로 쓸 수 있다.
//
// 인터페이스(interface)란: "이런 값을 꼭 갖고 있겠다"는 목록만 적은 것. 내용(계산)은 없다.
//   클래스 이름 뒤에 ", ICrewMotionSource"를 붙이면 그 클래스는 아래 네 값을 꼭 만들어야 한다.
// =============================================================================
public interface ICrewMotionSource
{
    /// <summary>바닥 방향 이동 속도 (초당 미터)</summary>
    float HorizontalSpeed { get; }

    /// <summary>땅에 서 있으면 true, 공중이면 false</summary>
    bool IsGrounded { get; }

    /// <summary>걷기 속도. 팔다리가 "걷기 자세"가 되는 기준</summary>
    float WalkSpeed { get; }

    /// <summary>달리기 속도. 팔다리가 "달리기 자세"가 되는 기준</summary>
    float SprintSpeed { get; }
}
