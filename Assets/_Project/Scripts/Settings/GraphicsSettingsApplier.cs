// =============================================================================
// GraphicsSettingsApplier.cs
// 역할: 그래픽 설정(그림자, 안개, 볼 수 있는 거리, 주변 그림자(AO), 계단 현상 줄이기, 렌더 배율)과
//       화면 설정 중 카메라에 붙는 것(밝기, 시야각)을 실제 렌더링에 반영한다.
// 붙이는 곳: 어디에도 붙이지 않는다. GameSettingsApplier가 하나 만들어 들고 있다.
//
// 어디를 바꾸나:
//   - URP 설정 파일(PC_RPAsset): 그림자 거리·해상도·단계 수, 렌더 배율
//   - URP 렌더러(PC_Renderer)의 SSAO 기능: 주변 그림자 켜기/끄기
//   - 해(RenderSettings.sun): 그림자 없음 / 단단한 그림자 / 부드러운 그림자
//   - 씬 안개(RenderSettings.fog...)와 카메라 그리는 거리(farClipPlane)
//   - 카메라: 시야각, AA 방식
//   - 밝기: 게임이 직접 만든 후처리 볼륨(Volume) 하나의 노출값. 씬의 후처리 파일은 건드리지 않는다.
//
// 에디터 주의: 에디터에서 Play 중에 URP 설정 파일 값을 바꾸면 Play를 꺼도 파일에 남는다.
//   그래서 처음 값을 기억해 두었다가 Play가 끝날 때(Application.quitting) 되돌린다.
//   (빌드한 게임에서는 파일이 바뀌지 않으므로 되돌릴 필요가 없다)
// =============================================================================
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

public class GraphicsSettingsApplier
{
    // 볼 수 있는 거리 배율 (가까이 / 보통 /멀리). 씬이 처음 정해 둔 안개·카메라 거리에 곱한다.
    // 보통(1)은 지금 테스트 맵 모습 그대로 (안개 140m에서 끝, 150m까지 그림).
    private static readonly float[] ViewDistanceScales = { 0.75f, 1f, 1.5f };

    // 밝기 1칸(-1 ~ +1)이 노출값(EV)으로 얼마인지. 0.8이면 가장 밝게 해도 약 1.7배 밝기라 눈이 부시지 않다.
    private const float BrightnessToExposure = 0.8f;

    // 밝기 볼륨이 씬 후처리보다 나중에(위에) 적용되게 하는 순서. 숫자가 클수록 나중.
    private const float BrightnessVolumePriority = 100f;

    private readonly UniversalRenderPipelineAsset pipelineAsset;
    private readonly ScriptableRendererFeature ambientOcclusionFeature;

    // 에디터에서 Play가 끝날 때 되돌릴 처음 값
    private readonly float originalShadowDistance;
    private readonly int originalShadowResolution;
    private readonly int originalShadowCascades;
    private readonly float originalRenderScale;
    private readonly bool originalAmbientOcclusion;

    // 씬이 처음 정해 둔 안개·거리 값 (씬이 바뀔 때마다 다시 기억한다)
    private bool sceneFogEnabled;
    private float sceneFogStart;
    private float sceneFogEnd;
    private float sceneFarClip;
    private Camera sceneCamera;
    private LightShadows sceneSunShadows;
    private Light sceneSun;

    private readonly ColorAdjustments brightnessOverride;

    public GraphicsSettingsApplier(Transform owner)
    {
        // GraphicsSettings.currentRenderPipeline: 지금 품질 단계가 쓰는 URP 설정 파일
        pipelineAsset = GraphicsSettings.currentRenderPipeline as UniversalRenderPipelineAsset;
        if (pipelineAsset == null)
        {
            Debug.LogWarning("[GraphicsSettingsApplier] URP 설정 파일을 찾지 못해 그림자·렌더 배율 설정을 건너뜁니다.");
        }
        else
        {
            ambientOcclusionFeature = FindAmbientOcclusionFeature(pipelineAsset);

            originalShadowDistance = pipelineAsset.shadowDistance;
            originalShadowResolution = pipelineAsset.mainLightShadowmapResolution;
            originalShadowCascades = pipelineAsset.shadowCascadeCount;
            originalRenderScale = pipelineAsset.renderScale;
            originalAmbientOcclusion = ambientOcclusionFeature != null && ambientOcclusionFeature.isActive;

#if UNITY_EDITOR
            Application.quitting += RestoreEditorAssets;
#endif
        }

        brightnessOverride = CreateBrightnessVolume(owner);
    }

