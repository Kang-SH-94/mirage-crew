// =============================================================================
// PressurePlate.cs
// 역할: 밟으면 눌리는 돌 발판. 사람이나 무거운 돌(PuzzleWeight)이 올라가 있는 동안 눌려 있다.
// 붙이는 곳: 발판 오브젝트 (밟는 범위를 정하는 Trigger BoxCollider가 같이 붙어 있다). 눌리는 돌 모양은 자식 "Top"에 둔다.
//            유적 퍼즐 빌더(RuinsPuzzleBuilder)가 만든다. 문 열기 판정은 PressurePlateDoorLock이 한다.
//
// 왜 들어옴/나감 횟수(OnTriggerEnter/Exit)로 세지 않나 (테스트 뒤 고침, CLAUDE.md 2번):
//   - 순간이동·부활·리셋으로 발판 위에서 사라지면 "나감"이 오지 않아 영원히 눌린 채로 남는다.
//   - 다른 사람(네트워크 대원)의 몸은 Rigidbody 없이 위치만 옮겨져서 "들어옴"이 아예 오지 않는다
//     → 둘이 같이 밟아야 하는 문이 여럿이 할 때 열리지 않았다.
//   그래서 0.1초마다 발판 범위 안의 충돌체를 직접 확인한다 (Physics.OverlapBox).
//
// 성능: 확인은 0.1초마다 한 번, 결과 배열은 한 번만 만들어 다시 쓴다 (매 프레임 메모리 할당 없음).
//       "이 충돌체가 사람·돌인가"는 처음 볼 때 한 번만 조사하고 기억한다 (GetComponent를 매번 부르지 않게).
// =============================================================================
using System.Collections.Generic;
using UnityEngine;

[RequireComponent(typeof(BoxCollider))]
public class PressurePlate : MonoBehaviour
{
    [SerializeField, Tooltip("눌리는 돌 모양 (자식). 눌리면 아래로 내려간다")]
    private Transform top;

    [SerializeField, Tooltip("눌렸을 때 내려가는 깊이 (미터). 발로 밟은 느낌이 나게 조금만")]
    private float pressDepth = 0.05f;

    [SerializeField, Tooltip("내려가고 올라오는 속도 (미터/초)")]
    private float moveSpeed = 0.4f;

    [SerializeField, Tooltip("발판 위를 확인하는 간격 (초). 짧을수록 빨리 반응하지만 일이 많아진다")]
    private float checkInterval = 0.1f;

    private BoxCollider area;
    private Vector3 topRestPosition;
    private bool isPressed;
    private float nextCheckTime;
    private readonly Collider[] hits = new Collider[16];

    // 충돌체 → "발판을 누르는 무게인가" 기억 (모든 발판이 같이 쓴다. 대원·돌 수가 적어 작다)
    private static readonly Dictionary<Collider, bool> weightCache = new Dictionary<Collider, bool>(32);

    /// <summary>지금 눌려 있는지</summary>
    public bool IsPressed => isPressed;

    private void Awake()
    {
        area = GetComponent<BoxCollider>();
        area.isTrigger = true; // 범위만 정한다 (사람이 걸려 넘어지지 않게)
        if (top != null)
        {
            topRestPosition = top.localPosition;
        }
        // 확인 시각을 발판마다 조금 어긋나게 (여러 발판이 같은 프레임에 몰리지 않게)
        nextCheckTime = Random.value * checkInterval;
    }

    private void Update()
    {
        if (Time.time >= nextCheckTime)
        {
            nextCheckTime = Time.time + checkInterval;
            bool pressedNow = CountWeights() > 0;
            if (pressedNow && !isPressed)
            {
                AudioDirector.PlaySfx(SfxNames.PlateClick, transform.position); // 처음 밟힌 순간만
            }
            isPressed = pressedNow;
        }
        MoveTop();
    }

    // 발판 범위(BoxCollider 모양 그대로, 기울어진 발판이면 기울어진 상자) 안의 사람·돌 수
    private int CountWeights()
    {
        Vector3 center = transform.TransformPoint(area.center);
        Vector3 halfSize = Vector3.Scale(area.size, transform.lossyScale) * 0.5f;
        // Trigger(다른 발판, 통로 상자 등)는 빼고 실제 몸만 찾는다
        int count = Physics.OverlapBoxNonAlloc(center, halfSize, hits, transform.rotation, ~0, QueryTriggerInteraction.Ignore);
        int weights = 0;
        for (int i = 0; i < count; i++)
        {
            if (IsWeight(hits[i]))
            {
                weights++;
            }
        }
        return weights;
    }

    // 사람(내 캐릭터, 다른 사람 대원)과 무거운 돌만 센다. 땅, 작은 물체는 세지 않는다.
    private static bool IsWeight(Collider other)
    {
        if (!weightCache.TryGetValue(other, out bool isWeight))
        {
            // 처음 본 충돌체만 조사한다 (그 뒤로는 기억한 값을 쓴다)
            isWeight = other is CharacterController
                || other.GetComponent<PuzzleWeight>() != null
                || other.GetComponentInParent<ICrewMotionSource>() != null; // 다른 사람 대원 (네트워크 대원 몸)
            weightCache[other] = isWeight;
        }
        return isWeight;
    }

    // 눌린 돌 모양을 목표 높이로 천천히 옮긴다 (다 옮겼으면 아무 일도 안 한다)
    private void MoveTop()
    {
        if (top == null)
        {
            return;
        }
        Vector3 target = topRestPosition + (isPressed ? Vector3.down * pressDepth : Vector3.zero);
        if (top.localPosition != target)
        {
            top.localPosition = Vector3.MoveTowards(top.localPosition, target, moveSpeed * Time.deltaTime);
        }
    }
}
