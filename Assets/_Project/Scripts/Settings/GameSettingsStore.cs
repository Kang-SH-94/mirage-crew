// =============================================================================
// GameSettingsStore.cs
// 역할: 지금 쓰고 있는 설정(GameSettingsData)을 들고 있고, 설정 파일로 저장하고 불러온다.
//       설정이 바뀌면 Changed 이벤트로 알려서 화면·소리·조작 쪽이 새 값을 반영하게 한다.
// 붙이는 곳: 어디에도 붙이지 않는다. static 클래스라서 GameSettingsStore.Current로 읽는다.
//
// 저장 위치: Application.persistentDataPath/settings.json
//   (Windows 예: C:\Users\이름\AppData\LocalLow\회사이름\Mirage Crew\settings.json)
//   사람이 메모장으로 열어 읽을 수 있는 JSON 글자다. 맨 위 "version"이 파일 형식 번호다 (CLAUDE.md 10번).
//
// 값을 바꾸는 방법은 하나뿐이다: Current.Clone()으로 사본을 만들어 고친 뒤 Apply(사본).
//   이렇게 하면 "바꾸고 저장 안 함"이나 "바꿨는데 화면에 안 알림" 같은 실수가 생기지 않는다.
// =============================================================================
using System;
using System.IO;
using Unity.Scripting.LifecycleManagement;
using UnityEngine;

// [AutoStaticsCleanup] + partial: Play를 누를 때마다 static 값을 처음 상태로 되돌린다. (Localization.cs 설명 참고)
[AutoStaticsCleanup]
public static partial class GameSettingsStore
{
    private const string FileName = "settings.json";

    // 옵션 메뉴가 생기기 전에 PlayerPrefs에 따로 저장하던 값들. 처음 한 번 새 파일로 옮기고 지운다.
    private const string LegacyWobbleKey = "settings.hallucinationWobble";
    private const string LegacyCameraShakeKey = "settings.cameraShake";

    /// <summary>설정이 바뀐 뒤(저장까지 끝난 뒤) 한 번 불린다.</summary>
    public static event Action Changed;

    private static GameSettingsData current;

    /// <summary>
    /// 지금 쓰고 있는 설정. 읽기만 한다. 바꾸려면 Clone() → 고치기 → Apply().
    /// 처음 읽을 때 파일에서 불러온다.
    /// </summary>
    public static GameSettingsData Current
    {
        get
        {
            if (current == null)
            {
                current = Load();
            }
            return current;
        }
    }

    private static string FilePath => Path.Combine(Application.persistentDataPath, FileName);

    /// <summary>새 설정으로 바꾸고, 파일에 저장하고, 모두에게 알린다.</summary>
    public static void Apply(GameSettingsData newSettings)
    {
        // 사본을 보관한다. 넘겨준 쪽(메뉴)이 나중에 그 상자를 또 고쳐도 지금 설정이 몰래 바뀌지 않게.
        GameSettingsData copy = newSettings.Clone();
        SettingsRules.Sanitize(copy);
        current = copy;
        Save();
        Changed?.Invoke();
    }

    private static GameSettingsData Load()
    {
        string path = FilePath;
        GameSettingsData data;

        if (File.Exists(path))
        {
            string json;
            try
            {
                json = File.ReadAllText(path);
            }
            catch (Exception exception) // 파일이 잠겨 있거나 권한이 없는 경우
            {
                Debug.LogWarning("[GameSettingsStore] 설정 파일을 읽지 못해 기본값으로 시작합니다: " + exception.Message);
                json = null;
            }
            data = SettingsRules.FromJson(json);
        }
        else
        {
            // 처음 켰거나 옛 버전에서 올라온 경우: PlayerPrefs에 남은 옛 값을 옮긴다.
            data = SettingsRules.CreateDefault();
            MoveLegacyPlayerPrefs(data);
            current = data;
            Save();
        }
        return data;
    }

    private static void MoveLegacyPlayerPrefs(GameSettingsData data)
    {
        if (PlayerPrefs.HasKey(LegacyWobbleKey))
        {
            data.hallucinationWobble = PlayerPrefs.GetInt(LegacyWobbleKey, 1) == 1;
            PlayerPrefs.DeleteKey(LegacyWobbleKey);
        }
        if (PlayerPrefs.HasKey(LegacyCameraShakeKey))
        {
            data.cameraShake = PlayerPrefs.GetInt(LegacyCameraShakeKey, 1) == 1;
            PlayerPrefs.DeleteKey(LegacyCameraShakeKey);
        }
        PlayerPrefs.Save();
    }

    private static void Save()
    {
        string path = FilePath;
        string tempPath = path + ".tmp";
        try
        {
            // 임시 파일에 먼저 다 쓰고 이름을 바꾼다.
            // 저장 도중 게임이 꺼져도 원래 파일은 멀쩡하게 남는다 (반쯤 쓴 파일이 남지 않게).
            File.WriteAllText(tempPath, SettingsRules.ToJson(current));
            if (File.Exists(path))
            {
                File.Delete(path);
            }
            File.Move(tempPath, path);
        }
        catch (Exception exception) // 디스크 꽉 참, 권한 없음 등 어떤 이유든
        {
            // 저장 실패는 게임을 멈출 일이 아니다. 이번 판은 바뀐 값으로 계속하고 경고만 남긴다.
            Debug.LogWarning("[GameSettingsStore] 설정을 저장하지 못했습니다: " + exception.Message);
        }
    }
}
