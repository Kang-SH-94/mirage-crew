// =============================================================================
// UnityShims.cs  (자동 검사용, Unity 밖에서만 쓰인다)
// 역할: 검사에 쓰는 Unity DLL(2021 버전)에는 없고 Unity 6.7에만 있는 표시(attribute)를 빈 껍데기로 채운다.
// 왜: 규칙 코드가 Unity 6 전용 표시를 붙이고 있으면 옛 DLL로는 컴파일이 안 된다. 표시는 동작에 영향이 없어서
//     이름만 맞춰 주면 된다. 새 Unity 6 전용 표시를 Logic 코드에 붙였다면 여기에 한 줄 추가한다.
// 이 파일은 Assets 밖에 있어서 실제 게임에는 들어가지 않는다.
// =============================================================================
namespace Unity.Scripting.LifecycleManagement
{
    [System.AttributeUsage(System.AttributeTargets.All)]
    public class NoAutoStaticsCleanupAttribute : System.Attribute { }
}
