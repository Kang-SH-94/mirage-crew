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
