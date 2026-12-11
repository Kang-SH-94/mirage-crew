// =============================================================================
// RegionLightingSetup.cs  (에디터 전용)
// 역할: 지역 분위기 세 벌(A 황혼 협곡, B 안개 고원, C 노을 산악)의 하늘·해·주변광·안개·후처리를 만들고,
//       씬에 RegionLookSwitcher(F6으로 바꾸기)를 놓아 머티리얼 세 벌과 함께 연결한다.
// 붙이는 곳: 어디에도 붙이지 않는다. TestMapBuilder가 불러 쓴다. (예전 DuskLightingSetup을 대신한다)
//
// 눈 피로 방지 (CLAUDE.md 11번):
//   - 대비는 조금만 올리고(최대 +8), 채도는 낮게. 빛 번짐(Bloom)과 가장자리 어둡게(Vignette)는 약하게.
//   - 그림자는 새까맣지 않게 주변광으로 색을 넣는다 (산악은 푸른 그림자, 협곡은 붉은 그림자, 고원은 회청색).
//   - 톤매핑(Neutral): 해가 비치는 밝은 곳이 하얗게 날아가지 않고 부드럽게 눌린다.
//
// 이미 있는 하늘 머티리얼과 후처리 파일은 다시 만들지 않는다 (손으로 바꾼 값을 지키기 위해).
// 코드대로 되돌리려면 Art/Materials/Map/Sky, Art/PostProcessing 폴더를 지우고 Build Test Map을 다시 누른다.
// =============================================================================
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

public static class RegionLightingSetup
{
    private const string SkyFolder = "Assets/_Project/Art/Materials/Map/Sky";
    private const string PostProcessFolder = "Assets/_Project/Art/PostProcessing";

    // 테스트 맵이 처음 켜질 때의 지역 (C 노을 산악). 맵 머티리얼도 이 지역 것으로 만든다.
    public const RegionStyle StartRegion = RegionStyle.Alpine;

    // 지역 하나의 빛 설정 숫자. 색은 "#RRGGBB".
    private struct LightingValues
    {
        public string debugName;
        public Vector3 sunEuler;
        public string sunColor;
        public float sunIntensity;
        public float shadowStrength;
        public string ambientSky, ambientEquator, ambientGround;
        public string fogColor;
        public float fogStart, fogEnd;
        // 하늘 (DuskGradientSky 셰이더)
        public string skyTop, skyMiddle, skyHorizon, skyGround, sunGlow;
        public float sunGlowStrength;
        // 후처리
        public float contrast, saturation, postExposure;
        public string colorFilter, splitShadows, splitHighlights;
    }

    private static LightingValues ValuesFor(RegionStyle region)
    {
        switch (region)
        {
            case RegionStyle.Canyon:
                // 낮게 깔린 주황 노을, 붉은 사암에 긴 그림자. 먼 곳은 먼지 낀 살구빛.
                return new LightingValues
                {
                    debugName = "A 황혼 협곡",
                    sunEuler = new Vector3(14f, 110f, 0f), sunColor = "#FFB47E", sunIntensity = 1.7f, shadowStrength = 0.85f,
                    ambientSky = "#6E6684", ambientEquator = "#B88468", ambientGround = "#4E3830",
                    fogColor = "#C39072", fogStart = 35f, fogEnd = 190f,
                    skyTop = "#3A3858", skyMiddle = "#A86C58", skyHorizon = "#EFA26C", skyGround = "#5E4238",
                    sunGlow = "#FFC080", sunGlowStrength = 0.5f,
                    contrast = 6f, saturation = -4f, postExposure = 0.15f,
                    colorFilter = "#FFF2E6", splitShadows = "#6A5A78", splitHighlights = "#F0B07A",
                };
            case RegionStyle.Highland:
                // 해가 안개에 가려 빛이 부드럽다. 가까운 곳만 또렷하고 먼 숲은 회청색 안개에 잠긴다.
                return new LightingValues
                {
                    debugName = "B 안개 고원",
                    sunEuler = new Vector3(38f, 140f, 0f), sunColor = "#E6E0D4", sunIntensity = 0.9f, shadowStrength = 0.55f,
                    ambientSky = "#8A949E", ambientEquator = "#88908A", ambientGround = "#3C423E",
                    fogColor = "#98A2A6", fogStart = 6f, fogEnd = 85f,
                    skyTop = "#5C6A76", skyMiddle = "#8A969C", skyHorizon = "#B2BABA", skyGround = "#687070",
                    sunGlow = "#E8E4DA", sunGlowStrength = 0.15f,
                    contrast = 0f, saturation = -14f, postExposure = 0.2f,
                    colorFilter = "#EAF0F2", splitShadows = "#5A6A78", splitHighlights = "#D8D4C8",
                };
            default:
                // 따뜻한 낮은 해 + 푸른 그림자. 바위·숲이 또렷하고 먼 산은 노을빛 안개.
                return new LightingValues
                {
                    debugName = "C 노을 산악",
                    sunEuler = new Vector3(20f, 120f, 0f), sunColor = "#FFC89C", sunIntensity = 1.5f, shadowStrength = 0.85f,
                    ambientSky = "#6A7A9C", ambientEquator = "#A88C80", ambientGround = "#443C40",
                    fogColor = "#B49890", fogStart = 25f, fogEnd = 160f,
                    skyTop = "#34456A", skyMiddle = "#8C788A", skyHorizon = "#E6A47C", skyGround = "#584E56",
                    sunGlow = "#FFD0A0", sunGlowStrength = 0.45f,
                    contrast = 8f, saturation = -6f, postExposure = 0.15f,
                    colorFilter = "#FFFFFF", splitShadows = "#5A6E8C", splitHighlights = "#E8B48A",
                };
        }
    }

