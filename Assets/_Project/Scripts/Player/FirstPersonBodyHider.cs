// =============================================================================
// FirstPersonBodyHider.cs
// 역할: 1인칭에서 "내 눈 앞을 가리는" 내 캐릭터 조각(머리, 모자, 가면, 배낭, 어깨 망토, 목도리)을 화면에서 숨긴다.
//       숨긴 조각도 그림자는 계속 드리운다. 그래서 땅에 비친 내 그림자는 온전한 대원 모양이다.
//       몸통·팔·다리는 그대로 두어, 아래를 내려다보면 내 몸과 장화가, 물건을 들면 내 손이 보인다.
// 붙이는 곳: 내가 조종하는 플레이어 아래 "Visual" 오브젝트. (TestMapBuilder가 붙인다)
//            다른 사람 캐릭터(NetworkCrewAvatar 프리팹)에는 붙이지 않는다. 남에게는 전체 모습이 보여야 하니까.
//
// 왜 시작할 때 한 번만 하나:
//   조각을 숨기는 설정은 한 번 바꾸면 계속 유지된다. 매 프레임 할 일이 없어서 Update를 쓰지 않는다 (성능).
//   쓰러져서 몸이 땅에 남으면(CrewGhostForm) SetHidden(false)로 다시 다 보이게 한다.
// =============================================================================
using UnityEngine;
using UnityEngine.Rendering;

public class FirstPersonBodyHider : MonoBehaviour
{
    [SerializeField, Tooltip("1인칭에서 숨길 조각들 (자식까지 모두 숨긴다). 예: Head, Backpack, ShoulderCape, Scarf")]
    private Transform[] hiddenParts;

    // 숨긴 조각과 원래 그림자 설정. 쓰러져 몸을 떠나면(유령) 남겨진 몸을 온전히 다시 보여 줘야 해서 기억해 둔다.
    private Renderer[] renderers;
    private ShadowCastingMode[] originalModes;
    private bool isHidden;

    private void Start()
    {
        // 시작할 때 한 번만 모은다 (List와 배열 할당은 이때 한 번뿐).
        var collected = new System.Collections.Generic.List<Renderer>();
        for (int i = 0; i < hiddenParts.Length; i++)
        {
            if (hiddenParts[i] != null)
            {
                collected.AddRange(hiddenParts[i].GetComponentsInChildren<Renderer>(true));
            }
        }
        renderers = collected.ToArray();
        originalModes = new ShadowCastingMode[renderers.Length];
        for (int r = 0; r < renderers.Length; r++)
        {
            originalModes[r] = renderers[r].shadowCastingMode;
        }
        SetHidden(true);
    }

    /// <summary>
    /// true: 1인칭에서 가리는 조각을 숨긴다 (그림자는 남김). false: 원래대로 다 보이게 한다.
    /// 쓰러져서 몸이 땅에 남을 때(CrewGhostForm) false, 다시 살아나면 true.
    /// </summary>
    public void SetHidden(bool hidden)
    {
        if (renderers == null || hidden == isHidden)
        {
            return;
        }
        isHidden = hidden;
        for (int r = 0; r < renderers.Length; r++)
        {
            Renderer renderer = renderers[r];
            if (renderer == null)
            {
                continue;
            }
            if (!hidden)
            {
                renderer.enabled = true;
                renderer.shadowCastingMode = originalModes[r];
            }
            else if (originalModes[r] == ShadowCastingMode.Off)
            {
                // 원래 그림자도 안 그리던 작은 조각(끈, 무늬)은 아예 끈다. 그리는 비용이 0이 된다.
                renderer.enabled = false;
            }
            else
            {
                // ShadowsOnly: 화면에는 안 보이고 그림자만 그린다.
                renderer.shadowCastingMode = ShadowCastingMode.ShadowsOnly;
            }
        }
    }
}
