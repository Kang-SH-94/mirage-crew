// =============================================================================
// ShallowWaterZone.cs
// 역할: 얕은 물(소금 사막의 짠물 웅덩이, 늪의 물웅덩이) 위의 보이지 않는 구역.
//       이 PC의 플레이어 발이 물 높이보다 아래에 있는 동안 걸음을 느리게 한다.
// 붙이는 곳: 물 위에 세운 Trigger 상자(BoxCollider, Is Trigger 켬). 새 테마 맵 빌더(WideRegionKit)가 만든다.
//
// 왜 "발 높이"로 재나: 늪은 마른 둔덕과 물이 섞여 있어 상자 하나가 둔덕까지 덮는다. 상자 안에 있다고 다 느려지면
// 마른 땅에서도 느려진다. 그래서 몸 충돌체의 맨 아래(발)가 물 높이보다 깊이 들어갔을 때만 느리게 한다.
// 들어옴/나감 횟수로 세지 않고 안에 있는 동안 계속 확인한다(OnTriggerStay) — CLAUDE.md 2번 트리거 규칙.
// 다른 사람 대원(네트워크 아바타)에는 PlayerMovement가 없어서 반응하지 않는다. 그 사람의 PC가 직접 느려진다.
// =============================================================================
using UnityEngine;

[RequireComponent(typeof(BoxCollider))]
public class ShallowWaterZone : MonoBehaviour
{
    [Tooltip("물 표면 높이 (월드 y, 미터). 빌더가 정한다.")]
    [SerializeField] private float waterSurfaceY;

    [Tooltip("발이 물 표면보다 이만큼(미터) 깊이 잠기면 느려진다. 물가를 밟기만 해서는 느려지지 않게.")]
    [SerializeField] private float minimumDepth = 0.08f;

    [Tooltip("물속 걸음 속도 배율. 0.65면 원래 속도의 65%.")]
    [Range(0.2f, 1f)]
    [SerializeField] private float slowMultiplier = 0.65f;

    // 안에 있는 동안 물리 틱마다 다시 걸어 주므로 아주 짧게 둔다. 물 밖으로 나오면 곧 풀린다.
    private const float SlowRefreshSeconds = 0.2f;

    // 매 물리 틱마다 찾지 않도록 한 번 찾은 것을 기억한다 (성능 규칙)
    private PlayerMovement cachedMovement;
    private CrewAudio cachedAudio;

    /// <summary>빌더가 물 높이를 넣는다 (에디터 코드에서 부른다).</summary>
    public void Configure(float surfaceY, float multiplier)
    {
        waterSurfaceY = surfaceY;
        slowMultiplier = multiplier;
    }

    private void Reset()
    {
        GetComponent<BoxCollider>().isTrigger = true;
    }

    private void OnTriggerStay(Collider other)
    {
        if (!other.TryGetComponent(out PlayerMovement movement))
        {
            return;
        }
        // bounds.min.y = 몸 충돌체 맨 아래 = 발바닥 높이
        if (other.bounds.min.y < waterSurfaceY - minimumDepth)
        {
            movement.ApplySlow(slowMultiplier, SlowRefreshSeconds);
            // 소리도 같이 바꾼다: 첨벙 소리와 물속 발소리. 이 대원의 CrewAudio에만 알린다 (다른 대원은 그 PC가 낸다).
            if (cachedMovement != movement)
            {
                cachedMovement = movement;
                cachedAudio = movement.GetComponent<CrewAudio>(); // CrewAudio는 PlayerMovement와 같은 오브젝트에 붙는다
            }
            if (cachedAudio != null)
            {
                cachedAudio.NoteWading(SlowRefreshSeconds * 2f);
            }
        }
    }
}
