// =============================================================================
// CrewAppearance.cs
// 역할: 대원 한 명의 생김새(가면 모양 + 옷 색)를 번호로 고른다.
//       네트워크 대원 프리팹의 Visual에 붙어 있고, MaskCrewCharacterBuilder.BuildWithLooks가 채워 넣는다.
// 사용법: ApplyLook(번호). NetworkCrewAvatar가 접속 번호(OwnerClientId)로 불러서 사람마다 다른 대원이 보이게 한다.
//
// 왜 이렇게 하나: 프리팹은 하나뿐이라 모든 사람이 같은 모습으로 나온다.
//   가면은 모양마다 미리 만들어 두고 하나만 켜고, 옷은 머티리얼만 갈아 끼운다 (메시를 새로 만들지 않아 빠르다).
// =============================================================================
using UnityEngine;

public class CrewAppearance : MonoBehaviour
{
    [Header("얼굴 (생김새마다 하나, 같은 순서)")]
    [SerializeField, Tooltip("생김새별 얼굴 묶음(가면·무늬). 고른 번호만 켜진다")]
    private GameObject[] faceVariants;

    [Header("색을 바꿀 조각 (빌더가 자동으로 채움)")]
    [SerializeField] private Renderer[] coatRenderers;
    [SerializeField] private Renderer[] markRenderers;
    [SerializeField] private Renderer[] wrapRenderers;
    [SerializeField] private Renderer[] patchRenderers;
    [SerializeField] private Renderer[] bedrollRenderers;

    [Header("생김새별 머티리얼 (얼굴과 같은 순서)")]
    [SerializeField] private Material[] coatByLook;
    [SerializeField] private Material[] markByLook;
    [SerializeField] private Material[] wrapByLook;
    [SerializeField] private Material[] patchByLook;
    [SerializeField] private Material[] bedrollByLook;

    /// <summary>고를 수 있는 생김새 수</summary>
    public int LookCount => faceVariants != null ? faceVariants.Length : 0;

    /// <summary>지금 고른 생김새 번호. 유령 모양(CrewGhostForm)이 같은 가면을 쓰도록 따라 읽는다.</summary>
    public int CurrentLook { get; private set; }

    /// <summary>생김새를 번호로 고른다. 번호가 수보다 크면 돌아가며 쓴다 (5번째 사람 = 1번 생김새).</summary>
    public void ApplyLook(int index)
    {
        int count = LookCount;
        if (count == 0)
        {
            return;
        }
        index = ((index % count) + count) % count; // 음수가 들어와도 0 ~ count-1
        CurrentLook = index;

        for (int i = 0; i < count; i++)
        {
            if (faceVariants[i] != null)
            {
                faceVariants[i].SetActive(i == index);
            }
        }
        SetMaterial(coatRenderers, coatByLook, index);
        SetMaterial(markRenderers, markByLook, index);
        SetMaterial(wrapRenderers, wrapByLook, index);
        SetMaterial(patchRenderers, patchByLook, index);
        SetMaterial(bedrollRenderers, bedrollByLook, index);
    }

    // sharedMaterial을 바꾼다: 새 머티리얼 복사본을 만들지 않아 메모리를 아낀다.
    private static void SetMaterial(Renderer[] renderers, Material[] byLook, int index)
    {
        if (renderers == null || byLook == null || index >= byLook.Length)
        {
            return;
        }
        Material material = byLook[index];
        for (int i = 0; i < renderers.Length; i++)
        {
            if (renderers[i] != null)
            {
                renderers[i].sharedMaterial = material;
            }
        }
    }
}
