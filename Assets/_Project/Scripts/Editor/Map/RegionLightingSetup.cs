// =============================================================================
// RegionLightingSetup.cs  (에디터 전용)
// 역할: 지역 분위기(A 황혼 협곡, B 안개 고원, C 노을 산악, D 어두운 동굴, E 지하 던전, F 숲속 유적,
//       G 소금 사막, H 포자 버섯 늪, I 버려진 광산)의
//       하늘·해·주변광·안개·후처리를 만들고, 씬에 RegionLookSwitcher(F6으로 바꾸기)를 놓아 머티리얼과 함께 연결한다.
//       동굴·던전처럼 어두운 지역은 해를 끄고 대원 랜턴을 켠다 (needsLantern).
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
        // 어두운 지역: 대원 랜턴을 켠다 (CrewLantern)
        public bool needsLantern;
    }

    private static LightingValues ValuesFor(RegionStyle region)
    {
        switch (region)
        {
            case RegionStyle.Cave:
                // 가장 어두운 곳. 해는 끄고(동굴 안은 하늘이 안 보인다) 대원 랜턴과 천장 틈 빛, 빛 버섯으로만 본다.
                // 그래도 완전한 검정은 길이 안 보이고 눈이 피로하다: 주변광을 아주 낮은 푸른 회색으로 남겨 벽 윤곽은 보이게.
                // 안개는 "어둠" 역할: 가까운 곳부터 짙은 남색으로 사라진다.
                return new LightingValues
                {
                    debugName = "D 어두운 동굴",
                    sunEuler = new Vector3(60f, 120f, 0f), sunColor = "#FFC89C", sunIntensity = 0f, shadowStrength = 0f,
                    ambientSky = "#323A48", ambientEquator = "#2A303C", ambientGround = "#1C1F26", // 살짝 올림: 랜턴이 안 닿는 벽 윤곽도 읽히게 (번쩍임 없이 은은하게)
                    fogColor = "#0C0E14", fogStart = 8f, fogEnd = 44f, // 안개가 4m부터 어둠으로 먹어 랜턴 빛이 닿는 곳까지 묻혔다
                    skyTop = "#2A2E44", skyMiddle = "#5A5068", skyHorizon = "#A07A72", skyGround = "#101014",
                    sunGlow = "#E0B090", sunGlowStrength = 0.2f,
                    contrast = 4f, saturation = -8f, postExposure = 0.45f,
                    colorFilter = "#F4F2F0", splitShadows = "#4A5A78", splitHighlights = "#F0B880",
                    needsLantern = true,
                };
            case RegionStyle.Dungeon:
                // 벽 횃불이 띄엄띄엄 밝히는 돌 복도. 횃불 사이는 어둡고 따뜻한 갈색 그림자.
                return new LightingValues
                {
                    debugName = "E 지하 던전",
                    sunEuler = new Vector3(60f, 120f, 0f), sunColor = "#FFC89C", sunIntensity = 0f, shadowStrength = 0f,
                    ambientSky = "#2E2A2E", ambientEquator = "#2A2420", ambientGround = "#181412",
                    fogColor = "#120E0E", fogStart = 6f, fogEnd = 42f,
                    skyTop = "#141216", skyMiddle = "#1A1618", skyHorizon = "#221C1C", skyGround = "#0E0C0C",
                    sunGlow = "#000000", sunGlowStrength = 0f,
                    contrast = 5f, saturation = -6f, postExposure = 0.35f,
                    colorFilter = "#FFF4EA", splitShadows = "#4E4A60", splitHighlights = "#F0A870",
                    needsLantern = true,
                };
            case RegionStyle.Ruins:
                // 숲에 묻힌 돌 신전. 낮게 깔린 노을 해가 기둥 사이로 긴 그림자를 만든다. 바깥이라 랜턴은 필요 없다.
                return new LightingValues
                {
                    debugName = "F 숲속 유적",
                    sunEuler = new Vector3(36f, 245f, 0f), sunColor = "#FFBE8C", sunIntensity = 1.5f, shadowStrength = 0.85f,
                    ambientSky = "#6A7090", ambientEquator = "#9C8478", ambientGround = "#3E3A36",
                    fogColor = "#A89088", fogStart = 20f, fogEnd = 130f,
                    skyTop = "#34406A", skyMiddle = "#8A7486", skyHorizon = "#E8A27A", skyGround = "#504A4C",
                    sunGlow = "#FFC898", sunGlowStrength = 0.45f,
                    contrast = 6f, saturation = -6f, postExposure = 0.15f,
                    colorFilter = "#FFFAF4", splitShadows = "#56688A", splitHighlights = "#E8B088",
                };
            case RegionStyle.SaltFlats:
                // G 소금 사막: 깊은 푸른 저녁 하늘 아래 지평선만 주황으로 탄다. 흰 소금 바닥에 푸른 그림자, 어두운 바위섬이 또렷하다.
                // 해 색은 거의 흰빛(살짝 따뜻하게): 주황 해를 쓰면 소금이 모래처럼 누렇게 보인다 (시안 확인).
                // 파스텔이 아니라 차가운 하늘 + 뜨거운 지평선의 강한 대비로 다른 지역과 구분한다 (사용자 2026-12: 파스텔에 매이지 않기).
                // 소금이 빛을 많이 되돌리므로 노출은 조금 내린다 (하얀 바닥에 눈이 부시지 않게).
                return new LightingValues
                {
                    debugName = "G 소금 사막",
                    sunEuler = new Vector3(32f, 250f, 0f), sunColor = "#FFDEC4", sunIntensity = 1.45f, shadowStrength = 0.85f,
                    ambientSky = "#4E6488", ambientEquator = "#A08070", ambientGround = "#5A5050",
                    fogColor = "#9AA4B0", fogStart = 50f, fogEnd = 240f,
                    skyTop = "#1E3050", skyMiddle = "#4A6A86", skyHorizon = "#E8A070", skyGround = "#6E625C",
                    sunGlow = "#FFC088", sunGlowStrength = 0.55f,
                    contrast = 8f, saturation = 0f, postExposure = -0.1f,
                    colorFilter = "#FFF8F0", splitShadows = "#3E5A80", splitHighlights = "#F0A060",
                };
            case RegionStyle.SporeBog:
                // H 포자 버섯 늪: 해는 안개에 가려 희미하다. 가까운 곳만 보이고 먼 곳은 녹회색 안개. 포자가 떠다닌다.
                return new LightingValues
                {
                    debugName = "H 포자 버섯 늪",
                    sunEuler = new Vector3(32f, 200f, 0f), sunColor = "#D8D0B8", sunIntensity = 0.8f, shadowStrength = 0.5f,
                    ambientSky = "#6E7A78", ambientEquator = "#6E7466", ambientGround = "#2E3430",
                    fogColor = "#7E8A7E", fogStart = 6f, fogEnd = 90f,
                    skyTop = "#3E4A54", skyMiddle = "#6A7470", skyHorizon = "#9AA08A", skyGround = "#4A524A",
                    sunGlow = "#D8D4B0", sunGlowStrength = 0.15f,
                    contrast = 2f, saturation = -10f, postExposure = 0.2f,
                    colorFilter = "#EEF2E8", splitShadows = "#4E5E6A", splitHighlights = "#D8D0A8",
                };
            case RegionStyle.Mine:
                // I 버려진 노천 광산: 해가 막 진 푸른 저녁(블루 아워). 하늘 아래 띠만 옅은 주황, 땅과 벽은 차가운 회청색 그늘.
                // 운반로 등불의 따뜻한 빛이 차가운 구덩이 속에서 길을 보여 준다 (주황 노을인 A 협곡과 확실히 다르게).
                return new LightingValues
                {
                    debugName = "I 버려진 광산",
                    sunEuler = new Vector3(32f, 100f, 0f), sunColor = "#E8C8A8", sunIntensity = 1.1f, shadowStrength = 0.75f,
                    ambientSky = "#5A6478", ambientEquator = "#7A7068", ambientGround = "#3A3430",
                    fogColor = "#6E7482", fogStart = 40f, fogEnd = 240f, // 구덩이 건너편 벽(100m 남짓)이 먼지 속에 묻히지 않게
                    skyTop = "#2E3448", skyMiddle = "#5E6478", skyHorizon = "#C09080", skyGround = "#3A3634",
                    sunGlow = "#F0C090", sunGlowStrength = 0.3f,
                    contrast = 8f, saturation = -8f, postExposure = 0.2f,
                    colorFilter = "#F0EEF0", splitShadows = "#4A5668", splitHighlights = "#E0B890",
                };
            case RegionStyle.Canyon:
                // 낮게 깔린 주황 노을, 붉은 사암에 긴 그림자. 먼 곳은 먼지 낀 살구빛.
                return new LightingValues
                {
                    debugName = "A 황혼 협곡",
                    sunEuler = new Vector3(36f, 110f, 0f), sunColor = "#FFB47E", sunIntensity = 1.7f, shadowStrength = 0.85f,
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
                    sunEuler = new Vector3(36f, 120f, 0f), sunColor = "#FFC89C", sunIntensity = 1.5f, shadowStrength = 0.85f,
                    ambientSky = "#6A7A9C", ambientEquator = "#A88C80", ambientGround = "#443C40",
                    fogColor = "#B49890", fogStart = 25f, fogEnd = 160f,
                    skyTop = "#34456A", skyMiddle = "#8C788A", skyHorizon = "#E6A47C", skyGround = "#584E56",
                    sunGlow = "#FFD0A0", sunGlowStrength = 0.45f,
                    contrast = 8f, saturation = -6f, postExposure = 0.15f,
                    colorFilter = "#FFFFFF", splitShadows = "#5A6E8C", splitHighlights = "#E8B48A",
                };
        }
    }

    // 지역 종류 → 배경음악 테마 (Resources/Audio/Music/music_<테마>_N.ogg). 바깥 세 지역은 같은 곡 묶음을 쓴다.
    private static string MusicThemeOf(RegionStyle region)
    {
        switch (region)
        {
            case RegionStyle.Cave: return "cave";
            case RegionStyle.Dungeon: return "dungeon";
            case RegionStyle.Ruins: return "ruins";
            case RegionStyle.SaltFlats: return "salt";
            case RegionStyle.SporeBog: return "bog";
            case RegionStyle.Mine: return "mine";
            default: return "canyon";
        }
    }

    /// <summary>
    /// 지역 하나의 분위기 묶음(하늘·해·주변광·안개·후처리·랜턴)을 만든다. 하늘 머티리얼과 후처리 파일도 이때 만든다.
    /// 다른 만들기 도구(지역 내용 빌더, 15분 탐험 맵)가 지역을 이어 붙일 때도 이 함수로 분위기 값을 얻는다.
    /// </summary>
    public static RegionLookSwitcher.RegionLook CreateLook(RegionStyle region, TestMapMaterials materials)
    {
        LightingValues v = ValuesFor(region);
        return new RegionLookSwitcher.RegionLook
        {
            debugName = v.debugName,
            musicTheme = MusicThemeOf(region),
            slotMaterials = materials.AllSlots(),
            skybox = CreateOrLoadSky(region, v),
            postProfile = CreateOrLoadPostProfile(region, v),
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
            needsLantern = v.needsLantern,
        };
    }

    /// <summary>
    /// 바깥 세 지역 분위기를 만들어 RegionLookSwitcher에 넣고, 시작 지역을 바로 입힌다 (Scene 창에서도 보이게).
    /// regionMaterials: RegionStyle 순서(Canyon, Highland, Alpine)의 머티리얼 세 벌.
    /// </summary>
    public static RegionLookSwitcher Apply(Camera camera, Light sun, TestMapMaterials[] regionMaterials, InstancedGrassRenderer grass,
        RegionStyle startRegion = StartRegion)
    {
        RegionStyle[] styles = { RegionStyle.Canyon, RegionStyle.Highland, RegionStyle.Alpine };
        RegionLookSwitcher.RegionLook[] looks = new RegionLookSwitcher.RegionLook[styles.Length];
        for (int i = 0; i < styles.Length; i++)
        {
            looks[i] = CreateLook(styles[i], regionMaterials[i]);
        }
        int startIndex = Mathf.Max(0, System.Array.IndexOf(styles, startRegion));
        return CreateSwitcher(camera, sun, looks, startIndex, grass);
    }

    /// <summary>
    /// 해·안개 기본 설정, 후처리 Volume, RegionLookSwitcher를 씬에 만들고 시작 분위기를 입힌다.
    /// 지역 하나짜리 씬(동굴 테스트 씬 등)은 looks에 한 벌만 넣는다 (F6을 눌러도 바뀌지 않는다).
    /// </summary>
    public static RegionLookSwitcher CreateSwitcher(Camera camera, Light sun, RegionLookSwitcher.RegionLook[] looks, int startIndex, InstancedGrassRenderer grass)
    {
        if (sun != null)
        {
            sun.name = "Sun";
            // 부드러운 그림자. 품질은 그래픽 설정(GraphicsPresets)이 정한다.
            sun.shadows = LightShadows.Soft;
            RenderSettings.sun = sun;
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
            sun.enabled = look.sunIntensity > 0f; // 동굴·던전: 해를 꺼서 그림자 계산도 안 한다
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
            // 이미 있으면 색만 다시 넣는다. 하늘 셰이더에 칸(구름·먼 산)이 늘었을 때 옛 머티리얼도 새 값을 받게.
            ApplySkyValues(sky, v);
            EditorUtility.SetDirty(sky);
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
        ApplySkyValues(sky, v);
        AssetDatabase.CreateAsset(sky, path);
        return sky;
    }

    private static void ApplySkyValues(Material sky, LightingValues v)
    {
        sky.SetColor("_TopColor", Hex(v.skyTop));
        sky.SetColor("_MiddleColor", Hex(v.skyMiddle));
        sky.SetColor("_HorizonColor", Hex(v.skyHorizon));
        sky.SetColor("_GroundColor", Hex(v.skyGround));
        sky.SetColor("_SunGlowColor", Hex(v.sunGlow));
        sky.SetFloat("_SunGlowStrength", v.sunGlowStrength);
        // 구름·먼 산: 안개 고원은 하늘이 안개에 덮여 구름을 줄이고, 나머지는 노을 구름과 먼 능선으로 깊이를 준다
        sky.SetFloat("_CloudAmount", v.fogStart < 10f ? 0.25f : 0.45f);
        sky.SetFloat("_MountainHeight", 0.07f);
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
