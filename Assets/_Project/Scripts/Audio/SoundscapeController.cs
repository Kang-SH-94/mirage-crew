// =============================================================================
// SoundscapeController.cs
// 역할: 지금 어디에 있는지에 맞춰 배경음악과 환경음(바람, 동굴 울림, 모닥불)을 서서히 바꿔 튼다.
//       동굴·던전에서는 물방울 소리를 가끔 낸다. 캠프 출발 카운트다운·출발·탈출 소리도 낸다.
// 붙이는 곳: AudioDirector가 자기 오브젝트에 자동으로 붙인다.
//
// 어떻게 고르나:
//   - 메인화면 씬이면 → 메인화면 음악
//   - 캠프 모닥불 가까이(campMusicRadius 안)에 있으면 → 캠프 음악 (환경음은 작게)
//   - 아니면 지역의 음악 테마(RegionLookSwitcher.ActiveTheme)로: 협곡, 동굴, 던전, 유적, 소금 사막, 포자 늪, 광산
//   - 테마마다 2~3분짜리 곡이 3개 있다. 곡은 반복하지 않고, 끝나기 전에 같은 테마의 다른 곡으로 서서히 넘어간다
//     (30초 루프가 계속 반복되던 문제를 없애려고). 테마가 바뀔 때도 서서히 넘어간다.
//   - 음악과 환경음은 각각 AudioSource 두 개를 번갈아 쓰며 서서히 바꾼다 (갑자기 끊기면 귀가 놀란다).
//   - 음악 파일은 스트리밍으로 읽어(.meta의 loadType) 메모리를 거의 쓰지 않는다. 낮은 크기로 깔아 눈·귀가 피로하지 않게 한다.
//
// 성능: 매 프레임 하는 일은 소리 크기를 조금씩 옮기는 것뿐이다. 모닥불 가까움 확인은 0.5초에 한 번이다.
// =============================================================================
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;

public class SoundscapeController : MonoBehaviour
{
    [Header("음악")]
    [SerializeField, Range(0f, 1f), Tooltip("배경음악 기본 크기. 옵션의 '음악' 슬라이더가 여기에 곱해진다. 음악은 배경이라 작게 깐다")]
    private float musicVolume = 0.15f;

    [SerializeField, Tooltip("음악이 바뀔 때 걸리는 시간 (초). 길수록 부드럽다")]
    private float musicFadeSeconds = 4f;

    [SerializeField, Tooltip("곡이 끝나기 이 시간(초) 전에 같은 테마의 다음 곡으로 넘어간다. 곡 끝에는 6초짜리 잦아듦이 들어 있다")]
    private float nextTrackLeadSeconds = 7f;

    [SerializeField, Tooltip("이 거리(미터) 안에 모닥불이 있으면 캠프 음악을 튼다")]
    private float campMusicRadius = 26f;

    [Header("환경음")]
    [SerializeField, Range(0f, 1f), Tooltip("환경음(바람 등) 기본 크기. 옵션의 '효과음' 슬라이더가 여기에 곱해진다")]
    private float ambienceVolume = 0.5f;

    [SerializeField, Range(0f, 1f), Tooltip("캠프 안에서는 바람·동굴 소리를 이 비율로 줄인다 (모닥불 소리가 들리게)")]
    private float ambienceInCampRatio = 0.4f;

    [SerializeField, Tooltip("환경음이 바뀔 때 걸리는 시간 (초)")]
    private float ambienceFadeSeconds = 2.5f;

    [Header("동굴 물방울")]
    [SerializeField, Tooltip("물방울 소리 사이의 최소 간격 (초)")]
    private float dripMinInterval = 4f;

    [SerializeField, Tooltip("물방울 소리 사이의 최대 간격 (초)")]
    private float dripMaxInterval = 11f;

    [SerializeField, Range(0f, 1f), Tooltip("물방울 소리 크기")]
    private float dripVolume = 0.7f;

    [Header("진행 소리")]
    [SerializeField, Range(0f, 1f), Tooltip("출발 카운트다운 '똑' 소리와 출발·탈출 종소리 크기")]
    private float runCueVolume = 0.7f;

