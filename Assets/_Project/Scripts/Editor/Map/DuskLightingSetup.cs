// =============================================================================
// DuskLightingSetup.cs  (에디터 전용)
// 역할: 씬의 하늘, 해(주 조명), 주변광, 안개, 후처리(빛 번짐, 화면 가장자리 어둡게)를 "노을 파스텔"로 맞춘다.
// 붙이는 곳: 어디에도 붙이지 않는다. TestMapBuilder가 불러 쓴다.
//
// 눈 피로 방지 (CLAUDE.md 11번):
//   - 해는 낮게 떠 있지만 너무 밝지 않게, 그림자도 너무 새까맣지 않게(그림자 세기 0.7).
//   - 빛 번짐(Bloom)과 가장자리 어둡게(Vignette)는 아주 약하게. 나중에 설정 메뉴에서 끌 수 있게 한다.
//   - 안개가 먼 곳을 부드럽게 덮어 화면이 복잡해 보이지 않게 하고, 먼 물체를 덜 그려도 티가 덜 난다.
//
// 이미 있는 하늘 머티리얼과 후처리 설정 파일은 다시 만들지 않는다 (손으로 바꾼 값을 지키기 위해).
// =============================================================================
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

public static class DuskLightingSetup
{
    private const string SkyMaterialFolder = "Assets/_Project/Art/Materials/Map";
    private const string SkyMaterialPath = SkyMaterialFolder + "/M_DuskSky.mat";
    private const string PostProcessFolder = "Assets/_Project/Art/PostProcessing";
    private const string PostProcessPath = PostProcessFolder + "/PP_DuskPastel.asset";

    public static void Apply(Camera camera, Light sun)
    {
        SetupSky();
        SetupSun(sun);
        SetupAmbientAndFog();
        SetupPostProcessing(camera);
    }

    private static void SetupSky()
    {
        Material sky = AssetDatabase.LoadAssetAtPath<Material>(SkyMaterialPath);
        if (sky == null)
        {
            Shader shader = Shader.Find("Mirage Crew/Dusk Gradient Sky");
            if (shader == null)
            {
                Debug.LogError("[DuskLightingSetup] 하늘 셰이더를 찾지 못했습니다: Art/Shaders/DuskGradientSky.shader");
                return;
            }
            EditorAssetUtility.EnsureFolder(SkyMaterialFolder);
            sky = new Material(shader);
            AssetDatabase.CreateAsset(sky, SkyMaterialPath);
        }
        RenderSettings.skybox = sky;
    }

    private static void SetupSun(Light sun)
    {
        if (sun == null)
        {
            return;
        }
        sun.name = "Sun";
        // 해가 북서쪽 낮은 곳(높이 24도)에 있다. 그림자가 길게 남동쪽으로 늘어진다.
        // 시작 지점에서 북쪽(다리 쪽)을 보면 왼쪽 앞 하늘이 노을빛으로 밝다.
        sun.transform.rotation = Quaternion.Euler(24f, 120f, 0f);
        sun.color = TestMapMaterials.HexColor("#FFD2B0");
        sun.intensity = 1.25f;
        // 부드러운 그림자: 저녁 분위기에 어울린다. 저사양에서 무거우면 설정 메뉴의 그림자 품질로 낮춘다.
        sun.shadows = LightShadows.Soft;
        sun.shadowStrength = 0.7f;
        RenderSettings.sun = sun;
    }

    private static void SetupAmbientAndFog()
    {
        // 주변광 3색: 위(하늘)는 라벤더, 옆(지평선)은 장밋빛, 아래(땅 반사)는 어두운 보라.
        // 그림자 속도 새까맣지 않고 보랏빛으로 물들어 저녁 느낌이 난다.
        RenderSettings.ambientMode = AmbientMode.Trilight;
        RenderSettings.ambientSkyColor = TestMapMaterials.HexColor("#9C93C4");
        RenderSettings.ambientEquatorColor = TestMapMaterials.HexColor("#C9A0A6");
        RenderSettings.ambientGroundColor = TestMapMaterials.HexColor("#6A6478");

        // 직선(Linear) 안개가 가장 싸다. 30m부터 서서히 흐려져 140m에서 하늘색에 묻힌다.
        RenderSettings.fog = true;
        RenderSettings.fogMode = FogMode.Linear;
        RenderSettings.fogColor = TestMapMaterials.HexColor("#C7A6B8");
        RenderSettings.fogStartDistance = 30f;
        RenderSettings.fogEndDistance = 140f;

        // 하늘 반사·주변광 계산을 새 설정으로 다시 한다.
        DynamicGI.UpdateEnvironment();
    }

    private static void SetupPostProcessing(Camera camera)
    {
        VolumeProfile profile = AssetDatabase.LoadAssetAtPath<VolumeProfile>(PostProcessPath);
        if (profile == null)
        {
            EditorAssetUtility.EnsureFolder(PostProcessFolder);
            profile = ScriptableObject.CreateInstance<VolumeProfile>();
            AssetDatabase.CreateAsset(profile, PostProcessPath);

            // 빛 번짐: 아주 밝은 것(모닥불 불씨, 해 반사)만 살짝 번지게
            Bloom bloom = profile.Add<Bloom>(false);
            bloom.threshold.Override(1.1f);
            bloom.intensity.Override(0.25f);
            bloom.scatter.Override(0.6f);
            AssetDatabase.AddObjectToAsset(bloom, profile);

            // 화면 가장자리를 아주 약간 어둡게: 시선이 가운데(캐릭터)로 모인다
            Vignette vignette = profile.Add<Vignette>(false);
            vignette.color.Override(TestMapMaterials.HexColor("#3E3550"));
            vignette.intensity.Override(0.18f);
            vignette.smoothness.Override(0.5f);
            AssetDatabase.AddObjectToAsset(vignette, profile);

            // 대비와 채도를 조금 낮춰 눈이 편하게
            ColorAdjustments color = profile.Add<ColorAdjustments>(false);
            color.contrast.Override(-6f);
            color.saturation.Override(-6f);
            AssetDatabase.AddObjectToAsset(color, profile);

            EditorUtility.SetDirty(profile);
            AssetDatabase.SaveAssets();
        }

        GameObject volumeObject = new GameObject("PostProcessVolume");
        Volume volume = volumeObject.AddComponent<Volume>();
        volume.isGlobal = true;
        volume.sharedProfile = profile;

        // 카메라가 후처리를 그리도록 켠다 (URP는 카메라마다 따로 켜야 한다)
        if (camera != null)
        {
            camera.GetUniversalAdditionalCameraData().renderPostProcessing = true;
        }
    }
}
