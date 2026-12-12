// =============================================================================
// CameraShake.cs
// 역할: 함정이 터질 때 화면을 살짝 흔든다. 가까울수록 세게, 멀면 흔들지 않는다.
// 붙이는 곳: Main Camera (PlayerCameraController와 같은 오브젝트).
//
// 쓰는 법: 어디서든 CameraShake.Shake(터진 위치, 세기 0~1) 한 줄.
//
// 눈 피로 방지 (CLAUDE.md 11번):
//   - 흔들림 폭을 작게(기본 최대 8cm, 0.8도), 떨림 빠르기를 낮게 잡았다. 번쩍이는 느낌 없이 "쿵" 정도.
//   - 설정(VisualComfortSettings.CameraShakeEnabled)이 꺼져 있으면 전혀 흔들지 않는다.
//
// 흔드는 방식: "충격량(trauma)"을 0~1로 쌓고 시간이 지나면 줄인다. 실제 흔들림은 충격량의 제곱이라
//   약한 충격은 거의 안 느껴지고 큰 충격만 확실히 느껴진다. 흔들림 모양은 Perlin Noise(부드럽게 변하는
//   무작위 값)를 써서 덜덜 떨리지 않고 출렁이게 한다.
// =============================================================================
using UnityEngine;

public class CameraShake : MonoBehaviour
{
    [SerializeField, Tooltip("가장 세게 흔들릴 때 카메라가 움직이는 거리 (미터)")]
    private float maxOffset = 0.08f;

    [SerializeField, Tooltip("가장 세게 흔들릴 때 카메라가 기우는 각도 (도)")]
    private float maxAngle = 0.8f;

    [SerializeField, Tooltip("흔들림 빠르기. 낮을수록 출렁이고, 높을수록 덜덜 떨린다 (눈이 피로해진다)")]
    private float frequency = 7f;

    [SerializeField, Tooltip("충격이 사라지는 빠르기 (초당). 1.5면 가장 센 충격도 약 0.7초 만에 멈춘다")]
    private float traumaDecay = 1.5f;

    [SerializeField, Tooltip("이 거리(미터)보다 멀리서 터지면 흔들지 않는다")]
    private float maxDistance = 14f;

    // 씬에 카메라가 하나라서 static으로 하나만 기억한다. (함정이 카메라를 찾지 않아도 되게)
    private static CameraShake instance;

    private float trauma;
    private float noiseTime;

    /// <summary>
    /// position 근처에서 충격이 생겼다고 알린다. strength 0~1. 설정이 꺼져 있거나 멀면 아무 일도 없다.
    /// </summary>
    public static void Shake(Vector3 position, float strength)
    {
        if (instance == null || strength <= 0f || !VisualComfortSettings.CameraShakeEnabled)
        {
            return;
        }

        // 가까울수록 세게: 거리 0이면 100%, maxDistance면 0%.
        float distance = Vector3.Distance(instance.transform.position, position);
        float falloff = 1f - Mathf.Clamp01(distance / instance.maxDistance);
        instance.trauma = Mathf.Min(1f, instance.trauma + strength * falloff);
    }

    private void OnEnable()
    {
        instance = this;
    }

    private void OnDisable()
    {
        if (instance == this)
        {
            instance = null;
        }
        trauma = 0f;
    }

    /// <summary>
    /// 이번 프레임의 흔들림을 카메라 위치·회전에 더한다. PlayerCameraController가 위치를 정한 "다음"에 부른다.
    /// (따로 LateUpdate에서 하면 둘 중 누가 먼저 도는지 보장이 없어서 흔들림이 지워질 수 있다)
    /// </summary>
    public void ApplyShake(ref Vector3 position, ref Quaternion rotation)
    {
        if (trauma <= 0f)
        {
            return;
        }

        float deltaTime = Time.deltaTime;
        trauma = Mathf.Max(0f, trauma - traumaDecay * deltaTime);
        noiseTime += deltaTime * frequency;

        // 제곱: 약한 충격은 더 약하게, 센 충격만 또렷하게.
        float shake = trauma * trauma;

        // PerlinNoise는 0~1을 돌려주므로 2를 곱하고 1을 빼서 -1~1로 바꾼다. 축마다 다른 줄(y 값)을 읽는다.
        float offsetX = (Mathf.PerlinNoise(noiseTime, 0.1f) * 2f - 1f) * maxOffset * shake;
        float offsetY = (Mathf.PerlinNoise(noiseTime, 3.7f) * 2f - 1f) * maxOffset * shake;
        float roll = (Mathf.PerlinNoise(noiseTime, 7.3f) * 2f - 1f) * maxAngle * shake;

        position += rotation * new Vector3(offsetX, offsetY, 0f);
        rotation *= Quaternion.Euler(0f, 0f, roll);
    }
}
