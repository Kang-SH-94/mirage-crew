// =============================================================================
// RegionLookSwitcher.cs
// 역할: 지역(맵)마다 다른 배경 분위기를 입힌다. A 황혼 협곡 / B 안개 고원 / C 노을 산악 /
//       D 어두운 동굴 / E 지하 던전 / F 숲속 유적. 어두운 지역(동굴·던전)에서는 대원 랜턴을 켜라고 알린다.
//       머티리얼(땅·바위·나무·천), 하늘, 해, 주변광, 안개, 후처리 색보정을 한 번에 바꾼다.
//       [개발용] F6을 누르면 다음 지역 분위기로 바뀐다 (테스트 맵 하나로 세 분위기를 모두 보려고).
// 붙이는 곳: 씬의 빈 오브젝트 하나 ("RegionLook"). Build Test Map이 만들고 칸을 모두 채운다.
//
// 어떻게 바꾸나:
//   세 지역의 머티리얼 목록은 "칸" 순서가 같다 (TestMapMaterials.AllSlots). 시작할 때 씬의 모든 Renderer를 한 번 찾아
//   두고, 바꿀 때 같은 칸 번호의 다른 지역 머티리얼로 끼운다. 매 프레임 하는 일은 없다 (F6 누를 때만 일한다).
//   나중에 지역마다 씬을 따로 만들면, 그 씬은 처음부터 자기 지역 머티리얼로 만들고 이 스크립트는 시작 지역만 입힌다.
// =============================================================================
using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.Rendering;

public class RegionLookSwitcher : MonoBehaviour
{
    /// <summary>지역 하나의 겉모습 묶음. 만들기 도구(RegionLightingSetup)가 채운다.</summary>
    [Serializable]
    public class RegionLook
    {
        [Tooltip("개발용 표시 이름 (화면 왼쪽 위 상태 글자에만 쓰인다)")]
        public string debugName;
        [Tooltip("이 지역에서 틀 배경음악 테마 이름 (menu/camp 제외: canyon, cave, dungeon, ruins, salt, bog, mine). 비워 두면 지역 번호로 정한다 (옛 씬 호환)")]
        public string musicTheme;
        [Tooltip("TestMapMaterials.AllSlots 순서의 머티리얼 목록")]
        public Material[] slotMaterials;
        [Tooltip("하늘 머티리얼")]
        public Material skybox;
        [Tooltip("후처리(색보정·빛 번짐) 설정")]
        public VolumeProfile postProfile;

        [Header("해")]
        public Vector3 sunEuler;
        public Color sunColor = Color.white;
        public float sunIntensity = 1f;
        [Range(0f, 1f)] public float shadowStrength = 0.8f;

        [Header("주변광 (그림자 속 색)")]
        public Color ambientSky = Color.gray;
        public Color ambientEquator = Color.gray;
        public Color ambientGround = Color.gray;

        [Header("안개")]
        public Color fogColor = Color.gray;
        [Tooltip("안개가 시작되는 거리 (미터)")]
        public float fogStart = 20f;
        [Tooltip("안개에 완전히 묻히는 거리 (미터)")]
        public float fogEnd = 140f;

        [Header("어두운 지역")]
        [Tooltip("켜면 이 지역에서 대원 랜턴(CrewLantern)이 켜진다. 동굴·던전처럼 하늘빛이 안 드는 곳")]
        public bool needsLantern;
    }

    // ---- 랜턴 알림 ----
    // 랜턴은 내 대원뿐 아니라 나중에 다른 사람 대원에도 붙는다. 랜턴마다 이 스크립트를 찾아 연결하는 대신,
    // "지금 랜턴이 필요한가"를 static(씬에 하나뿐인 값)으로 두고, 바뀔 때 이벤트로 알린다.
    // event Action<bool>: "랜턴 필요 여부가 바뀌면 부를 함수 목록". 랜턴이 += 로 자기 함수를 등록한다.

    /// <summary>지금 지역에서 랜턴이 필요한지. 새로 생긴 랜턴은 이 값으로 시작한다.</summary>
    public static bool LanternNeeded { get; private set; }

    /// <summary>랜턴 필요 여부가 바뀔 때 알린다 (지역이 바뀔 때만, 매 프레임 아님).</summary>
    public static event Action<bool> LanternNeedChanged;

    /// <summary>지금 입혀진 지역 번호 (static). 소리 담당(SoundscapeController)이 어느 씬에서든 읽는다. 아직 없으면 -1.</summary>
    public static int ActiveRegion { get; private set; } = -1;

