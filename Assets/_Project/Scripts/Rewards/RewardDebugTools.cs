// =============================================================================
// RewardDebugTools.cs  (개발용)
// 역할: 테스트할 때 F11을 누르면 "판이 끝났다"고 치고 결과 화면을 띄운다. 한 번 더 누르면 닫는다.
//       아직 탈출 기능이 없어서 결과 화면을 볼 방법이 이것뿐이다.
// 붙이는 곳: 씬의 RewardSystem 오브젝트 (맵 빌더가 붙인다).
//
// 멀티: 방장 PC에서 누르면 모든 사람에게 결과가 뜬다. 참가자 PC에서는 판을 끝낼 수 없다 (열린 결과 닫기만).
// 정식 빌드에서는 DevTools.Enabled가 막는다. 다른 개발용 키: F7~F10 (환각, 함정 이름표).
// =============================================================================
using UnityEngine;
using UnityEngine.InputSystem;

public class RewardDebugTools : MonoBehaviour
{
    [SerializeField, Tooltip("판 끝내기를 부를 서버 역할")]
    private RewardAuthority authority;

    [SerializeField, Tooltip("결과 화면 (열려 있으면 닫기용)")]
    private RunResultsView resultsView;

    private void Update()
    {
        if (!DevTools.Enabled)
        {
            return;
        }
        Keyboard keyboard = Keyboard.current;
        if (keyboard == null || !keyboard.f11Key.wasPressedThisFrame)
        {
            return;
        }
        if (resultsView != null && resultsView.IsShown)
        {
            resultsView.Hide();
        }
        else
        {
            authority.EndRun();
        }
    }
}