    /// <summary>
    /// 세 지역 분위기를 만들어 RegionLookSwitcher에 넣고, 시작 지역(C)을 바로 입힌다 (Scene 창에서도 보이게).
    /// regionMaterials: RegionStyle 순서(Canyon, Highland, Alpine)의 머티리얼 세 벌.
    /// </summary>
    public static RegionLookSwitcher Apply(Camera camera, Light sun, TestMapMaterials[] regionMaterials, InstancedGrassRenderer grass)
    {
        if (sun != null)
        {
            sun.name = "Sun";
            // 부드러운 그림자. 품질은 그래픽 설정(GraphicsPresets)이 정한다.
            sun.shadows = LightShadows.Soft;
            RenderSettings.sun = sun;
        }

        RegionStyle[] styles = { RegionStyle.Canyon, RegionStyle.Highland, RegionStyle.Alpine };
        RegionLookSwitcher.RegionLook[] looks = new RegionLookSwitcher.RegionLook[styles.Length];
        for (int i = 0; i < styles.Length; i++)
        {
            LightingValues v = ValuesFor(styles[i]);
            looks[i] = new RegionLookSwitcher.RegionLook
            {
                debugName = v.debugName,
                slotMaterials = regionMaterials[i].AllSlots(),
                skybox = CreateOrLoadSky(styles[i], v),
                postProfile = CreateOrLoadPostProfile(styles[i], v),
                sunEuler = v.sunEuler,
                sunColor = Hex(v.sunColor),
                sunIntensity = v.sunIntensity,
                shadowStrength = v.shadowStrength,
                ambientSky = Hex(v.ambientSky),
                ambientEquator = Hex(v.ambientEquator),
                ambientGround = Hex(v.ambientGround),
                fogColor = Hex(v.fogColor),
                fogStart = v.fogStart,
                fogEnd = v.fogEnd,
            };
        }

        // 안개 방식: 직선(Linear)이 가장 싸고, 그래픽 설정의 "그리는 거리"가 시작·끝 거리를 늘린다.
        RenderSettings.fog = true;
        RenderSettings.fogMode = FogMode.Linear;

        GameObject volumeObject = new GameObject("PostProcessVolume");
        Volume volume = volumeObject.AddComponent<Volume>();
        volume.isGlobal = true;
        if (camera != null)
        {
            // 카메라가 후처리를 그리도록 켠다 (URP는 카메라마다 따로 켜야 한다)
            camera.GetUniversalAdditionalCameraData().renderPostProcessing = true;
        }

        GameObject switcherObject = new GameObject("RegionLook");
        RegionLookSwitcher switcher = switcherObject.AddComponent<RegionLookSwitcher>();
        int startIndex = System.Array.IndexOf(styles, StartRegion);
        switcher.SetRegions(looks, startIndex, sun, volume, grass);

        // 만들 때도 시작 지역을 입혀 둔다 (Play 전 Scene 창 모습 = 게임 첫 모습)
        ApplyInEditor(looks[startIndex], sun, volume);
        return switcher;
    }

