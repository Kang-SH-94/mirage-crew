// =============================================================================
// DartRockMotion.cs
// 역할: 독침 바위의 움직임. 발판 돌을 밟으면 살짝 꺼지고, 옆 바위의 작은 구멍들에서 독침이 차례로 날아간다.
// 붙이는 곳: 독침 바위 함정 오브젝트 (Trap과 같이). TrapShapeBuilder가 자동으로 붙이고 연결한다.
//
// 독침은 평소 꺼져 있다(SetActive false). 날아갈 때만 켜서 구멍 → 목표로 옮기고, 도착하면 다시 끈다.
// 독침 개수만큼 오브젝트를 미리 만들어 두고 돌려 쓰므로 게임 중 새로 만들지 않는다.
// =============================================================================
using UnityEngine;

public class DartRockMotion : TrapMotion
{
    [Header("연결")]
    [SerializeField, Tooltip("밟는 발판 돌")]
    private Transform plate;

    [SerializeField, Tooltip("독침들의 부모. 자식 하나가 독침 하나")]
    private Transform dartGroup;

    [SerializeField, Tooltip("구멍 위치들의 부모. 자식 하나가 구멍 하나 (독침이 나오는 곳)")]
    private Transform holeGroup;

    [Header("움직임")]
    [SerializeField, Tooltip("발판이 꺼지는 깊이 (미터)")]
    private float plateSinkDepth = 0.035f;

    [SerializeField, Tooltip("독침이 날아가는 시간 (초)")]
    private float flightTime = 0.16f;

    [SerializeField, Tooltip("독침끼리 나가는 시간 차 (초). 따다닥 느낌")]
    private float dartInterval = 0.05f;

    [SerializeField, Tooltip("독침이 겨누는 높이 (발에서 몇 미터 위)")]
    private float aimHeight = 0.9f;

    public override TrapKind Kind => TrapKind.DartRock;

    // Awake에서 자식 목록을 한 번만 배열로 만들어 둔다 (매 프레임 GetChild를 하지 않게).
    private Transform[] darts;
    private Transform[] holes;
    private Vector3[] dartTargets;
    private Vector3 plateRestPosition;

    protected override void Awake()
    {
        base.Awake();
        darts = GetChildren(dartGroup);
        holes = GetChildren(holeGroup);
        dartTargets = new Vector3[darts.Length];
        plateRestPosition = plate.localPosition;

        // 맞는 순간 = 첫 독침이 도착하는 때
        impactDelay = flightTime;
        HideDarts();
    }

    protected override void OnPlay(Vector3 victimPosition)
    {
        plate.localPosition = plateRestPosition + Vector3.down * plateSinkDepth;

        for (int i = 0; i < darts.Length; i++)
        {
            // 독침마다 조금씩 다른 높이·옆으로 흩어 겨눈다 (모두 한 점에 꽂히면 어색하다). 무작위 대신 고정 값.
            Vector3 spread = transform.right * ((i - (darts.Length - 1) * 0.5f) * 0.12f) + Vector3.up * (i * 0.12f);
            dartTargets[i] = victimPosition + Vector3.up * aimHeight + spread;

            Vector3 start = holes[i % holes.Length].position;
            darts[i].position = start;
            darts[i].rotation = Quaternion.LookRotation(dartTargets[i] - start);
        }
    }

    protected override bool UpdateMotion(float time)
    {
        bool allArrived = true;
        for (int i = 0; i < darts.Length; i++)
        {
            float t = (time - i * dartInterval) / flightTime;
            if (t < 0f)
            {
                allArrived = false;
                continue; // 아직 출발 전
            }
            if (t >= 1f)
            {
                darts[i].gameObject.SetActive(false); // 도착하면 사라진다
                continue;
            }
            allArrived = false;
            if (!darts[i].gameObject.activeSelf)
            {
                darts[i].gameObject.SetActive(true);
            }
            Vector3 start = holes[i % holes.Length].position;
            darts[i].position = Vector3.Lerp(start, dartTargets[i], t);
        }

        // 독침이 다 날아가고 조금 뒤 발판이 다시 올라온다.
        if (allArrived && time > flightTime + darts.Length * dartInterval + 0.6f)
        {
            plate.localPosition = plateRestPosition;
            return true;
        }
        return false;
    }

    protected override void OnResetToArmed()
    {
        plate.localPosition = plateRestPosition;
        HideDarts();
    }

    public override Vector3 GetImpactPoint(Vector3 victimPosition)
    {
        return victimPosition;
    }

    public override Vector3 GetKnockbackDirection(Vector3 victimPosition)
    {
        // 구멍에서 맞은 사람 쪽으로 (독침이 날아온 방향)
        Vector3 from = holes.Length > 0 ? holes[0].position : transform.position;
        return GetHorizontalDirection(from, victimPosition, transform.forward);
    }

    private void HideDarts()
    {
        for (int i = 0; i < darts.Length; i++)
        {
            darts[i].gameObject.SetActive(false);
        }
    }

    private static Transform[] GetChildren(Transform parent)
    {
        Transform[] children = new Transform[parent.childCount];
        for (int i = 0; i < children.Length; i++)
        {
            children[i] = parent.GetChild(i);
        }
        return children;
    }
}
