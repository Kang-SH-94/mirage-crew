// =============================================================================
// FirstPersonBodyHider.cs
// 역할: 1인칭에서 내 눈 앞을 가릴 수 있는 내 캐릭터 조각(윗몸 전체: 몸통, 머리, 배낭, 목도리, 팔)을 화면에서 숨긴다.
//       숨긴 조각도 그림자는 계속 드리운다. 그래서 땅에 비친 내 그림자는 온전한 대원 모양이다.
//       다리는 그대로 두어 아래를 내려다보면 장화가 보이고, 손은 카메라에 붙은 FirstPersonHands가 보여 준다.
//       (상자 열기처럼 몸을 숙이는 동작에서 몸통·배낭이 카메라 앞으로 튀어나와서 윗몸을 통째로 숨기게 바꿨다.)
// 붙이는 곳: 내가 조종하는 플레이어 아래 "Visual" 오브젝트. (TestMapBuilder가 붙인다)
//            다른 사람 캐릭터(NetworkCrewAvatar 프리팹)에는 붙이지 않는다. 남에게는 전체 모습이 보여야 하니까.
//
// 왜 시작할 때 한 번만 하나:
//   조각을 숨기는 설정은 한 번 바꾸면 계속 유지된다. 매 프레임 할 일이 없어서 Update를 쓰지 않는다 (성능).
//   개발용 3인칭 보기(F1, PlayerCameraController)를 켜고 끌 때, 그리고 쓰러져 몸이 땅에 남을 때(CrewGhostForm)
//   SetHidden을 다시 부른다.
// =============================================================================
using UnityEngine;
using UnityEngine.Rendering;

public class FirstPersonBodyHider : MonoBehaviour
{
    [SerializeField, Tooltip("1인칭에서 숨길 조각들 (자식까지 모두 숨긴다). 예: UpperBody")]
    private Transform[] hiddenParts;

    // 숨긴 조각과 원래 그림자 설정. 개발용 3인칭 보기(F1)에서 잠깐 되돌릴 때 쓴다.
    private Renderer[] hiddenRenderers;
    private ShadowCastingMode[] originalModes;
    private bool isHidden;

    private void Start()
    {
        // 시작할 때 한 번만 모은다. GetComponentsInChildren과 List의 메모리 할당은 이때 한 번뿐이라 괜찮다.
        System.Collections.Generic.List<Renderer> found = new System.Collections.Generic.List<Renderer>();
        for (int i = 0; i < hiddenParts.Length; i++)
        {
            if (hiddenParts[i] != null)
            {
                found.AddRange(hiddenParts[i].GetComponentsInChildren<Renderer>(true));
            }
        }
        hiddenRenderers = found.ToArray();
        originalModes = new ShadowCastingMode[hiddenRenderers.Length];
        for (int r = 0; r < hiddenRenderers.Length; r++)
        {
            originalModes[r] = hiddenRenderers[r].shadowCastingMode;
        }
        SetHidden(true);
    }

    /// <summary>
    /// true: 1인칭처럼 숨기고 그림자만 남긴다. false: 원래대로 다 보인다 (개발용 3인칭 보기).
    /// </summary>
    public void SetHidden(bool hide)
    {
        if (hiddenRenderers == null || hide == isHidden)
        {
            return;
        }
        isHidden = hide;
        for (int r = 0; r < hiddenRenderers.Length; r++)
        {
            Renderer renderer = hiddenRenderers[r];
            if (originalModes[r] == ShadowCastingMode.Off)
            {
                // 원래 그림자도 안 그리던 작은 조각(끈, 무늬)은 아예 끈다. 그리는 비용이 0이 된다.
                renderer.enabled = !hide;
            }
            else
            {
                // ShadowsOnly: 화면에는 안 보이고 그림자만 그린다.
                renderer.shadowCastingMode = hide ? ShadowCastingMode.ShadowsOnly : originalModes[r];
            }
        }
    }
}
