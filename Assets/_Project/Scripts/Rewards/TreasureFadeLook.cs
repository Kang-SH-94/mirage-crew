// =============================================================================
// TreasureFadeLook.cs
// 역할: 오래 머문 지역에서 보물이 "땅속으로 가라앉는" 모양과 소리를 한곳에 모은 것.
//       진짜 보물(TreasurePickup)과 환각 속 가짜 보물(PhantomObject)이 똑같이 이 함수를 쓴다.
// 붙이는 곳: 어디에도 붙이지 않는다 (static 함수 모음).
//
// 왜 한곳에 모았나: 진짜와 가짜가 가라앉는 모습이 조금이라도 다르면 "가라앉는 모습 = 진짜/가짜 판별법"이 되어
//   환각 속이기가 깨진다 (CLAUDE.md 0번). 가짜가 만졌을 때 부서지는 연출(모래 부서짐)과도 다르게 둔다:
//   만지지 않았는데 스스로 천천히 가라앉는다.
// 성능: 가라앉는 몇 초 동안만 부른다. 새 메모리를 만들지 않는다.
// =============================================================================
using UnityEngine;

public static class TreasureFadeLook
{
    // 가라앉는 시간(초). 멀리서 봐도 "어, 가라앉네"가 보일 만큼 천천히, 번쩍임 없이.
    public const float Duration = 2.4f;
    // 가라앉는 깊이(미터). 보물 크기(약 0.3~0.5m)보다 조금 깊게 → 끝에는 땅 아래로 완전히 들어간다.
    public const float SinkDepth = 0.45f;

    // 채도 낮은 마른 흙색. 가짜 보물이 부서질 때의 밝은 모래색보다 어둡게 (서로 다른 연출로 읽히게).
    private static readonly Color DustColor = new Color(0.55f, 0.47f, 0.38f, 1f);

    /// <summary>
    /// t(0~1)에 맞춰 보물 모양을 내린다. 처음엔 거의 그대로 크기로 내려가다가 끝에서 작아진다
    /// (흙에 묻히는 느낌. 처음부터 줄어들면 '사라짐' 연출처럼 보인다).
    /// </summary>
    public static void Apply(Transform visual, Vector3 basePosition, Vector3 baseScale, float t)
    {
        float eased = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(t));
        float shrink = Mathf.Clamp01((eased - 0.6f) / 0.4f); // 마지막 40%에서만 줄어든다
        visual.localScale = baseScale * (1f - shrink);
        visual.localPosition = basePosition + Vector3.down * (SinkDepth * eased);
    }

    /// <summary>가라앉기 시작할 때 한 번: 낮은 흙 먼지 + 작은 흙 소리.</summary>
    public static void PlayStartEffects(Vector3 groundPosition)
    {
        TrapImpactEffects effects = TrapImpactEffects.Instance;
        if (effects != null)
        {
            effects.PlayDust(groundPosition + Vector3.up * 0.05f, 0.5f, 3);
            effects.PlayDebris(groundPosition + Vector3.up * 0.05f, DustColor, 5);
        }
        AudioDirector.PlaySfx(SfxNames.LandDirt, groundPosition, 0.45f);
    }
}