    private static void ApplyInEditor(RegionLookSwitcher.RegionLook look, Light sun, Volume volume)
    {
        if (sun != null)
        {
            sun.transform.rotation = Quaternion.Euler(look.sunEuler);
            sun.color = look.sunColor;
            sun.intensity = look.sunIntensity;
            sun.shadowStrength = look.shadowStrength;
        }
        RenderSettings.ambientMode = AmbientMode.Trilight;
        RenderSettings.ambientSkyColor = look.ambientSky;
        RenderSettings.ambientEquatorColor = look.ambientEquator;
        RenderSettings.ambientGroundColor = look.ambientGround;
        RenderSettings.fogColor = look.fogColor;
        RenderSettings.fogStartDistance = look.fogStart;
        RenderSettings.fogEndDistance = look.fogEnd;
        RenderSettings.skybox = look.skybox;
        volume.sharedProfile = look.postProfile;
        DynamicGI.UpdateEnvironment();
    }

    private static Material CreateOrLoadSky(RegionStyle region, LightingValues v)
    {
        string path = SkyFolder + "/M_Sky_" + region + ".mat";
        Material sky = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (sky != null)
        {
            return sky;
        }
        Shader shader = Shader.Find("Mirage Crew/Dusk Gradient Sky");
        if (shader == null)
        {
            Debug.LogError("[RegionLightingSetup] 하늘 셰이더를 찾지 못했습니다: Art/Shaders/DuskGradientSky.shader");
            return null;
        }
        EditorAssetUtility.EnsureFolder(SkyFolder);
        sky = new Material(shader);
        sky.SetColor("_TopColor", Hex(v.skyTop));
        sky.SetColor("_MiddleColor", Hex(v.skyMiddle));
        sky.SetColor("_HorizonColor", Hex(v.skyHorizon));
        sky.SetColor("_GroundColor", Hex(v.skyGround));
        sky.SetColor("_SunGlowColor", Hex(v.sunGlow));
        sky.SetFloat("_SunGlowStrength", v.sunGlowStrength);
        AssetDatabase.CreateAsset(sky, path);
        return sky;
    }

    private static VolumeProfile CreateOrLoadPostProfile(RegionStyle region, LightingValues v)
    {
        string path = PostProcessFolder + "/PP_Region_" + region + ".asset";
        VolumeProfile profile = AssetDatabase.LoadAssetAtPath<VolumeProfile>(path);
        if (profile != null)
        {
            return profile;
        }
        EditorAssetUtility.EnsureFolder(PostProcessFolder);
        profile = ScriptableObject.CreateInstance<VolumeProfile>();
        AssetDatabase.CreateAsset(profile, path);

        // 톤매핑: 밝은 곳을 부드럽게 눌러 사진 질감이 하얗게 날아가지 않게
        Tonemapping tonemapping = profile.Add<Tonemapping>(false);
        tonemapping.mode.Override(TonemappingMode.Neutral);
        AssetDatabase.AddObjectToAsset(tonemapping, profile);

        // 빛 번짐: 아주 밝은 것(모닥불 불씨, 해 반사)만 살짝
        Bloom bloom = profile.Add<Bloom>(false);
        bloom.threshold.Override(1.1f);
        bloom.intensity.Override(0.2f);
        bloom.scatter.Override(0.6f);
        AssetDatabase.AddObjectToAsset(bloom, profile);

        // 화면 가장자리를 아주 약간 어둡게: 시선이 가운데(캐릭터)로 모인다
        Vignette vignette = profile.Add<Vignette>(false);
        vignette.color.Override(Hex("#20181C"));
        vignette.intensity.Override(0.2f);
        vignette.smoothness.Override(0.5f);
        AssetDatabase.AddObjectToAsset(vignette, profile);

        // 지역 색: 대비는 조금만, 채도는 낮게 (눈 피로 방지)
        ColorAdjustments color = profile.Add<ColorAdjustments>(false);
        color.postExposure.Override(v.postExposure);
        color.contrast.Override(v.contrast);
        color.saturation.Override(v.saturation);
        color.colorFilter.Override(Hex(v.colorFilter));
        AssetDatabase.AddObjectToAsset(color, profile);

        // 그림자는 차갑게, 밝은 곳은 따뜻하게 (영화 같은 저녁빛). 아주 약하게만 섞인다.
        SplitToning split = profile.Add<SplitToning>(false);
        split.shadows.Override(Hex(v.splitShadows));
        split.highlights.Override(Hex(v.splitHighlights));
        split.balance.Override(0f);
        AssetDatabase.AddObjectToAsset(split, profile);

        EditorUtility.SetDirty(profile);
        AssetDatabase.SaveAssets();
        return profile;
    }

    private static Color Hex(string hex)
    {
        return TestMapMaterials.HexColor(hex);
    }
}
