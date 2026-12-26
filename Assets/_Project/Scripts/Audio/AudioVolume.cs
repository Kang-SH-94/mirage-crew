// =============================================================================
// AudioVolume.cs
// 역할: 소리 크기 설정(전체 / 효과음 / 음악)을 실제 소리에 반영하는 창구.
// 붙이는 곳: 어디에도 붙이지 않는다. static 클래스.
//
// 쓰는 법:
//   - 전체 볼륨은 GameSettingsApplier가 AudioListener(귀 역할)에 바로 넣는다. 모든 소리에 곱해진다.
//   - 효과음을 낼 때: source.PlayOneShot(clip, volume * AudioVolume.Sfx)
//   - 음악을 틀 때:   musicSource.volume = 원래볼륨 * AudioVolume.Music (설정이 바뀌면 GameSettingsStore.Changed로 다시)
//
// 왜 AudioMixer(유니티 소리 섞는 판)를 안 쓰나:
//   지금은 소리 종류가 적어서 곱하기 하나로 충분하고, Mixer 파일은 코드로 만들 수 없어 손으로 관리해야 한다.
//   소리에 메아리·필터 같은 효과가 필요해지면 Mixer로 옮긴다.
// =============================================================================
using UnityEngine;

public static class AudioVolume
{
    /// <summary>효과음 크기 배율 (0 ~ 1). 매 소리마다 읽어도 bool/float 하나라 가볍다.</summary>
    public static float Sfx => GameSettingsStore.Current.sfxVolume;

    /// <summary>음악 크기 배율 (0 ~ 1).</summary>
    public static float Music => GameSettingsStore.Current.musicVolume;

    public static void ApplyMaster(GameSettingsData settings)
    {
        AudioListener.volume = settings.masterVolume;
    }
}
