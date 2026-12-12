// =============================================================================
// CampfireAudio.cs
// 역할: 모닥불이 타는 소리(3D 루프). 가까이 갈수록 크게 들리고, 멀어지면 사라진다.
//       또 "캠프 안인지" 알려 주는 표시 역할도 한다 (SoundscapeController가 캠프 음악을 고를 때 쓴다).
// 붙이는 곳: 캠프의 "Campfire" 오브젝트 (CampBuilder가 만든다).
//
// 성능: 불 소리는 이 오브젝트의 AudioSource 하나가 계속 돈다. 먼 캠프는 maxDistance 밖이라 소리가 안 들리고,
//       Unity가 들리지 않는 소리의 계산은 거의 하지 않는다. 지나간 지역을 SetActive(false)로 끄면 소리도 같이 멈춘다.
// =============================================================================
using System.Collections.Generic;
using UnityEngine;

public class CampfireAudio : MonoBehaviour
{
    [SerializeField, Tooltip("불 소리 크기. 옵션의 '효과음' 슬라이더가 곱해진다")]
    private float volume = 0.6f;

    [SerializeField, Tooltip("이 거리(미터) 안에서는 불 소리가 줄지 않는다")]
    private float minDistance = 2.5f;

    [SerializeField, Tooltip("이 거리(미터)보다 멀면 불 소리가 들리지 않는다")]
    private float maxDistance = 22f;

    // 지금 켜져 있는 모닥불 목록. 씬이 끝나면 OnDisable에서 빠진다.
    private static readonly List<CampfireAudio> active = new List<CampfireAudio>();

    private AudioSource source;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics()
    {
        active.Clear();
    }

    /// <summary>position에서 radius(미터) 안에 켜진 모닥불이 있는지. 0.5초에 한 번쯤 부르는 용도다.</summary>
    public static bool IsAnyWithin(Vector3 position, float radius)
    {
        float radiusSquared = radius * radius;
        for (int i = 0; i < active.Count; i++)
        {
            if ((active[i].transform.position - position).sqrMagnitude <= radiusSquared)
            {
                return true;
            }
        }
        return false;
    }

    /// <summary>
    /// 씬 안의 "Campfire" 오브젝트 중 이 스크립트가 없는 것에 붙여 준다. 소리 기능이 생기기 전에 만든 맵도
    /// 맵을 다시 만들지 않고 모닥불 소리가 나게 하려는 것이다. 씬이 열릴 때 한 번만 부른다 (게임 중에는 안 돈다).
    /// </summary>
    public static void AttachToCampfiresInScene()
    {
        Transform[] all = FindObjectsByType<Transform>(FindObjectsInactive.Include, FindObjectsSortMode.None);
        for (int i = 0; i < all.Length; i++)
        {
            if (all[i].name == "Campfire" && !all[i].TryGetComponent(out CampfireAudio _))
            {
                all[i].gameObject.AddComponent<CampfireAudio>();
            }
        }
    }

    private void Awake()
    {
        source = gameObject.AddComponent<AudioSource>();
        source.clip = AudioLibrary.GetAmbience("fire_loop");
        source.loop = true;
        source.playOnAwake = false;
        source.spatialBlend = 1f;
        source.rolloffMode = AudioRolloffMode.Linear;
        source.minDistance = minDistance;
        source.maxDistance = maxDistance;
        source.dopplerLevel = 0f;
        // 여러 캠프가 같은 순간에 같은 소리를 내지 않게 시작 위치를 랜덤으로
        source.time = source.clip != null ? Random.value * source.clip.length : 0f;
    }

    private void OnEnable()
    {
        active.Add(this);
        if (source != null && source.clip != null)
        {
            source.Play();
        }
    }

    private void OnDisable()
    {
        active.Remove(this);
    }

    private void Update()
    {
        // 옵션 슬라이더 변화를 따라간다. 값 대입 하나라 가볍다.
        source.volume = volume * AudioVolume.Sfx;
    }
}
