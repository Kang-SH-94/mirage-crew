// =============================================================================
// SteamBootstrap.cs
// 역할: 게임이 켜질 때 Steam에 연결하고, 꺼질 때 연결을 닫는다. Steam이 없으면 조용히 넘어간다.
// 붙이는 곳: 씬의 "NetworkManager" 오브젝트 (맵 빌더가 붙인다).
//
// Steam이 없어도 게임은 돌아가야 한다:
//   Steam 앱이 꺼져 있거나, PC 한 대에서 창 여러 개로 시험할 때는 Steam 연결이 안 될 수 있다.
//   그때는 IsReady가 false가 되고, 혼자 하기와 개발용 IP 접속(F2/F3)은 그대로 쓸 수 있다.
//
// 앱 번호(App ID):
//   아직 우리 게임의 Steam 번호가 없어서, Valve가 개발 시험용으로 열어 둔 480(Spacewar)을 쓴다.
//   Steam에 게임을 등록하면 Inspector의 App Id만 우리 번호로 바꾸면 된다.
//   (480으로 시험하면 Steam 친구 목록에 "Spacewar 하는 중"으로 보인다. 정상이다)
//
// 에디터에서는 바로 연결하지 않는다 (테스트 지적 2026-12-12: "테스트를 종료해도 스팀 창에 Spacewar가 남아 있다"):
//   Steam은 Steam을 켠 "프로그램(프로세스)"이 꺼져야 게임이 끝났다고 본다. 에디터에서 Play를 멈춰도
//   Unity 에디터 프로그램은 계속 켜져 있으므로, Shutdown을 불러도 Unity를 닫을 때까지 "Spacewar 하는 중"이 남는다.
//   (Facepunch.Steamworks 안내서에 적힌 Steam의 원래 동작이라 코드로 지울 수 없다)
//   그래서 에디터에서는 Steam이 꼭 필요할 때(친구와 하기 방 만들기·참가)만 EnsureReady()로 연결한다.
//   혼자 하는 테스트에서는 Steam에 아예 연결하지 않아서 Spacewar가 뜨지 않는다. 만든 게임(빌드)은 예전처럼 켜질 때 연결한다.
// =============================================================================
using System;
using Steamworks;
using UnityEngine;

public class SteamBootstrap : MonoBehaviour
{
    [SerializeField, Tooltip("Steam 앱 번호. 480 = Valve의 개발 시험용 번호. 우리 게임 번호가 나오면 바꾼다")]
    private uint appId = 480;

    [SerializeField, Tooltip("에디터에서 Play할 때도 바로 Steam에 연결할지. 끄면(기본) 친구와 하기를 누를 때만 연결한다. 켜면 Unity를 닫을 때까지 Steam에 Spacewar가 남는다")]
    private bool connectOnStartInEditor = false;

    /// <summary>Steam에 연결되어 Steam 방·초대·중계를 쓸 수 있으면 true</summary>
    public bool IsReady { get; private set; }

    private void Awake()
    {
        // Unity 6.7은 Play를 다시 눌러도 코드를 새로 불러오지 않을 수 있어서, 이전 Play의 Steam 연결이 남아 있을 수 있다.
        // 그때는 이미 연결된 것을 그대로 쓴다 (에디터에서도).
        if (SteamClient.IsValid)
        {
            IsReady = true;
            return;
        }
        if (Application.isEditor && !connectOnStartInEditor)
        {
            return; // 에디터: 친구와 하기를 누를 때 EnsureReady()가 연결한다
        }
        Connect();
    }

    /// <summary>
    /// Steam이 필요한 순간(방 만들기·참가) 부른다. 아직 연결 전이면 지금 연결해 보고, 연결됐으면 true.
    /// </summary>
    public bool EnsureReady()
    {
        if (!IsReady)
        {
            Connect();
        }
        return IsReady;
    }

    private void Connect()
    {
        if (SteamClient.IsValid)
        {
            IsReady = true;
            return;
        }

        try
        {
            // 두 번째 값 false = Steam 알림(콜백)을 우리가 Update에서 직접 처리한다.
            // 그래야 알림이 항상 유니티 메인 흐름에서 처리돼서, 화면·네트워크 코드와 꼬이지 않는다.
            SteamClient.Init(appId, false);
            IsReady = SteamClient.IsValid;
        }
        catch (Exception exception)
        {
            // Steam이 꺼져 있으면 여기로 온다. 오류가 아니라 "Steam 없이 하기"이므로 경고만 남긴다.
            IsReady = false;
            Debug.LogWarning("[SteamBootstrap] Steam에 연결하지 못했습니다. 혼자 하기와 IP 접속은 그대로 됩니다. 이유: " + exception.Message);
        }

        if (IsReady)
        {
            // Steam 중계망(친구 PC에 공유기 설정 없이 붙게 해 주는 Valve 서버) 접속 준비를 미리 시작한다.
            // 미리 해 두면 "방 만들기"를 눌렀을 때 기다리는 시간이 줄어든다. 무료다.
            SteamNetworkingUtils.InitRelayNetworkAccess();
            Debug.Log("[SteamBootstrap] Steam 연결됨: " + SteamClient.Name);
        }
    }

    private void Update()
    {
        if (IsReady)
        {
            // Steam이 보낸 알림(초대 수락, 방 입장 등)을 처리한다. 할 일이 없으면 거의 비용이 없다.
            SteamClient.RunCallbacks();
        }
    }

    private void OnApplicationQuit()
    {
        if (IsReady)
        {
            SteamClient.Shutdown();
            IsReady = false;
        }
    }
}
