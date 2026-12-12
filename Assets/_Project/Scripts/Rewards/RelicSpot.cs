// =============================================================================
// RelicSpot.cs
// 역할: 유물이 "발견되는 자리"(반쯤 묻힌 흙더미, 무너진 제단, 쓰러진 배낭, 벽감)에 붙는 표시 담당.
//       유물이 자리를 떠나면 "누가 이미 가져갔다"는 흔적(파헤친 흙, 흩어진 돌)을 보여 준다.
//       흔적은 누가 가져갔는지는 알려 주지 않는다 → 의심과 추리(심리전)의 재료.
// 붙이는 곳: 유물 자리 루트 오브젝트 (RelicSpotBuilder가 붙인다).
//
// 성능: 1초에 4번만 거리를 잰다 (Update 없음, 할당 없음).
// =============================================================================
using UnityEngine;

public class RelicSpot : MonoBehaviour
{
    [SerializeField, Tooltip("이 자리에서 발견되는 유물")]
    private Transform relic;

    [SerializeField, Tooltip("유물이 떠나면 켜지는 흔적 (처음엔 꺼져 있다)")]
    private GameObject takenMark;

    [SerializeField, Tooltip("유물이 이 거리(m) 넘게 멀어지면 '가져갔다'로 본다")]
    private float leaveDistance = 0.9f;

    private Vector3 homePosition;

    public void Configure(Transform relic, GameObject takenMark)
    {
        this.relic = relic;
        this.takenMark = takenMark;
    }

    private void Start()
    {
        if (relic == null) { enabled = false; return; }
        homePosition = relic.position;
        if (takenMark != null) { takenMark.SetActive(false); }
        InvokeRepeating(nameof(CheckRelic), 0.5f, 0.25f);
    }

    // 유물이 자리 근처에 있으면 흔적을 끄고, 멀어졌으면 켠다 (유물이 되돌아오면 다시 지워진다).
    private void CheckRelic()
    {
        if (takenMark == null) { return; }
        float sqrDistance = (relic.position - homePosition).sqrMagnitude;
        bool taken = sqrDistance > leaveDistance * leaveDistance;
        if (takenMark.activeSelf != taken) { takenMark.SetActive(taken); }
    }
}