    // 음악 테마 이름. 곡 파일은 music_<테마>_1 ~ _3 (Tools/audio/generate_music.py가 만든다).
    private const string ThemeMenu = "menu";
    private const string ThemeCamp = "camp";
    private const string ThemeCanyon = "canyon";
    private const int TracksPerTheme = 3;
    private const string MenuSceneName = "MainMenu";

    // 옛 씬(musicTheme이 비어 있음)용: 지역 번호 → 테마 (0 협곡, 1 동굴, 2 던전, 3 유적)
    private static readonly string[] ThemeByRegionIndex = { "canyon", "cave", "dungeon", "ruins" };

    // 테마 → 곡 이름 목록. 글자 합치기는 가비지를 만드니 처음 한 번만 만들어 둔다.
    private static readonly Dictionary<string, string[]> trackNames = new Dictionary<string, string[]>();

    private const float CheckInterval = 0.5f;

    // 서서히 바꾸려고 소리 칸을 두 개씩 둔다. active가 지금 트는 칸, 다른 칸은 사라지는 중.
    private AudioSource[] musicSources;
    private AudioSource[] ambienceSources;
    private int activeMusic;
    private int activeAmbience;
    private string currentMusicName;
    private string currentTheme;
    private string lastTrackName;
    private string currentAmbienceName;

    private bool inCamp;
    private string regionTheme = ThemeCanyon;
    private float nextCheckTime;
    private float nextDripTime;
    private PlayerMovement localPlayer;

    // 출발 진행 소리용
    private RunDirector runDirector;
    private RunPhase lastPhase;
    private int lastTarget;
    private int lastTickSecond = -1;

    private void Awake()
    {
        musicSources = CreateLoopSources("Music_", 2);
        ambienceSources = CreateLoopSources("Ambience_", 2);
        regionTheme = ResolveRegionTheme(RegionLookSwitcher.ActiveRegion);
        RegionLookSwitcher.RegionChanged += OnRegionChanged;
    }

    private void OnDestroy()
    {
        RegionLookSwitcher.RegionChanged -= OnRegionChanged;
        if (runDirector != null)
        {
            runDirector.StateChanged -= OnRunStateChanged;
        }
    }

    private AudioSource[] CreateLoopSources(string namePrefix, int count)
    {
        AudioSource[] sources = new AudioSource[count];
        for (int i = 0; i < count; i++)
        {
            GameObject child = new GameObject(namePrefix + i);
            child.transform.SetParent(transform, false);
            AudioSource source = child.AddComponent<AudioSource>();
            source.playOnAwake = false;
            source.loop = true;
            source.spatialBlend = 0f; // 2D: 어디서든 같은 크기로 귀에 깔린다
            source.volume = 0f;
            sources[i] = source;
        }
        return sources;
    }

    private void OnRegionChanged(int newRegion)
    {
        regionTheme = ResolveRegionTheme(newRegion);
        AudioDirector.CurrentSurface = SurfaceOfTheme(regionTheme);
        nextCheckTime = 0f; // 바로 다시 고른다
    }

    // 지역의 음악 테마. 새 씬은 RegionLook.musicTheme에 이름이 있고, 옛 씬은 지역 번호로 정한다.
    private static string ResolveRegionTheme(int regionIndex)
    {
        string theme = RegionLookSwitcher.ActiveTheme;
        if (!string.IsNullOrEmpty(theme))
        {
            return theme;
        }
        return ThemeByRegionIndex[Mathf.Clamp(regionIndex, 0, ThemeByRegionIndex.Length - 1)];
    }

    // 지역별 바닥: 동굴·늪은 젖은 바닥, 던전·유적·광산은 돌바닥, 나머지는 흙
    private static AudioDirector.Surface SurfaceOfTheme(string theme)
    {
        switch (theme)
        {
            case "cave":
            case "bog": return AudioDirector.Surface.Wet;
            case "dungeon":
            case "ruins":
            case "mine": return AudioDirector.Surface.Stone;
            default: return AudioDirector.Surface.Dirt;
        }
    }

    // 지역 테마 → 환경음 파일. 새 지역은 어울리는 기존 환경음을 빌려 쓴다 (소금 사막=바람, 늪=숲 속 소리, 광산=던전 울림)
    private static string AmbienceOfTheme(string theme)
    {
        switch (theme)
        {
            case "cave": return "amb_cave";
            case "dungeon":
            case "mine": return "amb_dungeon";
            case "ruins":
            case "bog": return "amb_ruins";
            default: return "amb_canyon";
        }
    }

