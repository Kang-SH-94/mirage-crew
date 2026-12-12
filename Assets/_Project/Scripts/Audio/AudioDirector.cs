// =============================================================================
// AudioDirector.cs
// 역할: 게임 전체의 소리 창구. 효과음을 3D(위치가 있는 소리) 또는 2D(귀 바로 옆 소리)로 내 준다.
//       소리 내는 AudioSource를 미리 만들어 돌려 쓴다 (오브젝트 풀). 배경음악·환경음은 SoundscapeController가 맡는다.
// 붙이는 곳: 따로 붙이지 않는다. 게임이 시작되면 스스로 만들어지고(RuntimeInitializeOnLoadMethod),
//            씬이 바뀌어도 사라지지 않는다 (DontDestroyOnLoad).
//
// 쓰는 법 (다른 스크립트에서):
//   AudioDirector.PlaySfx(SfxNames.TrapSpike, transform.position);       // 그 자리에서 나는 소리 (3D)
//   AudioDirector.PlaySfx2D(SfxNames.UiClick);                           // 화면 소리 (메뉴, 내 보상 등)
//   소리가 없거나(파일 없음) 디렉터가 아직 없으면 아무 일도 하지 않는다. 그래서 어디서 불러도 안전하다.
//
// 멀티플레이: 다른 사람의 발소리·함정 소리도 이 창구로 낸다. 각 PC가 자기 화면에서 보이는 일에 맞춰 소리를 내므로
//   소리 때문에 따로 네트워크로 보내는 정보는 없다 (숨겨진 정보도 새지 않는다).
//
// 성능: 새 오브젝트·글자 합치기가 없다. 소리 하나당 하는 일은 AudioSource 하나 골라 위치와 크기를 정하는 것뿐이다.
// =============================================================================
using UnityEngine;
using UnityEngine.SceneManagement;

public class AudioDirector : MonoBehaviour
{
    /// <summary>발밑 바닥 종류. 지역에 따라 SoundscapeController가 바꾼다.</summary>
    public enum Surface
    {
        Dirt,
        Stone,
        Wet,
    }

    [Header("3D 효과음")]
    [SerializeField, Tooltip("동시에 낼 수 있는 3D 소리 개수. 넘치면 가장 오래된 소리를 끊고 새로 낸다. 20이면 여럿이 뛰어다녀도 충분")]
    private int spatialSourceCount = 20;

    [SerializeField, Tooltip("3D 소리가 또렷이 들리는 거리 (미터). 이 안에서는 소리가 줄지 않는다")]
    private float minDistance = 1.5f;

    [SerializeField, Tooltip("이 거리(미터)보다 멀면 소리가 들리지 않는다")]
    private float maxDistance = 30f;

    [Header("2D 효과음")]
    [SerializeField, Tooltip("동시에 낼 수 있는 2D 소리 개수 (메뉴 소리, 내 보상 소리 등)")]
    private int flatSourceCount = 4;

    [SerializeField, Range(0f, 0.3f), Tooltip("효과음을 낼 때마다 높낮이를 이만큼 랜덤으로 흔든다. 같은 소리가 반복돼도 귀가 덜 피곤하다")]
    private float pitchVariation = 0.06f;

    /// <summary>
    /// 3D 소리를 현실처럼 줄어들게 한다: minDistance 안에서는 그대로, 그 밖에서는 거리에 반비례하게 빠르게 작아져
    /// maxDistance에서 0이 된다 (Unity 기본 Linear는 멀어도 오래 크게 들려서 어색했다).
    /// 곡선은 "거리 / maxDistance"를 가로축으로 하는 모양이라 min·max가 달라도 같은 식으로 쓴다.
    /// </summary>
    public static void ApplyRealisticFalloff(AudioSource source, float minDistance, float maxDistance)
    {
        float edge = Mathf.Clamp01(minDistance / maxDistance);
        // 1/거리 곡선을 몇 점으로 따라간다 (거리가 2배 → 소리 절반 근처), 끝에서 0으로 마무리
        AnimationCurve curve = new AnimationCurve(
            new Keyframe(0f, 1f),
            new Keyframe(edge, 1f),
            new Keyframe(Mathf.Min(edge * 2f, 0.9f), 0.4f),
            new Keyframe(Mathf.Min(edge * 4f, 0.95f), 0.12f),
            new Keyframe(1f, 0f));
        source.rolloffMode = AudioRolloffMode.Custom;
        source.minDistance = minDistance;
        source.maxDistance = maxDistance;
        source.SetCustomCurve(AudioSourceCurveType.CustomRolloff, curve);
    }

    /// <summary>씬에 하나뿐인 디렉터. 없으면 null.</summary>
    public static AudioDirector Instance { get; private set; }

