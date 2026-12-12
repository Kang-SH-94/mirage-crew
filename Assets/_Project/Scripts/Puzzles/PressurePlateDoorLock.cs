// =============================================================================
// PressurePlateDoorLock.cs
// 역할: 발판 여러 개가 "동시에" 눌리면 돌문을 연다. 유적 입구 문: 두 사람이 서로 떨어진 발판을 같이 밟아야 열린다.
//       혼자 할 때는 근처의 무거운 돌을 밀어 한 발판을 눌러 두고 다른 발판을 밟는다.
// 붙이는 곳: 문 근처 빈 오브젝트 "EntranceLock". 유적 빌더가 만든다.
//
// 성능: 발판 확인은 0.1초마다만 한다 (사람이 느끼기엔 바로 열린다). 문이 열리면 이 스크립트는 꺼진다.
// 멀티플레이: 각 PC가 자기 화면의 발판을 본다 (다른 대원 몸도 발판이 센다). 어느 PC든 둘 다 눌린 것을 보면
//   RuinsPuzzleSync로 알리고, 방장이 문을 열어 모두에게 알린다.
// =============================================================================
using UnityEngine;

public class PressurePlateDoorLock : MonoBehaviour
{
    [SerializeField, Tooltip("모두 눌려야 하는 발판들")]
    private PressurePlate[] plates;

    [SerializeField, Tooltip("열릴 문")]
    private SlidingStoneDoor door;

    [SerializeField, Tooltip("여럿이 할 때 문 열림을 모두에게 맞추는 동기화 (없으면 이 PC 문만 연다)")]
    private RuinsPuzzleSync sync;

    [SerializeField, Tooltip("발판을 확인하는 간격 (초)")]
    private float checkInterval = 0.1f;

    private float nextCheckTime;

    private void Update()
    {
        if (Time.time < nextCheckTime)
        {
            return;
        }
        nextCheckTime = Time.time + checkInterval;

        if (door == null || plates == null || plates.Length == 0 || door.IsOpen)
        {
            enabled = false; // 문이 없거나 이미 열렸다 (다른 PC가 열었을 수도 있다)
            return;
        }
        for (int i = 0; i < plates.Length; i++)
        {
            if (plates[i] == null || !plates[i].IsPressed)
            {
                return; // 하나라도 안 눌렸으면 기다린다
            }
        }
        if (sync != null)
        {
            sync.ReportDoorOpened(RuinsPuzzleSync.GateDoorId);
        }
        else
        {
            door.Open();
        }
        enabled = false; // 한 번 열리면 끝
    }
}
