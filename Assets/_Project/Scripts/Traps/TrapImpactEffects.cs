// =============================================================================
// TrapImpactEffects.cs
// 역할: 함정이 터질 때의 흙먼지, 파편(흙·나뭇잎·나무 조각), 소리를 낸다. 씬에 하나만 둔다.
// 붙이는 곳: 씬의 "TrapImpactEffects" 오브젝트. 자식으로 파티클 시스템 두 개(Dust, Debris)를 연결한다.
//            (Mirage Crew → Build Test Map이 자동으로 만든다)
//
// 왜 함정마다 파티클을 두지 않고 하나를 같이 쓰나:
//   ParticleSystem.Emit(위치 지정)을 쓰면 파티클 시스템 하나가 여러 곳에서 동시에 먼지를 낼 수 있다.
//   함정이 100개여도 파티클 시스템은 2개뿐이라 그리기 호출이 늘지 않고, 오브젝트를 새로 만들지도 않는다
//   (= 오브젝트 풀을 따로 만들 필요가 없다).
//   또 환각 시스템이 "숨은 진짜 함정"의 Renderer를 꺼도, 먼지는 함정 밖에 있으니 그대로 보인다.
//
// 소리: AudioSource 몇 개를 미리 만들어 돌려 쓴다 (오브젝트 풀). 소리 파일이 없으면 조용히 넘어간다.
//       소리 파일은 상업 이용 가능한 무료 에셋만, 넣을 때 CREDITS.md에 적는다 (CLAUDE.md 5번).
// =============================================================================
using UnityEngine;

public class TrapImpactEffects : MonoBehaviour
{
    [Header("파티클")]
    [SerializeField, Tooltip("흙먼지 파티클 (천천히 퍼지며 사라지는 부드러운 먼지)")]
    private ParticleSystem dust;

    [SerializeField, Tooltip("파편 파티클 (흙 알갱이, 나뭇잎, 나무 조각처럼 튀었다가 떨어지는 것)")]
    private ParticleSystem debris;

    [SerializeField, Tooltip("바람에 날리는 모래 알갱이 (중력이 거의 없어 땅 가까이 낮게 흘러간다). 없으면 파편으로 대신한다")]
    private ParticleSystem sandDrift;

    [SerializeField, Tooltip("흙먼지 색. 채도를 낮춘 흙색 (눈 피로 방지)")]
    private Color dustColor = new Color(0.66f, 0.59f, 0.53f, 0.5f);

    [Header("소리")]
    [SerializeField, Tooltip("동시에 낼 수 있는 함정 소리 개수. 넘치면 가장 오래된 소리를 끊고 새로 낸다")]
    private int audioSourceCount = 4;

    [SerializeField, Tooltip("이 거리(미터)보다 멀면 소리가 들리지 않는다")]
    private float soundMaxDistance = 25f;

    /// <summary>씬에 하나 있는 효과 관리자. 없으면 null (함정은 효과 없이 동작한다).</summary>
    public static TrapImpactEffects Instance { get; private set; }

    private AudioSource[] audioSources;
    private int nextAudioSource;

    private void Awake()
    {
        Instance = this;

        // 소리 내는 오브젝트를 시작할 때 한 번만 만든다. 게임 중에는 새로 만들지 않는다.
        audioSources = new AudioSource[Mathf.Max(1, audioSourceCount)];
        for (int i = 0; i < audioSources.Length; i++)
        {
            GameObject child = new GameObject("TrapAudio_" + i);
            child.transform.SetParent(transform, false);
            AudioSource source = child.AddComponent<AudioSource>();
            source.playOnAwake = false;
            source.spatialBlend = 1f; // 1 = 3D 소리 (가까울수록 크게, 왼쪽에서 나면 왼쪽에서 들린다)
            AudioDirector.ApplyRealisticFalloff(source, 1.5f, soundMaxDistance); // 현실처럼 거리에 따라 줄어든다
            audioSources[i] = source;
        }
    }

    private void OnDestroy()
    {
        if (Instance == this)
        {
            Instance = null;
        }
    }

    /// <summary>
    /// position에 흙먼지를 피운다. size 1이면 사람 한 명 크기, count는 먼지 덩어리 수.
    /// </summary>
    public void PlayDust(Vector3 position, float size, int count)
    {
        if (dust == null)
        {
            return;
        }

        // EmitParams: 파티클 하나하나의 위치·크기·색을 직접 정해서 내보낸다. struct라 가비지가 없다.
        ParticleSystem.EmitParams emit = new ParticleSystem.EmitParams();
        emit.applyShapeToPosition = true; // 파티클 시스템의 Shape(반구 모양)대로 조금씩 흩어서 낸다
        emit.startColor = dustColor;
        for (int i = 0; i < count; i++)
        {
            emit.position = position;
            emit.startSize = size * Random.Range(0.6f, 1.1f);
            dust.Emit(emit, 1);
        }
    }

