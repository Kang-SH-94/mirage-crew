// =============================================================================
// PressurePlate.cs
// 역할: 밟으면 눌리는 돌 발판. 사람(CharacterController)이나 무거운 돌(PuzzleWeight)이 올라가 있는 동안 눌려 있다.
// 붙이는 곳: 발판 오브젝트 (Trigger BoxCollider가 같이 붙어 있다). 눌리는 돌 모양은 자식 "Top"에 둔다.
//            유적 빌더(RuinsRegionBuilder)가 만든다. 문 열기 판정은 PressurePlateDoorLock이 한다.
//
// 성능: 올라오고 내려갈 때(OnTriggerEnter/Exit)만 숫자를 센다. 돌이 내려가고 올라오는 0.2초 동안만 Update가 돈다.
// =============================================================================
using UnityEngine;

[RequireComponent(typeof(BoxCollider))]
public class PressurePlate : MonoBehaviour
{
    [SerializeField, Tooltip("눌리는 돌 모양 (자식). 눌리면 아래로 내려간다")]
    private Transform top;

    [SerializeField, Tooltip("눌렸을 때 내려가는 깊이 (미터). 발로 밟은 느낌이 나게 조금만")]
    private float pressDepth = 0.06f;

    [SerializeField, Tooltip("내려가고 올라오는 속도 (미터/초)")]
    private float moveSpeed = 0.4f;

    // 지금 발판 위에 있는 사람·돌 수. 둘이 동시에 올라왔다가 하나만 내려가도 눌린 채로 있게 숫자로 센다.
    private int occupantCount;
    private Vector3 topRestPosition;

    /// <summary>지금 눌려 있는지</summary>
    public bool IsPressed => occupantCount > 0;

    private void Awake()
    {
        GetComponent<BoxCollider>().isTrigger = true;
        if (top != null)
        {
            topRestPosition = top.localPosition;
        }
        enabled = false; // 움직일 일이 생길 때만 켠다
    }

    private void OnTriggerEnter(Collider other)
    {
        if (!CountsAsWeight(other))
        {
            return;
        }
        occupantCount++;
        if (occupantCount == 1)
        {
            AudioDirector.PlaySfx(SfxNames.PlateClick, transform.position); // 처음 밟힌 순간만
        }
        enabled = true;
    }

    private void OnTriggerExit(Collider other)
    {
        if (!CountsAsWeight(other))
        {
            return;
        }
        occupantCount = Mathf.Max(0, occupantCount - 1);
        enabled = true;
    }

    // 사람(CharacterController)과 무거운 돌만 센다. 함정 파편이나 작은 물체는 세지 않는다.
    private static bool CountsAsWeight(Collider other)
    {
        // 이 두 번의 GetComponent는 올라오고 내려갈 때만 불린다 (매 프레임이 아니다)
        return other is CharacterController || other.GetComponent<PuzzleWeight>() != null;
    }

    private void Update()
    {
        if (top == null)
        {
            enabled = false;
            return;
        }
        Vector3 target = topRestPosition + (IsPressed ? Vector3.down * pressDepth : Vector3.zero);
        top.localPosition = Vector3.MoveTowards(top.localPosition, target, moveSpeed * Time.deltaTime);
        if (top.localPosition == target)
        {
            enabled = false; // 다 움직였으면 쉰다
        }
    }
}
