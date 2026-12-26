// =============================================================================
// CrewBody.cs  (엔진 없는 상수)
// 역할: 대원 몸 크기(키, 반지름)와 머리 위 여유를 한곳에 모은다. 구조물(망루 차양, 문, 굴 천장)과
//       자동 검사(ProtectedZoneCheck, HeadroomCheck)가 모두 이 값으로 높이를 정한다.
// 붙이는 곳: 어디에도 붙이지 않는다 (상수 모음).
//
// 왜 만들었나 (2026-12-13 테스트: "구조물의 천이 너무 낮아서 캐릭터가 관통해. 캐릭터 키를 기준으로 재설정해"):
//   구조물마다 높이를 따로 적어 두면 캐릭터 키가 바뀔 때(2.0 → 2.2m, 앞으로 1.8m 검토) 일부만 바뀌고 나머지는 머리를 뚫는다.
// =============================================================================
public static class CrewBody
{
    /// <summary>대원 충돌체 키(미터, 발바닥부터 후드 꼭대기). 캐릭터 키를 바꾸면 이 값 하나만 바꾼다.</summary>
    public const float Height = 2.2f;

    /// <summary>대원 충돌체 반지름(미터).</summary>
    public const float Radius = 0.5f;

    /// <summary>머리 위 여유(미터). 걷는 흔들림·착지 출렁임에도 머리가 천장을 스치지 않게.</summary>
    public const float HeadClearance = 0.3f;

    /// <summary>서서 걸어 지나가는 곳의 천장·덮개 아랫면이 바닥에서 이만큼은 떨어져야 한다.</summary>
    public const float MinHeadroom = Height + HeadClearance;
}