    /// <summary>지금 지역의 바닥 종류. 발소리가 읽는다.</summary>
    public static Surface CurrentSurface { get; set; } = Surface.Dirt;

    private AudioSource[] spatialSources;
    private AudioSource[] flatSources;
    private int nextSpatial;
    private int nextFlat;

    // 게임이 시작되면 자동으로 하나 만든다. 씬마다 따로 배치하지 않아도 되고, 빌더 도구를 고칠 필요도 없다.
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void CreateIfMissing()
    {
        if (Instance != null)
        {
            return;
        }
        GameObject root = new GameObject("AudioDirector");
        DontDestroyOnLoad(root);
        root.AddComponent<AudioDirector>();
        root.AddComponent<SoundscapeController>();
        root.AddComponent<UiClickSound>();

        // 처음 씬과, 이후 열리는 씬마다 모닥불에 불 소리를 붙인다
        CampfireAudio.AttachToCampfiresInScene();
        SceneManager.sceneLoaded += OnSceneLoaded;
    }

    private static void OnSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        CampfireAudio.AttachToCampfiresInScene();
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics()
    {
        Instance = null;
        CurrentSurface = Surface.Dirt;
        SceneManager.sceneLoaded -= OnSceneLoaded; // Play를 다시 눌러도 이벤트가 겹쳐 쌓이지 않게
    }

    private void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Destroy(gameObject);
            return;
        }
        Instance = this;
        AudioLibrary.Preload();

        spatialSources = CreateSources("Sfx3D_", Mathf.Max(1, spatialSourceCount), 1f);
        flatSources = CreateSources("Sfx2D_", Mathf.Max(1, flatSourceCount), 0f);
    }

    private void OnDestroy()
    {
        if (Instance == this)
        {
            Instance = null;
        }
    }

    // 소리 내는 오브젝트를 시작할 때 한 번만 만든다. spatialBlend 1 = 3D, 0 = 2D.
    private AudioSource[] CreateSources(string namePrefix, int count, float spatialBlend)
    {
        AudioSource[] sources = new AudioSource[count];
        for (int i = 0; i < count; i++)
        {
            GameObject child = new GameObject(namePrefix + i);
            child.transform.SetParent(transform, false);
            AudioSource source = child.AddComponent<AudioSource>();
            source.playOnAwake = false;
            source.spatialBlend = spatialBlend;
            if (spatialBlend > 0f)
            {
                ApplyRealisticFalloff(source, minDistance, maxDistance);
                source.dopplerLevel = 0f; // 빠르게 지나가는 소리의 높낮이 변화는 어지러워서 끈다
            }
            sources[i] = source;
        }
        return sources;
    }

    /// <summary>position에서 나는 소리 (3D). volume은 0 ~ 1 정도의 기본 크기.</summary>
    public static void PlaySfx(string name, Vector3 position, float volume = 1f)
    {
        if (Instance != null)
        {
            Instance.PlayAt(AudioLibrary.GetSfx(name), position, volume);
        }
    }

    /// <summary>변형이 있는 소리 (발소리 등). variantIndex는 0부터.</summary>
    public static void PlaySfxVariant(string prefix, int variantIndex, Vector3 position, float volume = 1f)
    {
        if (Instance != null)
        {
            Instance.PlayAt(AudioLibrary.GetSfxVariant(prefix, variantIndex), position, volume);
        }
    }

    /// <summary>화면 소리 (2D). 위치가 없는 소리: 메뉴, 내 보상, 구역 이동.</summary>
    public static void PlaySfx2D(string name, float volume = 1f)
    {
        if (Instance != null)
        {
            Instance.PlayFlat(AudioLibrary.GetSfx(name), volume);
        }
    }

    private void PlayAt(AudioClip clip, Vector3 position, float volume)
    {
        if (clip == null)
        {
            return; // 소리 파일이 없으면 조용히 넘어간다
        }
        // 돌려 쓰기: 0, 1, 2, ... 순서로 소리 오브젝트를 쓴다. 다 쓰면 가장 오래된 것을 끊는다.
        AudioSource source = spatialSources[nextSpatial];
        nextSpatial = (nextSpatial + 1) % spatialSources.Length;
        source.transform.position = position;
        source.pitch = 1f + Random.Range(-pitchVariation, pitchVariation);
        // 옵션의 효과음 볼륨을 곱한다 (전체 볼륨은 AudioListener가 따로 곱한다)
        source.PlayOneShot(clip, volume * AudioVolume.Sfx);
    }

    private void PlayFlat(AudioClip clip, float volume)
    {
        if (clip == null)
        {
            return;
        }
        AudioSource source = flatSources[nextFlat];
        nextFlat = (nextFlat + 1) % flatSources.Length;
        source.pitch = 1f; // 메뉴 소리 높낮이는 항상 같게
        source.PlayOneShot(clip, volume * AudioVolume.Sfx);
    }
}