    private void Update()
    {
        if (Time.unscaledTime >= nextCheckTime)
        {
            nextCheckTime = Time.unscaledTime + CheckInterval;
            ChooseTracks();
            FindRunDirectorIfNeeded();
        }

        UpdateFades(Time.unscaledDeltaTime);
        UpdateDrips();
        UpdateCountdownTicks();
    }

    // 지금 위치에 맞는 음악과 환경음을 고른다 (0.5초에 한 번)
    private void ChooseTracks()
    {
        bool inMenu = SceneManager.GetActiveScene().name == MenuSceneName;
        inCamp = !inMenu && CampfireAudio.IsAnyWithin(LocalPlayerPosition(), campMusicRadius);
        string theme = inMenu ? ThemeMenu : (inCamp ? ThemeCamp : regionTheme);

        UpdateMusic(theme);
        // 메인화면에는 환경음(바람)을 깔지 않는다: 음악만
        SwitchLoop(ambienceSources, ref activeAmbience, ref currentAmbienceName, inMenu ? "" : AmbienceOfTheme(regionTheme), false);

        // 캠프 안에서는 모닥불 위에 서 있어도 바닥은 흙
        AudioDirector.CurrentSurface = inCamp ? AudioDirector.Surface.Dirt : SurfaceOfTheme(regionTheme);
    }

    // 테마가 바뀌었거나 지금 곡이 끝나 가면 새 곡을 건다. 같은 테마 안에서는 직전 곡을 피해 다른 곡을 고른다.
    private void UpdateMusic(string theme)
    {
        bool themeChanged = theme != currentTheme;
        bool trackEnding = false;
        if (!themeChanged)
        {
            AudioSource playing = musicSources[activeMusic];
            // 곡이 없거나(파일 없음) 멈췄거나 끝나 가면 다음 곡을 건다
            trackEnding = playing.clip == null || !playing.isPlaying
                || playing.clip.length - playing.time <= nextTrackLeadSeconds;
        }
        if (!themeChanged && !trackEnding)
        {
            return;
        }
        currentTheme = theme;
        string next = PickTrack(theme);
        lastTrackName = next;
        SwitchLoop(musicSources, ref activeMusic, ref currentMusicName, next, true);
    }

    private string PickTrack(string theme)
    {
        string[] names = TracksOf(theme);
        // 직전 곡이 이 테마 곡이면 그 곡만 빼고 고른다 (곡이 하나뿐이면 어쩔 수 없이 같은 곡)
        int pick = Random.Range(0, names.Length);
        if (names.Length > 1 && names[pick] == lastTrackName)
        {
            pick = (pick + 1 + Random.Range(0, names.Length - 1)) % names.Length;
        }
        return names[pick];
    }

    private static string[] TracksOf(string theme)
    {
        if (!trackNames.TryGetValue(theme, out string[] names))
        {
            names = new string[TracksPerTheme];
            for (int i = 0; i < TracksPerTheme; i++)
            {
                names[i] = "music_" + theme + "_" + (i + 1); // 테마마다 처음 한 번만 글자를 합친다
            }
            trackNames.Add(theme, names);
        }
        return names;
    }

    // 다른 곡으로 바꿔야 하면 쉬던 칸에 새 곡을 걸고 시작한다. 크기는 UpdateFades가 서서히 옮긴다.
    private void SwitchLoop(AudioSource[] sources, ref int active, ref string currentName, string wantedName, bool isMusic)
    {
        if (currentName == wantedName)
        {
            return;
        }
        AudioClip clip = string.IsNullOrEmpty(wantedName) ? null
            : (isMusic ? AudioLibrary.GetMusic(wantedName) : AudioLibrary.GetAmbience(wantedName));
        currentName = wantedName;
        active = 1 - active;
        AudioSource next = sources[active];
        next.Stop();
        next.clip = clip;
        next.loop = !isMusic; // 음악은 반복하지 않는다: 끝나기 전에 다음 곡으로 넘어간다
        if (clip != null)
        {
            next.Play();
        }
    }