    /// <summary>지역 분위기가 바뀔 때 새 지역 번호를 알린다. 음악·환경음·발소리 바닥이 따라 바뀐다.</summary>
    public static event Action<int> RegionChanged;

    /// <summary>지금 입혀진 지역의 배경음악 테마 이름 (static). 지역 번호는 씬마다 달라서, 소리 담당은 번호 대신 이 이름을 본다. 없으면 빈 글자.</summary>
    public static string ActiveTheme { get; private set; } = "";

    // Play를 다시 누를 때 지난 판의 값과 등록 목록을 비운다. (에디터에서 "도메인 다시 불러오기"를 끈 경우에도 안전하게)
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics()
    {
        LanternNeeded = false;
        LanternNeedChanged = null;
        ActiveRegion = -1;
        ActiveTheme = "";
        RegionChanged = null;
    }

    [SerializeField, Tooltip("지역 분위기 목록 (0 = 협곡, 1 = 고원, 2 = 산악)")]
    private RegionLook[] regions = new RegionLook[0];

    [SerializeField, Tooltip("게임을 시작할 때 입힐 지역 번호")]
    private int startRegion = 2;

    [SerializeField, Tooltip("해 (Directional Light)")]
    private Light sun;

    [SerializeField, Tooltip("씬 후처리 Volume. 지역마다 설정 파일을 바꿔 끼운다")]
    private Volume postVolume;

    [SerializeField, Tooltip("풀 그리기 담당. 풀은 Renderer가 없어서 따로 머티리얼을 넘긴다")]
    private InstancedGrassRenderer grass;

    [SerializeField, Tooltip("켜면 화면 오른쪽 위에 '[개발용] F6 지역 분위기' 글자를 보여 준다")]
    private bool showDebugLabel = true;

    // 머티리얼 → 칸 번호. 어느 지역 머티리얼이든 같은 칸이면 같은 번호.
    private readonly Dictionary<Material, int> slotOfMaterial = new Dictionary<Material, int>();
    // 지역 머티리얼을 하나라도 쓰는 Renderer들 (시작할 때 한 번만 찾는다)
    private readonly List<Renderer> regionRenderers = new List<Renderer>();
    private int currentRegion = -1;
    private string debugLabel;
    private GUIStyle labelStyle;
    private int labelScreenHeight;

    /// <summary>지금 입혀진 지역 번호.</summary>
    public int CurrentRegion => currentRegion;

    /// <summary>만들기 도구(RegionLightingSetup)가 칸을 채울 때 쓴다 (에디터에서만 불린다).</summary>
    public void SetRegions(RegionLook[] newRegions, int newStartRegion, Light newSun, Volume newPostVolume, InstancedGrassRenderer newGrass)
    {
        regions = newRegions;
        startRegion = newStartRegion;
        sun = newSun;
        postVolume = newPostVolume;
        grass = newGrass;
    }

    private void Awake()
    {
        for (int r = 0; r < regions.Length; r++)
        {
            Material[] slots = regions[r].slotMaterials;
            for (int s = 0; s < slots.Length; s++)
            {
                if (slots[s] != null && !slotOfMaterial.ContainsKey(slots[s]))
                {
                    slotOfMaterial.Add(slots[s], s);
                }
            }
        }

        // 꺼져 있는 물체(환각 가짜 물체 풀 등)도 포함해서 찾는다. 시작할 때 한 번뿐이라 비용은 괜찮다.
        Renderer[] all = FindObjectsByType<Renderer>(FindObjectsInactive.Include, FindObjectsSortMode.None);
        for (int i = 0; i < all.Length; i++)
        {
            Material[] materials = all[i].sharedMaterials;
            for (int m = 0; m < materials.Length; m++)
            {
                if (materials[m] != null && slotOfMaterial.ContainsKey(materials[m]))
                {
                    regionRenderers.Add(all[i]);
                    break;
                }
            }
        }
    }

    private void Start()
    {
        Apply(Mathf.Clamp(startRegion, 0, regions.Length - 1));
    }

    private void Update()
    {
        if (!DevTools.Enabled)
        {
            return; // 정식 빌드에서 누르면 지역 분위기만 바뀌어 어두운 지역이 밝아진다
        }
        Keyboard keyboard = Keyboard.current;
        if (keyboard != null && keyboard.f6Key.wasPressedThisFrame && regions.Length > 0)
        {
            Apply((currentRegion + 1) % regions.Length);
        }
    }

