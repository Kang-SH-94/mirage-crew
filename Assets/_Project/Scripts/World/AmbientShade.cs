// =============================================================================
// AmbientShade.cs
// 역할: 이 물체가 받는 "주변광(하늘·땅에서 고르게 오는 빛)"을 정한 비율만큼만 받게 한다.
//       굴·갱도 안쪽처럼 하늘이 거의 안 보이는 곳이 빛으로 어두워지게 하는 장치다 (주변광 가림 = Ambient Occlusion).
// 붙이는 곳: 굴 안쪽 벽 조각처럼 MeshRenderer가 있는 물체. 맵 빌더(AmbientShadeParts)가 붙인다.
//
// 왜 (2026-12-13 사용자 규칙: "어둡게 보이려고 판을 세우거나 하는건 하지 말아줘 빛으로 해"):
//   예전에는 굴 안쪽을 빛을 받지 않는 검은 판(Unlit)과 색을 어둡게 칠한 바위 재질로 흉내 냈다.
//   지금은 굴 안쪽도 바깥과 같은 바위 재질이고, 어둠은 빛이 덜 들어와서 생긴다:
//     - 해(직사광): 굴 바위가 그림자를 드리운다 (원래 그림자 계산).
//     - 주변광: Unity는 주변광을 모든 물체에 똑같이 주므로, 굴 안쪽 조각만 이 비율로 줄인다.
//     - 등불·랜턴 같은 점 조명은 그대로 받는다. 그래서 랜턴을 비추면 굴 벽이 제 색으로 보인다.
//   방법: Renderer.lightProbeUsage = CustomProvided 로 두고, 지금 장면의 주변광(RenderSettings.ambientProbe)에
//   비율을 곱한 값을 MaterialPropertyBlock(물체마다 따로 주는 셰이더 값)으로 넣는다.
//
// 성능: 시작할 때와 지역 분위기가 바뀔 때(RegionLookSwitcher.RegionChanged)만 계산한다. 매 프레임 하는 일은 없다.
//   이 물체는 SRP Batcher 묶음에서 빠지지만, 맵 하나에 수십 개뿐이라 부담이 작다.
// =============================================================================
using System.Collections;
using UnityEngine;
using UnityEngine.Rendering;

[RequireComponent(typeof(Renderer))]
public class AmbientShade : MonoBehaviour
{
    [SerializeField, Range(0f, 1f), Tooltip("받는 주변광 비율. 1 = 바깥과 같음, 0.05 = 굴 깊은 곳 (거의 안 들어옴)")]
    private float ambientFraction = 0.3f;

    private Renderer targetRenderer;
    private MaterialPropertyBlock block;
    // CopySHCoefficientArraysFrom은 배열을 받는다. 한 칸짜리 배열을 미리 만들어 두고 다시 쓴다 (새 메모리 안 만들기)
    private readonly SphericalHarmonicsL2[] probe = new SphericalHarmonicsL2[1];

    public float AmbientFraction => ambientFraction;

    /// <summary>빌더가 비율을 정할 때 쓴다 (에디터에서 맵을 만들 때).</summary>
    public void SetFraction(float fraction)
    {
        ambientFraction = Mathf.Clamp01(fraction);
    }

    private void Awake()
    {
        targetRenderer = GetComponent<Renderer>();
        block = new MaterialPropertyBlock();
        // 주변광을 장면 값 대신 "내가 넣어 주는 값"으로 쓰라고 알린다
        targetRenderer.lightProbeUsage = LightProbeUsage.CustomProvided;
    }

    private void OnEnable()
    {
        RegionLookSwitcher.RegionChanged += OnRegionChanged;
        Apply();
    }

    private void OnDisable()
    {
        RegionLookSwitcher.RegionChanged -= OnRegionChanged;
    }

    // RegionChanged는 새 주변광 색을 넣기 "전"에 불린다. 한 프레임 기다렸다가 바뀐 주변광으로 다시 계산한다.
    private void OnRegionChanged(int regionIndex)
    {
        if (isActiveAndEnabled)
        {
            StartCoroutine(ApplyNextFrame());
        }
    }

    private IEnumerator ApplyNextFrame()
    {
        yield return null; // 다음 프레임까지 기다린다
        Apply();
    }

    private void Apply()
    {
        SphericalHarmonicsL2 ambient = RenderSettings.ambientProbe; // 지금 장면의 주변광 (Trilight 색에서 Unity가 계산)
        ambient *= ambientFraction;
        probe[0] = ambient;
        targetRenderer.GetPropertyBlock(block);
        block.CopySHCoefficientArraysFrom(probe);
        targetRenderer.SetPropertyBlock(block);
    }
}
