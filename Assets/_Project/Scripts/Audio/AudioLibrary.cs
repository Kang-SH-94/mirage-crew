// =============================================================================
// AudioLibrary.cs
// 역할: 소리 파일(AudioClip)을 이름으로 찾아 주는 창고. Resources/Audio 아래 파일을 읽는다.
// 붙이는 곳: 어디에도 붙이지 않는다. static 클래스. AudioDirector가 시작할 때 Preload()를 부른다.
//
// 왜 Resources 폴더인가:
//   소리 칸을 Inspector에 일일이 끌어다 놓지 않아도 이름만 알면 찾을 수 있어서, 소리를 추가할 때 씬을 고칠 일이 없다.
//   짧은 효과음은 한꺼번에 읽어 두고(Preload), 긴 음악·환경음은 쓸 때 하나씩 읽는다 (메모리 절약).
//   Resources 안의 파일은 전부 빌드에 들어가지만, 우리 소리는 전부 쓰이는 것이라 낭비가 없다.
// =============================================================================
using System.Collections.Generic;
using UnityEngine;

public static class AudioLibrary
{
    private const string SfxFolder = "Audio/Sfx";
    private const string AmbienceFolder = "Audio/Ambience";
    private const string MusicFolder = "Audio/Music";

    // 이름 → 소리. 처음에 채워 두면 게임 중에는 읽기만 해서 가비지가 생기지 않는다.
    private static readonly Dictionary<string, AudioClip> sfx = new Dictionary<string, AudioClip>();
    private static readonly Dictionary<string, AudioClip> loops = new Dictionary<string, AudioClip>();
    private static bool preloaded;

    // Play를 다시 누를 때 지난 판의 창고를 비운다 (도메인 다시 불러오기를 끈 에디터에서도 안전하게)
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics()
    {
        sfx.Clear();
        loops.Clear();
        variantNames.Clear();
        preloaded = false;
    }

    /// <summary>효과음을 모두 읽어 둔다. 시작할 때 한 번만 부른다.</summary>
    public static void Preload()
    {
        if (preloaded)
        {
            return;
        }
        preloaded = true;
        AudioClip[] clips = Resources.LoadAll<AudioClip>(SfxFolder);
        for (int i = 0; i < clips.Length; i++)
        {
            sfx[clips[i].name] = clips[i];
        }
    }

    /// <summary>효과음을 이름으로 찾는다. 없으면 null (소리 없이 넘어간다).</summary>
    public static AudioClip GetSfx(string name)
    {
        sfx.TryGetValue(name, out AudioClip clip);
        return clip;
    }

    /// <summary>
    /// 변형이 여러 개인 소리에서 하나를 고른다. 예: GetSfxVariant("step_dirt", 2) → "step_dirt_3".
    /// 이름을 합치지 않고 미리 만든 표를 쓰려고, 호출하는 쪽이 접두어 + 번호를 넘긴다.
    /// </summary>
    public static AudioClip GetSfxVariant(string prefix, int variantIndex)
    {
        // 글자 합치기는 가비지를 만든다. 그래서 (접두어, 번호) → 이름을 한 번만 만들어 기억해 둔다.
        return GetSfx(VariantName(prefix, variantIndex));
    }

    // 접두어 → 번호별 이름표 목록 ("step_dirt" → { "step_dirt_1", "step_dirt_2", ... })
    private static readonly Dictionary<string, List<string>> variantNames = new Dictionary<string, List<string>>();

    private static string VariantName(string prefix, int variantIndex)
    {
        if (!variantNames.TryGetValue(prefix, out List<string> names))
        {
            names = new List<string>();
            variantNames.Add(prefix, names);
        }
        while (names.Count <= variantIndex)
        {
            names.Add(prefix + "_" + (names.Count + 1)); // 처음 필요할 때만 글자를 합친다
        }
        return names[variantIndex];
    }

    /// <summary>환경음 루프를 읽는다 (한 번 읽은 것은 기억해 둔다).</summary>
    public static AudioClip GetAmbience(string name)
    {
        return GetLoop(AmbienceFolder, name);
    }

    /// <summary>배경음악을 읽는다 (한 번 읽은 것은 기억해 둔다).</summary>
    public static AudioClip GetMusic(string name)
    {
        return GetLoop(MusicFolder, name);
    }

    private static AudioClip GetLoop(string folder, string name)
    {
        if (!loops.TryGetValue(name, out AudioClip clip))
        {
            clip = Resources.Load<AudioClip>(folder + "/" + name); // 처음 한 번만 글자를 합친다
            loops.Add(name, clip); // 없으면 null로 기억해서 매번 찾지 않는다
        }
        return clip;
    }
}
