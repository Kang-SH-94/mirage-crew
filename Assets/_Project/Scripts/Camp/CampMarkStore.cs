// =============================================================================
// CampMarkStore.cs
// 역할: 기록 돌의 표시를 파일(camp-marks.json)에 읽고 쓴다. 판이 끝나도 남는다.
// 붙이는 곳: 어디에도 붙이지 않는다. static 클래스라서 CampMarkStore.GetMark(...)로 읽는다.
//
// 저장 위치: Application.persistentDataPath/camp-marks.json (PC마다 따로, 멀티에서도 "내" 기록).
// 설정 저장(GameSettingsStore)과 같이 임시 파일에 먼저 쓰고 이름을 바꿔서, 저장 도중 꺼져도 옛 파일이 남는다.
// 버전 규칙은 CampMarkSave 참고.
// =============================================================================
using System;
using System.IO;
using Unity.Scripting.LifecycleManagement;
using UnityEngine;

// [AutoStaticsCleanup] + partial: Play를 누를 때마다 static 값을 처음 상태로 되돌린다. (Localization.cs 설명 참고)
[AutoStaticsCleanup]
public static partial class CampMarkStore
{
    private const string FileName = "camp-marks.json";

    private static CampMarkSave current;
    // 더 새 버전 파일이면 덮어쓰지 않는다 (CampMarkSave.Upgrade 설명)
    private static bool readOnly;

    private static string FilePath => Path.Combine(Application.persistentDataPath, FileName);

    public static int GetMark(int stoneId)
    {
        EnsureLoaded();
        return current.GetMark(stoneId);
    }

    public static void SetMark(int stoneId, int mark)
    {
        EnsureLoaded();
        current.SetMark(stoneId, mark);
        Save();
    }

    private static void EnsureLoaded()
    {
        if (current != null)
        {
            return;
        }
        CampMarkSave loaded = null;
        string path = FilePath;
        if (File.Exists(path))
        {
            try
            {
                loaded = JsonUtility.FromJson<CampMarkSave>(File.ReadAllText(path));
            }
            catch (Exception exception) // 파일이 잠겼거나 JSON이 깨진 경우: 빈 기록으로 시작한다
            {
                Debug.LogWarning("[CampMarkStore] 기록 파일을 읽지 못해 빈 기록으로 시작합니다: " + exception.Message);
            }
        }
        current = CampMarkSave.Upgrade(loaded, out bool isFromNewerVersion);
        readOnly = isFromNewerVersion;
        if (readOnly)
        {
            Debug.LogWarning("[CampMarkStore] 더 새 버전 게임이 만든 기록 파일이라 이번에는 저장하지 않습니다.");
        }
    }

    private static void Save()
    {
        if (readOnly)
        {
            return;
        }
        string path = FilePath;
        string tempPath = path + ".tmp";
        try
        {
            File.WriteAllText(tempPath, JsonUtility.ToJson(current));
            if (File.Exists(path))
            {
                File.Delete(path);
            }
            File.Move(tempPath, path);
        }
        catch (Exception exception)
        {
            Debug.LogWarning("[CampMarkStore] 기록을 저장하지 못했습니다: " + exception.Message);
        }
    }
}
