// =============================================================================
// ExileVoteCountTag.cs
// 역할: 추방 투표 중 동료 머리 위에 "받은 표 수"를 띄운다 (마피아 게임처럼 숫자만 실시간으로).
//       누가 냈는지는 나오지 않는다. 숫자가 바뀌는 순간을 보고 "방금 누가 표를 옮겼지?"를 추리하게 한다.
// 붙이는 곳: 네트워크 대원 프리팹 NetworkCrewAvatar의 VoteCountTag (ExileVoteBuilder가 만든다).
//            남의 대원에서만 켜진다 (내 머리 위는 내가 못 보니 투표 띠에 "나에게 N표"로 적는다).
//
// 왜 머리 위 숫자인가: "대원 3: 2표" 같은 목록은 대원 3이 누구인지 헷갈린다. 사람 위에 바로 뜨면 틀릴 일이 없다.
// 성능: 표 수가 바뀔 때만 글자를 바꾼다. 숫자가 보이는 동안만 LateUpdate로 카메라 쪽을 본다 (평소에는 꺼 둔다).
// =============================================================================
using UnityEngine;
using UnityEngine.UI;

public class ExileVoteCountTag : MonoBehaviour
{
    [SerializeField, Tooltip("켜고 끌 표 수 판 (월드 캔버스). 처음에는 꺼 둔다")]
    private GameObject tagRoot;

    [SerializeField, Tooltip("표 수 글자")]
    private Text countText;

    private ExileVoteAuthority authority;
    private ulong ownerClientId;
    private Transform cameraTransform;
    private int shownCount = -1;

    private void Awake()
    {
        enabled = false; // 숫자가 보일 때만 LateUpdate를 돌린다
        SetVisible(false);
    }

    /// <summary>대원이 네트워크에 생길 때 통로가 부른다. 남의 대원일 때만 표 수를 듣는다.</summary>
    public void Setup(ExileVoteAuthority voteAuthority, ulong clientId, bool remote)
    {
        Unsubscribe();
        authority = remote ? voteAuthority : null;
        ownerClientId = clientId;
        if (authority != null)
        {
            authority.CountsChanged += Refresh;
            Refresh();
        }
    }

    private void OnDestroy()
    {
        Unsubscribe();
    }

    private void Unsubscribe()
    {
        if (authority != null)
        {
            authority.CountsChanged -= Refresh;
        }
    }

    private void Refresh()
    {
        int count = authority != null ? authority.GetVotesAgainst(ownerClientId) : 0;
        if (count == shownCount)
        {
            return;
        }
        shownCount = count;
        bool visible = count > 0;
        if (visible && countText != null)
        {
            countText.text = string.Format(Localization.Get("exile.tag.votes"), count); // 표가 바뀔 때만 (투표당 몇 번)
        }
        SetVisible(visible);
        enabled = visible;
        if (visible && cameraTransform == null && Camera.main != null)
        {
            cameraTransform = Camera.main.transform; // 처음 보일 때 한 번만 찾는다
        }
    }

    // 판이 늘 카메라를 보게 돌린다 (뒤에서 봐도 숫자가 뒤집혀 보이지 않게)
    private void LateUpdate()
    {
        if (cameraTransform == null || tagRoot == null)
        {
            return;
        }
        tagRoot.transform.rotation = Quaternion.LookRotation(tagRoot.transform.position - cameraTransform.position, Vector3.up);
    }

    private void SetVisible(bool visible)
    {
        if (tagRoot != null && tagRoot.activeSelf != visible)
        {
            tagRoot.SetActive(visible);
        }
    }
}
