// =============================================================================
// RunWaypoint.cs
// 역할: 원정 중 "모두 모이는 곳" 하나. 시작 캠프의 출발점, 중간 캠프의 모닥불 둘레, 마지막 탈출구가 여기에 해당한다.
//       모이는 범위, 앞으로 가는 길을 막은 문, 출발 뒤 뒤로 못 가게 막는 장애물, 다음 지역에서의 부활 자리를 들고 있다.
// 붙이는 곳: 맵의 각 캠프·탈출구 오브젝트 (원정 맵 빌더가 만든다). 판 진행(RunDirector)이 순서대로 들고 있다.
//
// 이 스크립트는 스스로 판단하지 않는다. RunDirector가 "출발했다"고 할 때 문을 열고 장애물을 세울 뿐이다.
// 그래서 방장·참가자 PC 모두에서 같은 결과가 나온다 (언제 출발할지는 방장 PC 코드가 정해서 보낸다).
// =============================================================================
using System;
using UnityEngine;

public class RunWaypoint : MonoBehaviour
{
    [Header("모이는 범위")]
    [SerializeField, Tooltip("이 반지름(미터) 안에 모두 들어오면 출발(또는 탈출) 초 세기를 시작한다. 높이는 보지 않는다")]
    private float gatherRadius = 6f;

    [Header("길 막기")]
    [SerializeField, Tooltip("다음 지역으로 가는 길을 막고 있는 물체 (나무 문, 무너진 돌, 밧줄 울타리). 출발하면 꺼진다. 없으면 비워 둔다")]
    private GameObject forwardGate;

    [SerializeField, Tooltip("출발한 뒤 지나온 지역으로 돌아가지 못하게 세우는 물체. 지나온 지역은 꺼지기 때문이다. 처음엔 꺼져 있다")]
    private GameObject backBarrier;

    [Header("부활")]
    [SerializeField, Tooltip("여기서 출발한 뒤(다음 지역 탐험 중) 쓰러지면 일어나는 자리. 캠프 출구 근처")]
    private Transform respawnPoint;

    [Header("화면 안내")]
    [SerializeField, Tooltip("HUD에 \"목표: ○○\"로 보여 줄 이름의 번역표 키 (예: run.place.camp1)")]
    private string displayNameKey = "run.place.camp";

    public float GatherRadius => gatherRadius;
    public Transform RespawnPoint => respawnPoint != null ? respawnPoint : transform;
    public string DisplayNameKey => displayNameKey;

    /// <summary>
    /// 사람마다 따로 지역을 넘나드는 원정에서 이 곳의 앞 문이 "느린 대원이 따라오면 열리는 문"인지.
    /// 켜져 있으면 매듭 울타리가 "모두 깃발에서 출발 준비" 대신 알맞은 안내를 띄운다. RunDirector가 시작할 때 정한다.
    /// </summary>
    public bool UsesIndividualGate { get; set; }

    /// <summary>여기서 이미 출발했는지. 캠프 출구의 매듭 울타리(KnotFence)가 "풀 수 있는지"를 볼 때 쓴다.</summary>
    public bool HasDeparted { get; private set; }

    /// <summary>여기서 출발한 순간 (모든 PC). 여럿이 할 때 캠프 출구 매듭이 저절로 풀리는 데 쓴다 (KnotFence).</summary>
    public event Action Departed;

    /// <summary>이 위치가 모이는 범위 안인지. 높이는 빼고 바닥 거리만 잰다.</summary>
    public bool Contains(Vector3 position)
    {
        Vector3 center = transform.position;
        float dx = position.x - center.x;
        float dz = position.z - center.z;
        // 제곱끼리 비교하면 제곱근 계산(느림)을 안 해도 된다. 0.25초마다 최대 8명이라 부담은 거의 없다.
        return dx * dx + dz * dz <= gatherRadius * gatherRadius;
    }

    /// <summary>판을 처음부터 다시 할 때: 앞 문은 닫고 뒤 장애물은 치운다.</summary>
    public void ResetToStart()
    {
        HasDeparted = false;
        if (forwardGate != null)
        {
            forwardGate.SetActive(true);
        }
        if (backBarrier != null)
        {
            backBarrier.SetActive(false);
        }
    }

    /// <summary>여기서 출발했다: 앞 문을 열고, 뒤로 못 가게 막는다.</summary>
    public void Depart()
    {
        HasDeparted = true;
        if (forwardGate != null)
        {
            forwardGate.SetActive(false);
        }
        if (backBarrier != null)
        {
            backBarrier.SetActive(true);
        }
        Departed?.Invoke();
    }

    // 씬 화면(Scene 창)에서 모이는 범위를 초록 원으로 보여 준다. 게임 화면과 빌드에는 그려지지 않는다.
    private void OnDrawGizmosSelected()
    {
        Gizmos.color = new Color(0.4f, 0.9f, 0.5f, 0.8f);
        Gizmos.DrawWireSphere(transform.position, gatherRadius);
    }
}