    /// <summary>지역 분위기를 입힌다. F6이나 지역 이동(나중)에 부른다.</summary>
    public void Apply(int regionIndex)
    {
        if (regionIndex < 0 || regionIndex >= regions.Length || regionIndex == currentRegion)
        {
            return;
        }
        RegionLook look = regions[regionIndex];
        currentRegion = regionIndex;
        ActiveRegion = regionIndex;
        ActiveTheme = look.musicTheme ?? ""; // 알림보다 먼저 넣는다: 받는 쪽이 바로 읽는다
        RegionChanged?.Invoke(regionIndex);

        SwapMaterials(look.slotMaterials);
        ApplyLighting(look);

        if (LanternNeeded != look.needsLantern)
        {
            LanternNeeded = look.needsLantern;
            LanternNeedChanged?.Invoke(LanternNeeded); // ?. = 등록한 랜턴이 없으면 부르지 않는다
        }

        debugLabel = "[개발용] F6 지역 분위기: " + look.debugName;
    }

    private void SwapMaterials(Material[] target)
    {
        for (int i = 0; i < regionRenderers.Count; i++)
        {
            Renderer renderer = regionRenderers[i];
            if (renderer == null)
            {
                continue; // 지워진 물체
            }
            // sharedMaterials는 복사본을 돌려준다. 바꾼 뒤 다시 넣어야 반영된다 (F6 누를 때만이라 할당은 괜찮다).
            Material[] materials = renderer.sharedMaterials;
            for (int m = 0; m < materials.Length; m++)
            {
                if (materials[m] != null && slotOfMaterial.TryGetValue(materials[m], out int slot) && slot < target.Length)
                {
                    materials[m] = target[slot];
                }
            }
            renderer.sharedMaterials = materials;
        }

        if (grass != null && grass.GrassMaterial != null
            && slotOfMaterial.TryGetValue(grass.GrassMaterial, out int grassSlot) && grassSlot < target.Length)
        {
            grass.SetMaterial(target[grassSlot]);
        }
    }

    private void ApplyLighting(RegionLook look)
    {
        if (sun != null)
        {
            sun.transform.rotation = Quaternion.Euler(look.sunEuler);
            sun.color = look.sunColor;
            sun.intensity = look.sunIntensity;
            sun.shadowStrength = look.shadowStrength;
            // 동굴·던전은 해 세기가 0이다. 꺼 두면 해 그림자 계산(꽤 비싸다)도 건너뛴다.
            sun.enabled = look.sunIntensity > 0f;
        }

        RenderSettings.ambientMode = AmbientMode.Trilight;
        RenderSettings.ambientSkyColor = look.ambientSky;
        RenderSettings.ambientEquatorColor = look.ambientEquator;
        RenderSettings.ambientGroundColor = look.ambientGround;
        RenderSettings.fogColor = look.fogColor;
        // 안개 거리는 그래픽 설정(그리는 거리 배율)을 거쳐서 입힌다
        GameSettingsApplier.SetSceneFog(look.fogStart, look.fogEnd);

        if (look.skybox != null)
        {
            RenderSettings.skybox = look.skybox;
        }
        if (postVolume != null && look.postProfile != null)
        {
            postVolume.sharedProfile = look.postProfile;
        }
        // 하늘이 바뀌었으니 반사(물체에 비치는 하늘)를 다시 계산한다. F6을 누를 때만.
        DynamicGI.UpdateEnvironment();
    }

    private void OnGUI()
    {
        // 옵션 메뉴가 열려 있으면 그리지 않는다. OnGUI 글자는 어떤 UI보다도 위에 그려져서 메뉴를 덮기 때문.
        if (GameplayInputGate.IsMenuOpen)
        {
            return;
        }
        if (!DevTools.Enabled || !showDebugLabel || string.IsNullOrEmpty(debugLabel))
        {
            return;
        }
        if (labelStyle == null || labelScreenHeight != Screen.height)
        {
            labelScreenHeight = Screen.height;
            labelStyle = new GUIStyle(GUI.skin.box) { fontSize = Mathf.Max(12, Screen.height / 48), alignment = TextAnchor.MiddleCenter };
            labelStyle.normal.textColor = Color.white;
        }
        // 오른쪽 위 돈 글자 바로 아래 (HUD 기준 높이 1080에서 90)
        float hudScale = Screen.height / 1080f;
        float width = labelStyle.fontSize * 18f;
        GUI.Box(new Rect(Screen.width - width - 30f * hudScale, 90f * hudScale, width, labelStyle.fontSize * 2f), debugLabel, labelStyle);
    }
}
