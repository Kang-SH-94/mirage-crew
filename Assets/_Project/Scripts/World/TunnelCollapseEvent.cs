// =============================================================================
// TunnelCollapseEvent.cs
// 역할: 지역을 넘어와 도착 굴에서 나오는 순간, 등 뒤 굴 천장이 무너져 돌이 쏟아지는 짧은 연출.
//       "지나온 길이 왜 막혔지?"의 답이 눈앞에서 생긴다 (테스트 지적: 이유 없이 막힌 굴이 이상하다).
//       돌은 처음엔 천장 속에 숨어 있다가, 차례로 떨어져 바닥에 쌓인다. 흙먼지, 우르르 소리, 화면 흔들림.
// 붙이는 곳: 도착 굴(PassageMouthBuilder, MouthRole.Arrival)의 ArrivalSensor (도착 자리를 감싸는 Trigger 상자).
//
// 화면 연출일 뿐이라 이 PC에서만 돈다 (멀티에서는 모두 비슷한 때에 넘어오므로 각자 화면에서 본다).
// 되돌아가지 못하게 막는 보이지 않는 벽(CollapseBlock)은 처음부터 켜져 있다. 이 연출은 그 이유를 보여 주는 것이다.
// 성능: 무너지는 1~2초 동안만 Update가 돈다. 소리는 처음 한 번 코드로 만든다 (소리 파일이 생기면 바꾼다).
// =============================================================================
using UnityEngine;

public class TunnelCollapseEvent : MonoBehaviour
{
    [Header("연결 (맵 빌더가 채움)")]
    [SerializeField, Tooltip("무너진 뒤 자리에 놓인 돌들. 처음엔 숨겼다가 천장에서 떨어뜨린다")]
    private Transform[] rocks;

    [SerializeField, Tooltip("무너진 돌 뒤를 천장까지 꽉 막는 흙·돌 더미. 처음엔 숨겼다가 첫 흙먼지와 함께 나타난다 (돌 사이 검은 틈이 길처럼 보이지 않게)")]
    private GameObject[] fillers;

    [SerializeField, Tooltip("흙먼지가 피어오르는 자리 (무너지는 곳 가운데)")]
    private Transform dustPoint;

    [Header("움직임")]
    [SerializeField, Tooltip("도착하고 무너지기 시작할 때까지 기다리는 시간 (초). 화면이 밝아진 뒤에 시작되게")]
    private float startDelay = 0.9f;

    [SerializeField, Tooltip("돌 하나가 떨어지는 시간 (초)")]
    private float fallSeconds = 0.45f;

    [SerializeField, Tooltip("돌마다 떨어지기 시작하는 간격 (초). 우르르 차례로 쏟아지게")]
    private float stagger = 0.12f;

    [SerializeField, Tooltip("천장 높이 (굴 바닥에서, 미터). 돌은 이 높이에서 떨어진다")]
    private float ceilingHeight = 2.9f;

    [SerializeField, Tooltip("화면 흔들림 세기 (0~1). 설정에서 흔들림을 끄면 흔들리지 않는다")]
    [Range(0f, 1f)]
    private float shakeStrength = 0.35f;

    [SerializeField, Tooltip("소리 크기 (0~1)")]
    [Range(0f, 1f)]
    private float soundVolume = 0.6f;

    private Vector3[] restPositions;
    private Vector3[] restScales;
    private float startTime;
    private bool waiting;
    private bool played;
    private AudioClip rumbleClip;

    private void Awake()
    {
        // 맵 정리 도구가 돌을 지웠거나 연결이 비어도 오류 없이 돌게, 빈 칸은 빼고 남은 돌만 쓴다
        rocks = RemoveMissing(rocks);
        restPositions = new Vector3[rocks.Length];
        restScales = new Vector3[rocks.Length];
        for (int i = 0; i < rocks.Length; i++)
        {
            restPositions[i] = rocks[i].localPosition;
            restScales[i] = rocks[i].localScale;
        }
        HideRocks();
        enabled = false;
    }

    /// <summary>판을 다시 시작할 때: 돌을 다시 천장 속으로 숨긴다.</summary>
    public void ResetToStart()
    {
        played = false;
        waiting = false;
        HideRocks();
        enabled = false;
    }

    private void OnTriggerEnter(Collider other)
    {
        if (played || waiting)
        {
            return;
        }
        // PlayerMovement는 이 PC의 플레이어에게만 있다 (다른 사람 대원에는 없다)
        if (!other.TryGetComponent(out PlayerMovement _))
        {
            return;
        }
        waiting = true;
        startTime = Time.time + startDelay;
        enabled = true;
    }

