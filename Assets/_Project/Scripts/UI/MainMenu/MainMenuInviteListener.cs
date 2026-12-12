// =============================================================================
// MainMenuInviteListener.cs
// 역할: 메인화면에 있는 동안 Steam 친구가 보낸 초대를 수락하거나 친구 목록에서 "게임 참가"를 누르면,
//       게임을 불러오면서 그 방에 바로 들어가게 한다.
// 붙이는 곳: 메인화면 씬의 MainMenu 오브젝트 (MainMenuBuilder가 붙인다).
//
// 게임 씬에 있을 때의 초대는 SteamLobbyService가 따로 처리한다. 이 스크립트는 메인화면에서만 필요하다.
// =============================================================================
using Steamworks;
using Steamworks.Data;
using UnityEngine;

public class MainMenuInviteListener : MonoBehaviour
{
    [SerializeField, Tooltip("초대를 받으면 게임 시작을 맡길 메인화면 담당")]
    private MainMenuController controller;

    private void OnEnable()
    {
        SteamFriends.OnGameLobbyJoinRequested += HandleLobbyJoinRequested;
    }

    private void OnDisable()
    {
        SteamFriends.OnGameLobbyJoinRequested -= HandleLobbyJoinRequested;
    }

    private void HandleLobbyJoinRequested(Lobby lobby, SteamId friendId)
    {
        controller.JoinFromInvite(lobby.Id);
    }
}