    private void UpdateFades(float deltaTime)
    {
        float musicTarget = musicVolume * AudioVolume.Music;
        float ambienceTarget = ambienceVolume * AudioVolume.Sfx * (inCamp ? ambienceInCampRatio : 1f);
        // 기본 크기를 fade 시간에 걸쳐 오르내리는 속도로 쓴다 (슬라이더가 0이어도 속도는 일정)
        MoveVolumes(musicSources, activeMusic, musicTarget, deltaTime * musicVolume / Mathf.Max(0.1f, musicFadeSeconds));
        MoveVolumes(ambienceSources, activeAmbience, ambienceTarget, deltaTime * ambienceVolume / Mathf.Max(0.1f, ambienceFadeSeconds));
    }

    // 지금 칸은 목표 크기로 올리고, 다른 칸은 0으로 내린다. 다 내려가면 멈춘다 (소리 처리 비용 0).
    private static void MoveVolumes(AudioSource[] sources, int active, float target, float maxStep)
    {
        for (int i = 0; i < sources.Length; i++)
        {
            AudioSource source = sources[i];
            float goal = i == active ? target : 0f;
            source.volume = Mathf.MoveTowards(source.volume, goal, maxStep);
            if (i != active && source.isPlaying && source.volume <= 0f)
            {
                source.Stop();
            }
        }
    }

    // 동굴·던전·광산에서 가끔 물방울 소리. 플레이어 주변 어딘가에서 난다.
    private void UpdateDrips()
    {
        if (inCamp || (regionTheme != "cave" && regionTheme != "dungeon" && regionTheme != "mine") || Time.time < nextDripTime)
        {
            return;
        }
        nextDripTime = Time.time + Random.Range(dripMinInterval, dripMaxInterval);
        Vector2 offset = Random.insideUnitCircle.normalized * Random.Range(5f, 13f);
        Vector3 at = LocalPlayerPosition() + new Vector3(offset.x, 0.5f, offset.y);
        AudioDirector.PlaySfxVariant(SfxNames.Drip, Random.Range(0, SfxNames.DripVariants), at, dripVolume);
    }

    // ---- 출발 진행 소리 ----
    private void FindRunDirectorIfNeeded()
    {
        if (runDirector != null)
        {
            return;
        }
        // 원정 맵 씬에만 있다. 못 찾으면 0.5초 뒤에 다시 찾는다 (찾기는 여기서만, 매 프레임 아님).
        runDirector = FindFirstObjectByType<RunDirector>();
        if (runDirector != null)
        {
            lastPhase = runDirector.Phase;
            lastTarget = runDirector.TargetWaypoint;
            runDirector.StateChanged += OnRunStateChanged;
        }
    }

    private void OnRunStateChanged()
    {
        if (runDirector.Phase == RunPhase.Finished && lastPhase != RunPhase.Finished)
        {
            AudioDirector.PlaySfx2D(SfxNames.Escape, runCueVolume);
        }
        else if (runDirector.TargetWaypoint > lastTarget)
        {
            AudioDirector.PlaySfx2D(SfxNames.DepartChime, runCueVolume);
        }
        lastPhase = runDirector.Phase;
        lastTarget = runDirector.TargetWaypoint;
        if (lastPhase != RunPhase.Gathering)
        {
            lastTickSecond = -1;
        }
    }

    // 출발 카운트다운 중에는 1초마다 "똑". 초가 바뀔 때만 소리를 내서 매 프레임 일은 정수 비교 하나다.
    private void UpdateCountdownTicks()
    {
        if (runDirector == null || lastPhase != RunPhase.Gathering)
        {
            return;
        }
        int secondsLeft = Mathf.CeilToInt(runDirector.CountdownEndTime - Time.time);
        if (secondsLeft != lastTickSecond && secondsLeft > 0)
        {
            lastTickSecond = secondsLeft;
            AudioDirector.PlaySfx2D(SfxNames.CountdownTick, runCueVolume);
        }
    }

    private Vector3 LocalPlayerPosition()
    {
        if (localPlayer == null)
        {
            // 내 캐릭터는 PlayerMovement가 있는 유일한 대원이다 (남의 대원에는 없다). 못 찾을 때만 0.5초마다 찾는다.
            localPlayer = FindFirstObjectByType<PlayerMovement>();
        }
        return localPlayer != null ? localPlayer.transform.position : Vector3.zero;
    }
}
