// =============================================================================
// ExpeditionProgressStore.cs
// 역할: 판이 끝나도 남는 진행(ExpeditionProgressSave)을 파일로 읽고 쓴다.
// 붙이는 곳: 어디에도 붙이지 않는다. static 클래스라서 ExpeditionProgressStore.Current로 읽는다.
//
// 저장 위치: Application.persistentDataPath/progress.json (설정 파일 settings.json 옆)
// 버전·옛 파일 옮기기 규칙은 ExpeditionProgressSave.Upgrade 설명 참고 (CLAUDE.md 10번).
// 저장은 판이 끝날 때 한 번이라 성능 부담이 없다. 쓰다 꺼져도 파일이 반쯤 깨지지 않게 임시 파일에 먼저 쓴다.
// =============================================================================
using System;
using System.IO;
using Unity.Scripting.LifecycleManagement;
using UnityEngine;

// [AutoStaticsCleanup] + partial: Play를 누를 때마다 static 값을 처음 상태로 되돌린다. (Localization.cs 설명 참고)
[AutoStaticsCleanup]
public static partial class ExpeditionProgressStore
{
    private const string FileName = "progress.json";

    private static ExpeditionProgressSave current;
    private static bool readOnly;

    private static string FilePath => Path.Combine(Application.persistentDataPath, FileName);

    /// <summary>지금 진행. 처음 읽을 때 파일에서 불러온다. 고친 뒤에는 Save()를 부른다.</summary>
    public static ExpeditionProgressSave Current
    {
        get
        {
            EnsureLoaded();
            return current;
        }
    }

    private static void EnsureLoaded()
    {
        if (current != null)
        {
            return;
        }
        ExpeditionProgressSave loaded = null;
        string path = FilePath;
        if (File.Exists(path))
        {
            try
            {
                loaded = JsonUtility.FromJson<ExpeditionProgressSave>(File.ReadAllText(path));
            }
            catch (Exception exception) // 파일이 잠겼거나 JSON이 깨진 경우: 빈 진행으로 시작하고 깨진 파일은 건드리지 않는다
            {
                Debug.LogWarning("[ExpeditionProgressStore] 진행 파일을 읽지 못해 이번에는 저장하지 않습니다: " + exception.Message);
                current = new ExpeditionProgressSave();
                readOnly = true; // 깨진 파일을 빈 진행으로 덮어쓰면 기억 조각을 잃는다
                return;
            }
        }
        current = ExpeditionProgressSave.Upgrade(loaded, out bool isFromNewerVersion);
        readOnly = isFromNewerVersion;
        if (readOnly)
        {
            Debug.LogWarning("[ExpeditionProgressStore] 더 새 버전 게임이 만든 진행 파일이라 이번에는 저장하지 않습니다.");
        }
    }

    public static void Save()
    {
        EnsureLoaded();
        if (readOnly)
        {
            return;
        }
        string path = FilePath;
        string tempPath = path + ".tmp";
        try
        {
            File.WriteAllText(tempPath, JsonUtility.ToJson(current, true));
            if (File.Exists(path))
            {
                File.Delete(path);
            }
            File.Move(tempPath, path);
        }
        catch (Exception exception)
        {
            Debug.LogWarning("[ExpeditionProgressStore] 진행을 저장하지 못했습니다: " + exception.Message);
        }
    }
}