    private void Update()
    {
        float time = Time.time - startTime;
        if (time < 0f)
        {
            return; // 아직 화면이 밝아지는 중
        }
        if (waiting)
        {
            waiting = false;
            played = true;
            PlayImpact(0.9f, 14);
            SetFillersVisible(true); // 첫 흙먼지 속에서 뒤가 막힌다
            if (rumbleClip == null)
            {
                rumbleClip = CreateRumbleClip();
            }
            if (TrapImpactEffects.Instance != null)
            {
                TrapImpactEffects.Instance.PlaySound(rumbleClip, dustPoint.position, soundVolume);
            }
        }

        bool allLanded = true;
        for (int i = 0; i < rocks.Length; i++)
        {
            float t = (time - i * stagger) / fallSeconds;
            if (t <= 0f)
            {
                allLanded = false;
                continue;
            }
            if (!rocks[i].gameObject.activeSelf)
            {
                rocks[i].gameObject.SetActive(true);
            }
            float eased = Mathf.Clamp01(t);
            eased *= eased; // 떨어지는 물체처럼 점점 빨라진다
            Vector3 start = restPositions[i];
            start.y = Mathf.Max(restPositions[i].y, ceilingHeight);
            rocks[i].localPosition = Vector3.Lerp(start, restPositions[i], eased);
            // 천장 틈에서 빠져나오듯 작게 시작해 커진다
            rocks[i].localScale = restScales[i] * Mathf.Lerp(0.5f, 1f, Mathf.Clamp01(t * 2f));
            if (t < 1f)
            {
                allLanded = false;
            }
        }

        if (allLanded)
        {
            PlayImpact(1.2f, 10); // 마지막 돌이 내려앉으며 한 번 더 먼지
            enabled = false;
        }
    }

    private void PlayImpact(float dustSize, int dustCount)
    {
        if (TrapImpactEffects.Instance != null)
        {
            TrapImpactEffects.Instance.PlayDust(dustPoint.position, dustSize, dustCount);
            TrapImpactEffects.Instance.PlayDebris(dustPoint.position + Vector3.up, new Color(0.5f, 0.4f, 0.32f, 1f), 12);
        }
        CameraShake.Shake(dustPoint.position, shakeStrength);
    }

    private void SetFillersVisible(bool visible)
    {
        if (fillers == null)
        {
            return;
        }
        for (int i = 0; i < fillers.Length; i++)
        {
            if (fillers[i] != null)
            {
                fillers[i].SetActive(visible);
            }
        }
    }

    private void HideRocks()
    {
        SetFillersVisible(false);
        if (restPositions == null)
        {
            return; // 꺼진 지역이라 아직 Awake 전: 켜질 때 Awake가 숨긴다
        }
        for (int i = 0; i < rocks.Length; i++)
        {
            rocks[i].localPosition = restPositions[i];
            rocks[i].localScale = restScales[i];
            rocks[i].gameObject.SetActive(false);
        }
    }

    // "우르르" 소리: 낮게 깎은 잡음이 1.4초 동안 커졌다 잦아든다. 중간중간 돌 부딪히는 짧은 소리를 섞는다.
    private static AudioClip CreateRumbleClip()
    {
        const int sampleRate = 22050;
        const float length = 1.4f;
        int count = Mathf.RoundToInt(sampleRate * length);
        float[] samples = new float[count];
        System.Random random = new System.Random(77);
        float low = 0f;
        for (int i = 0; i < count; i++)
        {
            float time = i / (float)sampleRate;
            float noise = (float)random.NextDouble() * 2f - 1f;
            low += (noise - low) * 0.04f; // 낮은 소리만 남긴다 (간단한 저역 통과)
            float envelope = Mathf.Clamp01(time / 0.08f) * Mathf.Exp(-time * 2.2f);
            float knock = 0f;
            for (int k = 0; k < 6; k++)
            {
                float hit = time - k * 0.14f;
                if (hit > 0f && hit < 0.06f)
                {
                    knock += noise * Mathf.Exp(-hit * 60f) * 0.35f;
                }
            }
            samples[i] = Mathf.Clamp(low * 5f * envelope + knock, -1f, 1f) * 0.8f;
        }
        AudioClip clip = AudioClip.Create("TunnelCollapse", count, 1, sampleRate, false);
        clip.SetData(samples, 0);
        return clip;
    }

    // 빈 칸(null, 지워진 물체)을 뺀 새 배열을 돌려준다. Awake에서 한 번만 돈다 (매 프레임 아님)
    private Transform[] RemoveMissing(Transform[] source)
    {
        if (source == null)
        {
            return new Transform[0];
        }
        int count = 0;
        for (int i = 0; i < source.Length; i++)
        {
            if (source[i] != null)
            {
                count++;
            }
        }
        if (count == source.Length)
        {
            return source;
        }
        Debug.LogWarning("[굴 무너짐] " + name + ": 비어 있는 돌 칸 " + (source.Length - count) + "개를 건너뜁니다.");
        Transform[] result = new Transform[count];
        int next = 0;
        for (int i = 0; i < source.Length; i++)
        {
            if (source[i] != null)
            {
                result[next++] = source[i];
            }
        }
        return result;
    }
}
