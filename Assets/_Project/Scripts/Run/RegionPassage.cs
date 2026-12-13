// =============================================================================
// RegionPassage.cs
// 역할: 지역과 캠프를 잇는 "통로". 이 PC의 플레이어가 통로 입구(Trigger)에 들어오면
//       화면을 잠깐 까맣게 하고 건너편 도착 자리로 옮긴다. 도착한 곳의 분위기(빛·안개·랜턴)도 바꾼다.
//       예: 협곡 끝 바위 틈 → 캠프 1, 캠프 1의 동굴 입구 → 동굴, 동굴 사다리 위 → 던전 계단 ...
// 붙이는 곳: 통로 입구에 세운 Trigger 상자(BoxCollider, Is Trigger 켬). 원정 맵 빌더가 만든다.
//
// 왜 순간이동인가: 지역들은 한 씬 안에서 멀리 떨어져 있다 (서로 보이지 않게, 지나간 지역은 끈다).
//   실제로 걸어서 잇는 길을 만들면 맵이 커지고 그릴 것이 늘어난다. 동굴 입구·사다리처럼 "들어가는 장면"이
//   자연스러운 곳에 통로를 두면, 짧은 암전만으로 이어진 것처럼 느껴진다.
//
// 멀티플레이: 각자의 PC가 자기 플레이어만 옮긴다 (다른 사람 대원은 PlayerMovement가 없어서 반응하지 않는다).
//   옮긴 위치는 평소처럼 네트워크 대원이 다른 사람에게 보낸다. 숨겨진 정보와는 상관없다.
// =============================================================================
using System;
using UnityEngine;

[RequireComponent(typeof(BoxCollider))]
public class RegionPassage : MonoBehaviour
{
    [SerializeField, Tooltip("건너편 도착 자리. 위치(발밑에서 1.1m 위)와 보는 방향(파란 화살표 = 앞)을 쓴다")]
    private Transform destination;

    [SerializeField, Tooltip("도착하면 입힐 분위기 번호 (RegionLookSwitcher 목록의 번호). -1이면 바꾸지 않는다")]
    private int lookIndexOnArrival = -1;

    [SerializeField, Tooltip("분위기 바꾸기 (빛·안개·하늘·랜턴)")]
    private RegionLookSwitcher lookSwitcher;

    [SerializeField, Tooltip("화면 암전 장막. 비워 두면 암전 없이 바로 옮긴다")]
    private ScreenFader fader;

    [SerializeField, Tooltip("옮기는 동안 걷지 못하게 묶는 초 (암전 시간과 비슷하게)")]
    private float lockSeconds = 0.8f;

    // 사람마다 따로 지역을 넘나드는 원정(RunDirector 개인 이동)에서 "내가 이 지역에 들어갔다"를 알리는 번호.
    // 지역 안으로 들어가는 통로(캠프 출구 → 지역 입구)에만 번호를 넣고, 캠프로 나오는 통로는 -1로 둔다.
    [SerializeField, Tooltip("이 통로로 도착하면 \"들어간 지역\"으로 알릴 번호 (0부터). 지역으로 들어가는 통로만 정한다. -1이면 알리지 않는다")]
    private int regionIndexOnArrival = -1;

    private PlayerMovement traveler;     // 지금 건너가는 중인 이 PC의 플레이어
    private PlayerCameraController view; // 도착한 뒤 보는 방향을 맞춘다
    private Action moveTravelerAction;   // 장막에 넘길 할 일. 한 번만 만들어 두고 계속 쓴다 (가비지 방지)

    public Transform Destination => destination;

    /// <summary>
    /// 이 PC의 내가 지역에 들어갔다 (넘겨주는 값: 지역 번호). 판 진행(RunDirector)이 듣고 방장에게 알린다.
    /// 받는 쪽이 없으면 아무 일도 안 일어난다 (시험 맵, 지역 따로 넘나들기를 끈 원정 맵).
    /// </summary>
    public static event Action<int> LocalRegionEntered;

    private void Awake()
    {
        moveTravelerAction = MoveTraveler;
        GetComponent<BoxCollider>().isTrigger = true;
    }

    private void OnTriggerEnter(Collider other)
    {
        if (traveler != null || destination == null)
        {
            return; // 이미 옮기는 중
        }
        if (!other.TryGetComponent(out PlayerMovement movement))
        {
            return; // 이 PC의 플레이어가 아니다
        }
        if (other.TryGetComponent(out PlayerHealth health) && health.IsDead && !health.IsGhost)
        {
            return; // 쓰러지는 중(유령이 되기 전)에 굴러 들어온 경우는 옮기지 않는다. 유령은 지나갈 수 있다 (팀을 따라간다)
        }
        if (fader != null && fader.IsBusy)
        {
            return; // 다른 통로의 암전이 아직 끝나지 않았다
        }

        traveler = movement;
        AudioDirector.PlaySfx2D(SfxNames.PassageWhoosh, 0.7f);
        traveler.Immobilize(lockSeconds); // 어두워지는 동안 다시 걸어 나가지 않게
        if (fader != null)
        {
            fader.FadeThroughBlack(moveTravelerAction);
        }
        else
        {
            MoveTraveler();
        }
    }

    // 화면이 까매진 순간 불린다: 옮기고, 방향을 맞추고, 분위기를 바꾼다.
    private void MoveTraveler()
    {
        if (traveler == null)
        {
            return;
        }
        traveler.TeleportTo(destination.position);
        float yaw = destination.eulerAngles.y;
        traveler.transform.rotation = Quaternion.Euler(0f, yaw, 0f);

        if (view == null && Camera.main != null)
        {
            Camera.main.TryGetComponent(out view); // 통로를 처음 지날 때 한 번만 찾는다
        }
        if (view != null)
        {
            view.SnapView(yaw);
        }
        if (lookSwitcher != null && lookIndexOnArrival >= 0)
        {
            lookSwitcher.Apply(lookIndexOnArrival); // 이미 그 분위기면 아무 일도 하지 않는다
        }
        traveler = null;
        if (regionIndexOnArrival >= 0)
        {
            LocalRegionEntered?.Invoke(regionIndexOnArrival);
        }
    }

    // Scene 창에서 통로와 도착 자리를 잇는 선을 보여 준다 (게임 화면과 빌드에는 그려지지 않는다)
    private void OnDrawGizmosSelected()
    {
        if (destination == null)
        {
            return;
        }
        Gizmos.color = Color.cyan;
        Gizmos.DrawLine(transform.position, destination.position);
        Gizmos.DrawWireSphere(destination.position, 0.5f);
    }
}
