// =============================================================================
// Interactable.cs
// 역할: E키로 상호작용할 수 있는 물체의 "공통 틀". 보석, 상자, 유물이 이걸 물려받는다.
// 붙이는 곳: 직접 붙이지 않는다. TreasurePickup, RewardChest, HeavyRelic을 붙이면 이 틀이 같이 들어 있다.
//
// abstract(추상) 클래스란: 그 자체로는 쓰지 않고 "이런 함수가 꼭 있어야 한다"는 약속만 정한 틀.
//   VBA의 Implements(인터페이스)와 비슷하다. 물려받은 클래스가 override로 내용을 채운다.
//   이렇게 하면 PlayerInteractor는 상대가 보석인지 상자인지 몰라도 똑같이 부를 수 있다.
//
// 흐름:
//   1) PlayerInteractor가 가까이 있는 물체 중 하나를 고른다 (CanInteract가 true인 것만).
//   2) E를 누르면 BeginInteraction을 부른다. 그 뒤 진행은 물체가 스스로 한다 (Update에서).
//   3) 다 끝나면 물체가 interactor.FinishInteraction(this)를 불러 "이제 자유롭다"고 알린다.
// =============================================================================
using UnityEngine;

public abstract class Interactable : MonoBehaviour
{
    [SerializeField, Tooltip("이 거리(바닥 기준, 미터) 안에 들어오면 E 안내가 뜬다")]
    private float interactRange = 1.6f;

    public float InteractRange => interactRange;

    // 조준 범위: 기준점 위아래로 세운 기둥(아래 끝~위 끝)과 그 둘레 반지름.
    // 화면 가운데 시선이 이 기둥에 가까울수록 이 물체를 고른다 (PlayerInteractor).
    // 기본은 처음 고를 때 이 물체의 모양(렌더러 범위)으로 한 번 잰다. 모양이 없는 손잡이(울타리 Handle 등)는 아래 값을 쓴다.
    [SerializeField, Tooltip("켜면 처음 한 번 이 물체 모양(렌더러 범위)으로 조준 범위를 잰다. 모양이 없으면 아래 값을 쓴다")]
    private bool measureAimFromShape = true;

    [SerializeField, Tooltip("조준 기둥 아래 끝 (기준점에서 위로 미터, 음수면 아래)")]
    private float aimBottom = -0.2f;

    [SerializeField, Tooltip("조준 기둥 위 끝 (기준점에서 위로 미터)")]
    private float aimTop = 1.2f;

    [SerializeField, Tooltip("조준 기둥 둘레 반지름 (미터). 시선이 이 안을 지나면 '보고 있다'로 친다")]
    private float aimRadius = 0.6f;

    private bool aimMeasured;

    public float AimBottom => aimBottom;
    public float AimTop => aimTop;
    public float AimRadius => aimRadius;

    /// <summary>
    /// 조준 범위를 모양으로 한 번 잰다. PlayerInteractor가 이 물체를 처음 후보로 볼 때 부른다 (켜져 있을 때라 모양이 보인다).
    /// 물체마다 한 번만 돌아서 GetComponentsInChildren을 써도 된다 (매 프레임 아님).
    /// 기준점에서 잰 상대값이라 물체가 움직여도(던진 보물, 남의 대원) 그대로 맞는다.
    /// </summary>
    public void EnsureAimMeasured()
    {
        if (aimMeasured)
        {
            return;
        }
        aimMeasured = true;
        if (!measureAimFromShape)
        {
            return;
        }
        Renderer[] renderers = GetComponentsInChildren<Renderer>(false);
        bool found = false;
        Bounds bounds = default;
        for (int i = 0; i < renderers.Length; i++)
        {
            // 보이는 몸만 잰다 (선·입자·이름표 글자는 빼서 범위가 터무니없이 커지지 않게)
            if (!(renderers[i] is MeshRenderer) && !(renderers[i] is SkinnedMeshRenderer))
            {
                continue;
            }
            if (!found)
            {
                bounds = renderers[i].bounds;
                found = true;
            }
            else
            {
                bounds.Encapsulate(renderers[i].bounds);
            }
        }
        if (!found)
        {
            // 보이는 모양이 없는데 상호작용이 있다 = "허공에 안내가 뜨는" 자리일 수 있다 (2026-12-13 테스트 지적).
            // 손잡이(울타리 Handle)처럼 일부러 모양이 없는 곳은 measureAimFromShape를 끄고 조준 범위를 직접 정한다.
            // 물체마다 한 번만 찍히므로 Console(콘솔)에서 이 경고를 보고 자리를 고친다.
            Debug.LogWarning("[상호작용] 보이는 모양이 없는 상호작용: " + name + " (위치 " + transform.position + ")", this);
            return;
        }
        Vector3 pivot = transform.position;
        aimBottom = bounds.min.y - pivot.y;
        aimTop = bounds.max.y - pivot.y;
        Vector2 centerOffset = new Vector2(bounds.center.x - pivot.x, bounds.center.z - pivot.z);
        // 기둥은 기준점에 세우므로, 모양 가운데가 기준점에서 비켜 있으면 그만큼 반지름을 키운다.
        // 너무 작으면 겨누기 어렵고, 너무 크면 옆 물체를 가로채서 0.3~1.5m로 묶는다.
        aimRadius = Mathf.Clamp(centerOffset.magnitude + Mathf.Max(bounds.extents.x, bounds.extents.z), 0.3f, 1.5f);
    }

    /// <summary>화면 안내 글자의 번역표 키 (예: "interact.pickup" → "[E] 줍기").</summary>
    public abstract string GetPromptKey(PlayerInteractor who);

    /// <summary>지금 이 사람이 상호작용할 수 있는지. 이미 열린 상자 등은 false.</summary>
    public abstract bool CanInteract(PlayerInteractor who);

    /// <summary>E를 눌렀을 때 한 번 불린다. 여기서부터 물체가 행동을 진행한다.</summary>
    public abstract void BeginInteraction(PlayerInteractor who);

    /// <summary>
    /// 행동 중에 맞았을 때 불린다. 기본은 아무것도 안 함. 상자는 여는 것을 멈춘다.
    /// virtual: 물려받은 클래스가 원하면 override로 바꿀 수 있다는 뜻.
    /// </summary>
    public virtual void Interrupt(PlayerInteractor who)
    {
    }

    /// <summary>길게 누르는 행동의 진행도 0~1. 진행 막대가 없는 행동은 -1.</summary>
    public virtual float Progress01 => -1f;
}