    /// <summary>
    /// 신기루가 걷힐 때의 옅은 안개·연기 한 덩이 (위로 천천히 피어올라 흩어진다). color는 옅고 채도 낮게.
    /// 흙먼지 파티클을 색과 속도만 바꿔 쓰므로 새 파티클 시스템이 필요 없다.
    /// </summary>
    public void PlayHaze(Vector3 position, float size, int count, Color color)
    {
        if (dust == null)
        {
            return;
        }
        ParticleSystem.EmitParams emit = new ParticleSystem.EmitParams();
        emit.applyShapeToPosition = true;
        emit.startColor = new Color(color.r, color.g, color.b, 0.4f); // 옅게 비친다
        for (int i = 0; i < count; i++)
        {
            emit.position = position;
            emit.velocity = new Vector3(Random.Range(-0.15f, 0.15f), Random.Range(0.25f, 0.5f), Random.Range(-0.15f, 0.15f)); // 위로 피어오름
            emit.startSize = size * Random.Range(0.7f, 1.3f);
            emit.startLifetime = Random.Range(1.4f, 2.2f); // 천천히 흩어진다
            dust.Emit(emit, 1);
        }
    }

    /// <summary>
    /// position에서 파편을 튀긴다. color로 흙(갈색), 나뭇잎(초록), 나무 조각(밝은 갈색)을 구분한다.
    /// </summary>
    public void PlayDebris(Vector3 position, Color color, int count)
    {
        if (debris == null)
        {
            return;
        }

        ParticleSystem.EmitParams emit = new ParticleSystem.EmitParams();
        emit.applyShapeToPosition = true;
        emit.position = position;
        emit.startColor = color;
        debris.Emit(emit, count);
    }

    /// <summary>
    /// 가짜(신기루)가 무너질 때 모래 알갱이를 땅 가까이 바람 방향으로 흘려보낸다.
    /// center: 무너지는 물체 밑동, radius: 알갱이가 나오는 범위, wind: 땅과 나란한 바람 방향(길이 1),
    /// 위로 튀거나 만진 사람 쪽으로 오지 않는다. 바람 방향(만진 사람 반대쪽)으로만 낮게 날린다.
    /// </summary>
    public void PlaySandDrift(Vector3 center, float radius, Vector3 wind, Color color, int count)
    {
        ParticleSystem target = sandDrift != null ? sandDrift : debris;
        if (target == null)
        {
            return;
        }
        // 바람과 직각인 옆 방향: 알갱이가 한 줄로만 가지 않고 부채꼴로 조금 퍼지게
        Vector3 side = new Vector3(-wind.z, 0f, wind.x);
        ParticleSystem.EmitParams emit = new ParticleSystem.EmitParams();
        emit.applyShapeToPosition = false; // 위치를 직접 정한다
        for (int i = 0; i < count; i++)
        {
            // Random.insideUnitCircle은 struct(Vector2)라 가비지가 없다.
            Vector2 disc = Random.insideUnitCircle * radius;
            emit.position = center + new Vector3(disc.x, Random.Range(0.03f, 0.3f), disc.y);
            emit.velocity = wind * Random.Range(0.5f, 1.4f) + side * Random.Range(-0.3f, 0.3f) + Vector3.up * Random.Range(0f, 0.12f);
            emit.startSize = Random.Range(0.025f, 0.06f);
            emit.startLifetime = Random.Range(1.2f, 2.2f);
            // 알갱이마다 밝기를 조금씩 다르게 (모두 같은 색이면 점 무늬처럼 보인다)
            float shade = Random.Range(0.85f, 1.08f);
            emit.startColor = new Color(color.r * shade, color.g * shade, color.b * shade, color.a);
            target.Emit(emit, 1);
        }
    }

    /// <summary>
    /// position에서 소리를 낸다. clip이 비어 있으면(아직 소리 파일이 없으면) 아무것도 안 한다.
    /// </summary>
    public void PlaySound(AudioClip clip, Vector3 position, float volume)
    {
        if (clip == null || audioSources == null)
        {
            return;
        }

        // 돌려 쓰기: 0, 1, 2, 3, 0, 1, ... 순서로 소리 오브젝트를 쓴다.
        AudioSource source = audioSources[nextAudioSource];
        nextAudioSource = (nextAudioSource + 1) % audioSources.Length;

        source.transform.position = position;
        // 옵션의 효과음 볼륨을 곱한다 (전체 볼륨은 AudioListener가 따로 곱한다)
        source.PlayOneShot(clip, volume * AudioVolume.Sfx);
    }
}
