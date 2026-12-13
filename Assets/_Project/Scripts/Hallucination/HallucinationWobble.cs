// =============================================================================
// HallucinationWobble.cs
// 역할: 환각으로 보이는 추가 물체를 아지랑이처럼 아주 살짝 흔든다 (늘었다 줄었다).
//       눈치 빠른 사람만 알아챌 수 있는 은은한 힌트다. 설정(VisualComfortSettings)에서 끌 수 있다.
// 붙이는 곳: LocalHallucinationView 오브젝트 (HallucinationView와 같이).
//
// 보존 중 (2026-12-13 사용자 결정): "흔들림 기능은 일단 삭제하고, 다른 곳에 활용할 수도 있으니 보존만. 게임에는 넣지 마."
//   그래서 FeatureEnabled = false 로 막아 두었다. 코드·설정 값(hallucinationWobble)은 그대로 남아 있고,
//   F7 키·옵션 항목·물체 등록만 빠졌다. 다시 쓰려면 FeatureEnabled를 true로 바꾸면 된다 (옵션 항목은 OptionsMenuBuilder를 다시 돌려 만든다).
//
// 성능: 물체마다 Update를 두지 않고 이 스크립트 하나가 목록을 한 번에 돌린다.
//       목록은 처음에 정한 크기의 배열이라 게임 중에 메모리를 새로 잡지 않는다.
// 눈 피로: 크기 변화는 3% 정도, 1초에 0.7번으로 느리게. 번쩍임이나 색 변화는 없다. (CLAUDE.md 11번)
// =============================================================================
using UnityEngine;

public class HallucinationWobble : MonoBehaviour
{
    [SerializeField, Range(0f, 0.1f), Tooltip("흔들림 크기. 0.03 = 크기가 3%만큼 늘었다 줄었다 한다")]
    private float amplitude = 0.03f;

    [SerializeField, Range(1f, 4f), Tooltip("유물(진실의 유물)을 안고 있을 때 흔들림 크기를 몇 배로 할지. 가짜를 알아채기 쉬워지는 대신 유물은 무겁다. 1이면 효과 없음")]
    private float relicCarryBoost = 2.5f;

    [SerializeField, Tooltip("1초에 몇 번 흔들리는지. 느릴수록 눈이 편하다")]
    private float frequency = 0.7f;

    /// <summary>게임에 쓰는지 여부. false면 아무 물체도 흔들리지 않는다 (코드만 보존). 다시 쓰려면 true.</summary>
    public const bool FeatureEnabled = false;

    // 한 번에 흔들 수 있는 최대 개수. 가짜 물체 풀 크기보다 크면 된다.
    private const int MaxTargets = 16;

    private readonly Transform[] targets = new Transform[MaxTargets];
    private readonly Vector3[] baseScales = new Vector3[MaxTargets];
    private readonly float[] phases = new float[MaxTargets]; // 물체마다 박자를 엇갈리게 하는 값
    private int count;
    private int addedTotal;
    private bool appliedLastFrame;

    public void Add(Transform target)
    {
        if (!FeatureEnabled || count >= MaxTargets)
        {
            return;
        }
        targets[count] = target;
        baseScales[count] = target.localScale;
        // 넣은 순서마다 박자를 1.7(라디안)씩 엇갈리게 해서 여러 개가 똑같이 움직이지 않게 한다.
        phases[count] = (addedTotal++ % 8) * 1.7f;
        count++;
    }

    public void Remove(Transform target)
    {
        for (int i = 0; i < count; i++)
        {
            if (targets[i] == target)
            {
                target.localScale = baseScales[i]; // 원래 크기로 돌려놓고 뺀다
                // 맨 뒤 칸을 빈자리로 옮겨 채운다. 순서는 상관없어서 이게 가장 빠르다.
                count--;
                targets[i] = targets[count];
                baseScales[i] = baseScales[count];
                phases[i] = phases[count];
                targets[count] = null;
                return;
            }
        }
    }

    public void Clear()
    {
        RestoreAll();
        for (int i = 0; i < count; i++)
        {
            targets[i] = null;
        }
        count = 0;
    }

    // LateUpdate: 모든 Update가 끝난 뒤 불린다. 보물의 회전(FloatingSpin)이 끝난 다음에 크기를 정한다.
    private void LateUpdate()
    {
        if (!VisualComfortSettings.HallucinationWobbleEnabled)
        {
            // 설정을 끈 순간 한 번만 원래 크기로 돌려놓는다.
            if (appliedLastFrame)
            {
                RestoreAll();
                appliedLastFrame = false;
            }
            return;
        }

        float time = Time.time * frequency * 2f * Mathf.PI;
        // 유물을 안고 있으면 흔들림이 커진다. 편안함 설정으로 흔들림을 껐다면 위에서 이미 멈췄으므로 그 설정이 우선이다.
        float currentAmplitude = RelicCarryState.LocalCarrying ? amplitude * relicCarryBoost : amplitude;
        for (int i = 0; i < count; i++)
        {
            float wave = Mathf.Sin(time + phases[i]) * currentAmplitude;
            Vector3 b = baseScales[i];
            // 옆으로 늘어나면 위로는 살짝 줄어든다 (숨 쉬듯). Vector3는 struct라 new를 해도 가비지가 생기지 않는다.
            targets[i].localScale = new Vector3(b.x * (1f + wave), b.y * (1f - wave * 0.5f), b.z * (1f + wave));
        }
        appliedLastFrame = true;
    }

    private void RestoreAll()
    {
        for (int i = 0; i < count; i++)
        {
            targets[i].localScale = baseScales[i];
        }
    }
}
