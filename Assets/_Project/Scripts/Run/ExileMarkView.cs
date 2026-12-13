// =============================================================================
// ExileMarkView.cs
// 역할: 추방된 대원("길 잃은 자")의 두건 뒤에 씌우는 해진 검은 천을 켜고 끈다.
//       남의 화면에서 "저 사람은 추방됐다"를 멀리서도, 뒤에서도 알아보게 한다 (모두가 투표로 정한 공개 정보).
// 붙이는 곳: 네트워크 대원 프리팹의 Visual/UpperBody/Head/ExileMark (NetworkSetupBuilder가 만든다).
//            켜고 끄는 일은 같은 대원의 ExileVoteNetworkChannel이 한다.
// 성능: Update가 없다. 상태가 바뀔 때 SetActive 한 번.
// =============================================================================
using UnityEngine;

public class ExileMarkView : MonoBehaviour
{
    [SerializeField, Tooltip("켜고 끌 천 묶음 (처음에는 꺼 둔다)")]
    private GameObject shroud;

    public void SetVisible(bool visible)
    {
        if (shroud != null && shroud.activeSelf != visible)
        {
            shroud.SetActive(visible);
        }
    }
}
