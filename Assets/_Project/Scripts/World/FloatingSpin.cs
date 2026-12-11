// =============================================================================
// FloatingSpin.cs
// 역할: 물체를 빙글빙글 돌리며 위아래로 살짝 띄운다. (보물 연출)
// 붙이는 곳: 진짜 보물과 가짜 보물(환각) 오브젝트에 똑같이 붙인다.
//
// 왜 Treasure.cs에서 떼어 냈나:
//   가짜 보물도 진짜와 "똑같이" 움직여야 구분할 수 없다. 움직임 코드를 하나로 두면 둘이 절대 달라지지 않는다.
//   (스크립트 하나에 역할 하나: Treasure는 줍기, FloatingSpin은 움직임)
//
// 위아래 움직임은 Time.time만 보고 계산하므로 모든 보물이 같은 박자로 움직인다.
// 가짜 보물만 박자가 다르면 그게 힌트가 되어 버리므로 일부러 박자를 맞춘다.
// =============================================================================
using UnityEngine;

public class FloatingSpin : MonoBehaviour
{
    [SerializeField, Tooltip("초당 회전 각도")]
    private float spinSpeed = 90f;

    [SerializeField, Tooltip("위아래로 떠다니는 높이 (미터)")]
    private float bobHeight = 0.15f;

    [SerializeField, Tooltip("위아래로 떠다니는 빠르기")]
    private float bobSpeed = 2f;

    private Vector3 basePosition;

    // OnEnable: 켜질 때마다 불린다. 가짜 보물은 풀(pool)에서 자리를 옮긴 뒤 켜지므로 그때 기준 위치를 다시 잡는다.
    private void OnEnable()
    {
        basePosition = transform.position;
    }

    private void Update()
    {
        // 보물이 수백 개가 되면 이 연출을 셰이더로 옮기는 것을 고려한다. 지금 몇 개 수준에서는 비용이 거의 없다.
        Vector3 position = basePosition;
        position.y += Mathf.Sin(Time.time * bobSpeed) * bobHeight;
        transform.position = position;
        transform.Rotate(0f, spinSpeed * Time.deltaTime, 0f, Space.World);
    }
}
