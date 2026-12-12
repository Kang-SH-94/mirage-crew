// =============================================================================
// SoundscapeController.cs
// 역할: 지금 어디에 있는지에 맞춰 배경음악과 환경음(바람, 동굴 울림, 모닥불)을 서서히 바꿔 튼다.
//       동굴·던전에서는 물방울 소리를 가끔 낸다. 캠프 출발 카운트다운·출발·탈출 소리도 낸다.
// 붙이는 곳: AudioDirector가 자기 오브젝트에 자동으로 붙인다.
//
// 어떻게 고르나:
//   - 캠프 모닥불 가까이(campMusicRadius 안)에 있으면 → 캠프 음악 (환경음은 작게)
//   - 아니면 지역 번호(RegionLookSwitcher)로: 0 협곡, 1 동굴, 2 던전, 3 유적
//   - 음악과 환경음은 각각 AudioSource 두 개를 번갈아 쓰며 서서히 바꾼다 (갑자기 끊기면 귀가 놀란다).
//   - 음악은 길이가 30~40초인 짧은 루프라 용량이 작다. 은은하게 깔리는 소리라 눈·귀가 피로하지 않게 낮은 크기로 튼다.
//
// 성능: 매 프레임 하는 일은 소리 크기를 조금씩 옮기는 것뿐이다. 모닥불 가까움 확인은 0.5초에 한 번이다.
// =============================================================================
using UnityEngine;

public class SoundscapeController : MonoBehaviour
{
    [Header("음악")]
    [SerializeField, Range(0f, 1f), Tooltip("배경음악 기본 크기. 옵션의 '음악' 슬라이더가 여기에 곱해진다. 음악은 배경이라 작게 깐다")]
    private float musicVolume = 0.35f;

    [SerializeField, Tooltip("음악이 바뀔 때 걸리는 시간 (초). 길수록 부드럽다")]
    private float musicFadeSeconds = 3f;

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

    // 지역 번호 → 이름 (RegionLookSwitcher 목록 순서: 0 협곡, 1 동굴, 2 던전, 3 유적). 범위 밖이면 협곡처럼 처리한다.
    private static readonly string[] MusicByRegion = { "music_canyon", "music_cave", "music_dungeon", "music_ruins" };
    private static readonly string[] AmbienceByRegion = { "amb_canyon", "amb_cave", "amb_dungeon", "amb_ruins" };
    private const string CampMusic = "music_camp";

    private const float CheckInterval = 0.5f;

    // 서서히 바꾸려고 소리 칸을 두 개씩 둔다. active가 지금 트는 칸, 다른 칸은 사라지는 중.
    private AudioSource[] musicSources;
    private AudioSource[] ambienceSources;
    private int activeMusic;
    private int activeAmbience;
    private string currentMusicName;
    private string currentAmbienceName;

    private bool inCamp;
    private int regionIndex;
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
        regionIndex = Mathf.Max(0, RegionLookSwitcher.ActiveRegion);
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
        regionIndex = newRegion;
        AudioDirector.CurrentSurface = SurfaceOfRegion(newRegion);
        nextCheckTime = 0f; // 바로 다시 고른다
    }

    // 지역별 바닥: 협곡은 흙, 동굴은 젖은 바닥, 던전·유적은 돌바닥
    private static AudioDirector.Surface SurfaceOfRegion(int region)
    {
        switch (region)
        {
            case 1: return AudioDirector.Surface.Wet;
            case 2:
            case 3: return AudioDirector.Surface.Stone;
            default: return AudioDirector.Surface.Dirt;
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
        inCamp = CampfireAudio.IsAnyWithin(LocalPlayerPosition(), campMusicRadius);
        int index = Mathf.Clamp(regionIndex, 0, MusicByRegion.Length - 1);

        SwitchLoop(musicSources, ref activeMusic, ref currentMusicName, inCamp ? CampMusic : MusicByRegion[index], true);
        SwitchLoop(ambienceSources, ref activeAmbience, ref currentAmbienceName, AmbienceByRegion[index], false);

        // 캠프 안에서는 모닥불 위에 서 있어도 바닥은 흙
        AudioDirector.CurrentSurface = inCamp ? AudioDirector.Surface.Dirt : SurfaceOfRegion(regionIndex);
    }

    // 다른 곡으로 바꿔야 하면 쉬던 칸에 새 곡을 걸고 시작한다. 크기는 UpdateFades가 서서히 옮긴다.
    private void SwitchLoop(AudioSource[] sources, ref int active, ref string currentName, string wantedName, bool isMusic)
    {
        if (currentName == wantedName)
        {
            return;
        }
        AudioClip clip = isMusic ? AudioLibrary.GetMusic(wantedName) : AudioLibrary.GetAmbience(wantedName);
        currentName = wantedName;
        active = 1 - active;
        AudioSource next = sources[active];
        next.Stop();
        next.clip = clip;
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

    // 동굴(1)·던전(2)에서 가끔 물방울 소리. 플레이어 주변 어딘가에서 난다.
    private void UpdateDrips()
    {
        if (inCamp || (regionIndex != 1 && regionIndex != 2) || Time.time < nextDripTime)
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