    /// <summary>
    /// 새 씬이 열리면 부른다. 씬이 정해 둔 안개·카메라 거리·해 그림자를 "보통" 기준값으로 기억한다.
    /// </summary>
    public void CaptureSceneDefaults()
    {
        sceneFogEnabled = RenderSettings.fog;
        sceneFogStart = RenderSettings.fogStartDistance;
        sceneFogEnd = RenderSettings.fogEndDistance;

        // Camera.main은 유니티가 기억해 두는 값이라 가볍다. 그래도 씬이 바뀔 때만 찾는다.
        sceneCamera = Camera.main;
        sceneFarClip = sceneCamera != null ? sceneCamera.farClipPlane : 0f;

        sceneSun = RenderSettings.sun;
        sceneSunShadows = sceneSun != null ? sceneSun.shadows : LightShadows.None;
    }

    /// <summary>
    /// 지역 분위기가 바뀌어 씬의 안개 거리가 달라졌을 때 부른다 (RegionLookSwitcher, F6).
    /// 기준값만 바꾸고, 설정(그리는 거리 배율)은 다음 Apply에서 그대로 곱해진다.
    /// </summary>
    public void SetSceneFog(float start, float end)
    {
        sceneFogStart = start;
        sceneFogEnd = end;
    }

    public void Apply(GameSettingsData settings)
    {
        ApplyShadows(settings.shadowQuality);
        ApplyViewDistanceAndFog(settings);

        if (ambientOcclusionFeature != null)
        {
            ambientOcclusionFeature.SetActive(settings.ambientOcclusion);
        }
        if (pipelineAsset != null)
        {
            pipelineAsset.renderScale = settings.renderScale;
        }

        if (sceneCamera != null)
        {
            sceneCamera.fieldOfView = settings.fieldOfView;
            ApplyAntiAliasing(sceneCamera, settings.antiAliasing);
        }

        if (brightnessOverride != null)
        {
            brightnessOverride.postExposure.Override(settings.brightness * BrightnessToExposure);
        }
    }

    private void ApplyShadows(ShadowQualityOption quality)
    {
        // 해 그림자 모양: 씬이 원래 그림자를 안 쓰면(None) 설정과 상관없이 켜지 않는다.
        if (sceneSun != null && sceneSunShadows != LightShadows.None)
        {
            switch (quality)
            {
                case ShadowQualityOption.Off: sceneSun.shadows = LightShadows.None; break;
                case ShadowQualityOption.Low: sceneSun.shadows = LightShadows.Hard; break; // 단단한 그림자가 더 싸다
                default: sceneSun.shadows = LightShadows.Soft; break;
            }
        }

        if (pipelineAsset == null)
        {
            return;
        }

        // 그림자 거리(m) / 그림자 지도 해상도(px) / 단계(cascade) 수
        //   단계 수가 많을수록 가까운 그림자가 선명하지만 그만큼 그림자를 여러 번 그린다.
        switch (quality)
        {
            case ShadowQualityOption.Off:
                break; // 해가 그림자를 안 쓰므로 나머지는 상관없다
            case ShadowQualityOption.Low:
                SetShadowMap(35f, 1024, 1);
                break;
            case ShadowQualityOption.Medium:
                SetShadowMap(50f, 2048, 2);
                break;
            case ShadowQualityOption.High:
                SetShadowMap(80f, 4096, 4);
                break;
        }
    }

