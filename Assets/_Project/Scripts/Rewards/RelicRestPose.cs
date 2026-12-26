// =============================================================================
// RelicRestPose.cs
// 역할: 유물의 겉모습(Visual)이 "땅에 놓여 있을 때"와 "안고 있을 때" 서로 다른 자세를 갖게 한다.
//       땅에서는 밑이 납작한 받침 없이 자연스럽게 눕거나 기울어 있고 (던지거나 떨어뜨려도 어색하지 않게),
//       안으면 두 팔 사이에 바로 세워진다.
// 붙이는 곳: 유물의 Visual 오브젝트 (RelicShapeBuilder가 만들면서 붙인다). HeavyRelic이 들 때/놓을 때 SetHeld를 부른다.
//
// 성능: 자세는 놓거나 들 때 한 번만 바꾼다. Update 없음.
// =============================================================================
using UnityEngine;

public class RelicRestPose : MonoBehaviour
{
    [SerializeField, Tooltip("땅에 놓였을 때 겉모습의 자리 (유물 뿌리 기준). 유물 중심이 땅에서 얼마나 떠 있는지")]
    private Vector3 restPosition;

    [SerializeField, Tooltip("땅에 놓였을 때 기울기 (각도). 눕거나 비스듬히 기댄 모양")]
    private Vector3 restEuler;

    [SerializeField, Tooltip("안았을 때 겉모습의 자리 (손이 잡는 높이)")]
    private Vector3 heldPosition;

    [SerializeField, Tooltip("안았을 때 기울기 (각도). 얼굴이 안은 사람 쪽을 본다")]
    private Vector3 heldEuler;

    /// <summary>만드는 도구가 값을 채울 때 쓴다 (씬에 저장된다).</summary>
    public void Configure(Vector3 restPosition, Vector3 restEuler, Vector3 heldPosition, Vector3 heldEuler)
    {
        this.restPosition = restPosition;
        this.restEuler = restEuler;
        this.heldPosition = heldPosition;
        this.heldEuler = heldEuler;
        SetHeld(false);
    }

    /// <summary>
    /// 겉모습 전체를 scale배로 키우거나 줄였을 때, 놓인 높이와 안은 높이도 같은 배율로 맞춘다 (만드는 도구가 쓴다).
    /// 안 맞추면 커진 유물이 땅에 박히거나 작아진 유물이 떠 보인다.
    /// </summary>
    public void ApplyScale(float scale)
    {
        restPosition *= scale;
        heldPosition *= scale;
        SetHeld(false);
    }

    /// <summary>땅에 놓인 자리를 위아래로 조금 옮긴다 (흙에 반쯤 묻거나 선반 위에 올릴 때).</summary>
    public void OffsetRestHeight(float deltaY)
    {
        restPosition.y += deltaY;
        SetHeld(false);
    }

    /// <summary>안고 있으면 true(세운 자세), 땅에 놓였으면 false(눕거나 기댄 자세).</summary>
    public void SetHeld(bool held)
    {
        transform.localPosition = held ? heldPosition : restPosition;
        transform.localRotation = Quaternion.Euler(held ? heldEuler : restEuler);
    }
}
