// =============================================================================
// FoxDen.cs
// 역할: "여기는 여우 굴" 표시. 모래 도둑 여우가 숨었다가 다시 나타날 수 있는 굴 자리를 알려 준다.
//       굴로 숨은 여우는 방금 숨은 굴이 아닌 다른 굴 앞에서 나온다 (테스트 지적: 다시 나타나는 위치가 늘 같다).
// 붙이는 곳: 여우 굴 장식(FoxBurrow_N, MonsterShapeBuilder.CreateFoxBurrow가 만든다)의 루트.
//            MonsterDirector가 시작할 때 한 번만 모아 둔다 (매 프레임 찾지 않는다).
// =============================================================================
using UnityEngine;

public class FoxDen : MonoBehaviour
{
    [SerializeField, Tooltip("굴 입구 앞 몇 m에서 여우가 나오는지 (굴 크기 배율이 곱해진다)")]
    private float mouthDistance = 0.9f;

    /// <summary>여우가 나오는 굴 입구 앞 자리 (월드 좌표, 높이는 굴 루트 땅 높이).</summary>
    public Vector3 MouthPosition => transform.position + transform.forward * (mouthDistance * transform.lossyScale.x);
}