    private void SetShadowMap(float distance, int resolution, int cascades)
    {
        pipelineAsset.shadowDistance = distance;
        pipelineAsset.mainLightShadowmapResolution = resolution;
        pipelineAsset.shadowCascadeCount = cascades;
    }

    private void ApplyViewDistanceAndFog(GameSettingsData settings)
    {
        float scale = ViewDistanceScales[(int)settings.viewDistance];

        // 씬이 원래 안개를 안 쓰면 설정으로 켜지 않는다 (안개 색이 정해지지 않은 씬일 수 있어서).
        RenderSettings.fog = sceneFogEnabled && settings.fog;
        RenderSettings.fogStartDistance = sceneFogStart * scale;
        RenderSettings.fogEndDistance = sceneFogEnd * scale;

        if (sceneCamera != null && sceneFarClip > 0f)
        {
            // 안개가 덮는 거리까지만 그린다. 안개 너머는 어차피 안 보이므로 그리면 낭비다.
            sceneCamera.farClipPlane = sceneFarClip * scale;
        }
    }

    private static void ApplyAntiAliasing(Camera camera, AntiAliasingOption option)
    {
        UniversalAdditionalCameraData cameraData = camera.GetUniversalAdditionalCameraData();
        switch (option)
        {
            case AntiAliasingOption.Off:
                cameraData.antialiasing = AntialiasingMode.None;
                break;
            case AntiAliasingOption.Fxaa:
                cameraData.antialiasing = AntialiasingMode.FastApproximateAntialiasing;
                break;
            case AntiAliasingOption.Smaa:
                cameraData.antialiasing = AntialiasingMode.SubpixelMorphologicalAntiAliasing;
                cameraData.antialiasingQuality = AntialiasingQuality.High;
                break;
        }
    }

    // 밝기만 바꾸는 후처리 볼륨을 하나 만든다.
    // 씬의 후처리 파일(PP_DuskPastel)을 직접 고치면 에디터에서 파일이 바뀌어 버리므로, 메모리에만 있는 볼륨을 따로 둔다.
    private static ColorAdjustments CreateBrightnessVolume(Transform owner)
    {
        GameObject volumeObject = new GameObject("BrightnessVolume");
        volumeObject.transform.SetParent(owner, false);

        Volume volume = volumeObject.AddComponent<Volume>();
        volume.isGlobal = true;
        volume.priority = BrightnessVolumePriority;

        // volume.profile을 읽으면 메모리 전용 사본이 생긴다. 여기에 노출값 하나만 덮어쓴다.
        // (대비·채도 같은 다른 값은 Override하지 않으므로 씬 후처리 값이 그대로 쓰인다)
        VolumeProfile profile = volume.profile;
        ColorAdjustments adjustments = profile.Add<ColorAdjustments>(false);
        adjustments.postExposure.Override(0f);
        return adjustments;
    }

    private static ScriptableRendererFeature FindAmbientOcclusionFeature(UniversalRenderPipelineAsset asset)
    {
        // 렌더러 목록 → 각 렌더러의 기능 목록에서 SSAO를 찾는다. 처음 한 번만 실행된다.
        foreach (ScriptableRendererData rendererData in asset.rendererDataList)
        {
            if (rendererData == null)
            {
                continue;
            }
            foreach (ScriptableRendererFeature feature in rendererData.rendererFeatures)
            {
                if (feature is ScreenSpaceAmbientOcclusion)
                {
                    return feature;
                }
            }
        }
        return null;
    }

#if UNITY_EDITOR
    private void RestoreEditorAssets()
    {
        Application.quitting -= RestoreEditorAssets;
        pipelineAsset.shadowDistance = originalShadowDistance;
        pipelineAsset.mainLightShadowmapResolution = originalShadowResolution;
        pipelineAsset.shadowCascadeCount = originalShadowCascades;
        pipelineAsset.renderScale = originalRenderScale;
        if (ambientOcclusionFeature != null)
        {
            ambientOcclusionFeature.SetActive(originalAmbientOcclusion);
        }
    }
#endif
}
