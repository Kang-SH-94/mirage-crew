// =============================================================================
// PlayLogRecorder.cs
// 역할: 테스트 플레이를 글 파일로 남긴다. 언제 어디서 무엇에 맞았는지, 쓰러졌는지, 어디서 느려졌는지, 어떤 오류가 났는지.
//       이상한 것을 보면 ` 키(숫자 1 왼쪽)를 누른다. 그 순간의 자리와 방향이 "★ 표시"로 남고 화면도 한 장 저장된다.
// 붙이는 곳: 씬에 붙이지 않는다. 게임이 시작되면 스스로 만들어진다 (정식 빌드에서는 만들어지지 않는다: DevTools).
// 저장 위치: Application.persistentDataPath/play-logs/날짜-시각.txt (최근 20판만 남긴다)
//            에디터 메뉴 Mirage Crew → Open Play Logs(플레이 기록 폴더 열기)로 연다.
//
// 숨겨진 정보 (CLAUDE.md 7번): "이 PC의 내가 이미 겪은 일"만 적는다. 방장 PC에 있는 남의 의뢰·잔액·신기루 정체는
//   적지 않는다. 방장이 기록 파일을 열어 보면 비밀이 새기 때문이다. 새 항목을 더할 때도 이 규칙을 지킨다.
//
// 성능: 일이 있을 때만 글을 만든다. 매 프레임에는 숫자 몇 개만 더한다.
// =============================================================================
using System;
using System.IO;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;

public class PlayLogRecorder : MonoBehaviour
{
    // 기록 전체를 끄는 스위치. 문제가 생기면 false로 바꾼다.
    private const bool RecordingOn = true;

    private const string FolderName = "play-logs";
    private const int FilesToKeep = 20;
    // 이만큼마다 지나온 자리와 평균 프레임을 한 줄 적는다 (초)
    private const float SummaryInterval = 15f;
    // 한 장면이 이보다 오래 걸리면 "끊김"으로 적는다 (초). 0.1초면 사람이 분명히 느낀다.
    private const float HitchSeconds = 0.1f;
    // 끊김이 이어질 때 줄이 쏟아지지 않게 두는 간격 (초)
    private const float HitchLogGap = 2f;
    // 씬을 연 직후는 원래 느리니 끊김으로 적지 않는다 (초)
    private const float SceneWarmup = 3f;

    /// <summary>기록 폴더. 에디터 메뉴가 연다.</summary>
    public static string FolderPath => Path.Combine(Application.persistentDataPath, FolderName);

    private readonly PlayLogText text = new PlayLogText();
    private StreamWriter writer;
    private string filePath;
    private int markCount;

    private PlayerHealth health;
    private RewardAuthority rewards;
    private RunDirector run;
    private MonsterEffectReceiver monsterEffects;
    private Transform player;
    private int lastTarget;
    private RunPhase lastPhase;

    private float sceneStartTime;
    private float summaryTime;
    private int summaryFrames;
    private float worstFrame;
    private float nextHitchLogTime;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    private static void CreateOnGameStart()
    {
        if (!RecordingOn || !DevTools.Enabled)
        {
            return;
        }
        GameObject recorder = new GameObject("PlayLogRecorder");
        DontDestroyOnLoad(recorder);
        recorder.AddComponent<PlayLogRecorder>();
    }

    private void Awake()
    {
        try
        {
            Directory.CreateDirectory(FolderPath);
            foreach (string old in PlayLogText.FilesToDelete(Directory.GetFiles(FolderPath, "*.txt"), FilesToKeep - 1))
            {
                File.Delete(old);
                foreach (string picture in Directory.GetFiles(FolderPath, Path.GetFileNameWithoutExtension(old) + "-*.png"))
                {
                    File.Delete(picture);
                }
            }
            filePath = Path.Combine(FolderPath, DateTime.Now.ToString("yyyyMMdd-HHmmss") + ".txt");
            writer = new StreamWriter(filePath, false) { AutoFlush = true }; // AutoFlush: 게임이 갑자기 꺼져도 마지막 줄까지 남게
            writer.WriteLine($"Mirage Crew 플레이 기록 {DateTime.Now:yyyy-MM-dd HH:mm:ss}, 버전 {Application.version}, Unity {Application.unityVersion}");
            writer.WriteLine($"PC: {SystemInfo.graphicsDeviceName}, {SystemInfo.processorType}, 램 {SystemInfo.systemMemorySize}MB, 화면 {Screen.width}x{Screen.height}");
        }
        catch (Exception error) when (error is IOException || error is UnauthorizedAccessException)
        {
            // 디스크가 꽉 찼거나 쓸 수 없는 폴더: 기록만 포기하고 게임은 그대로 한다
            Debug.LogWarning("[플레이 기록] 파일을 만들 수 없어 이번에는 기록하지 않습니다: " + error.Message);
            Destroy(gameObject);
        }
    }

    private void OnEnable()
    {
        SceneManager.sceneLoaded += HandleSceneLoaded;
        Application.logMessageReceived += HandleLog;
    }

    private void OnDisable()
    {
        SceneManager.sceneLoaded -= HandleSceneLoaded;
        Application.logMessageReceived -= HandleLog;
        Unsubscribe();
    }

    private void OnDestroy()
    {
        if (writer != null)
        {
            Write("끝", "기록 끝");
            CloseFile();
        }
    }

    private void Update()
    {
        Keyboard keyboard = Keyboard.current;
        if (keyboard != null && keyboard.backquoteKey.wasPressedThisFrame)
        {
            MarkMoment();
        }

        float frame = Time.unscaledDeltaTime;
        summaryFrames++;
        summaryTime += frame;
        worstFrame = Mathf.Max(worstFrame, frame);
        if (frame > HitchSeconds && Time.unscaledTime > nextHitchLogTime && Time.unscaledTime - sceneStartTime > SceneWarmup)
        {
            nextHitchLogTime = Time.unscaledTime + HitchLogGap;
            Write("끊김", $"한 장면에 {frame * 1000f:F0}ms");
        }
        if (summaryTime >= SummaryInterval)
        {
            Write("지나감", $"평균 {summaryFrames / summaryTime:F0}fps, 가장 느린 장면 {worstFrame * 1000f:F0}ms");
            ResetSummary();
        }
    }

    // 이상한 순간 표시: 자리·방향 한 줄 + 화면 한 장
    private void MarkMoment()
    {
        markCount++;
        string picture = Path.GetFileNameWithoutExtension(filePath) + "-" + markCount + ".png";
        ScreenCapture.CaptureScreenshot(Path.Combine(FolderPath, picture));
        Write("★ 표시", $"{markCount}번째, 화면 {picture}");
        Debug.Log($"[플레이 기록] {markCount}번째 표시를 남겼습니다: {filePath}");
    }

    // ---------------------------------------------------------------- 씬마다 다시 연결

    private void HandleSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        Unsubscribe();
        // 씬을 열 때 한 번만 찾는다 (매 프레임 찾지 않는다). 메인 메뉴처럼 없는 씬에서는 null로 남는다.
        health = FindAnyObjectByType<PlayerHealth>();
        rewards = FindAnyObjectByType<RewardAuthority>();
        run = FindAnyObjectByType<RunDirector>();
        monsterEffects = FindAnyObjectByType<MonsterEffectReceiver>();
        player = health != null ? health.transform : null;
        Subscribe();
        sceneStartTime = Time.unscaledTime;
        ResetSummary();
        Write("씬", scene.name);
    }

    private void Subscribe()
    {
        if (health != null)
        {
            health.Damaged += HandleDamaged;
            health.Died += HandleDied;
            health.Respawned += HandleRespawned;
        }
        if (rewards != null)
        {
            rewards.LocalLootFound += HandleLootFound;
            rewards.LootSold += HandleLootSold;
            rewards.SupplyPurchased += HandleSupplyPurchased;
        }
        if (run != null)
        {
            lastTarget = run.TargetWaypoint;
            lastPhase = run.Phase;
            run.StateChanged += HandleRunChanged;
        }
        if (monsterEffects != null)
        {
            monsterEffects.Hit += HandleMonsterHit;
            monsterEffects.Stolen += HandleStolen;
        }
    }

    // 사라진 오브젝트도 C# 이벤트는 남아 있을 수 있어, null이 아닌 것은 모두 끊는다.
    // "is not null"을 쓰는 이유: Unity의 "!= null"은 이미 사라진 오브젝트를 없다고 해서 끊지 못한다.
    private void Unsubscribe()
    {
        if (health is not null)
        {
            health.Damaged -= HandleDamaged;
            health.Died -= HandleDied;
            health.Respawned -= HandleRespawned;
        }
        if (rewards is not null)
        {
            rewards.LocalLootFound -= HandleLootFound;
            rewards.LootSold -= HandleLootSold;
            rewards.SupplyPurchased -= HandleSupplyPurchased;
        }
        if (run is not null)
        {
            run.StateChanged -= HandleRunChanged;
        }
        if (monsterEffects is not null)
        {
            monsterEffects.Hit -= HandleMonsterHit;
            monsterEffects.Stolen -= HandleStolen;
        }
        health = null;
        rewards = null;
        run = null;
        monsterEffects = null;
        player = null;
    }

    // ---------------------------------------------------------------- 내가 겪은 일

    private void HandleDamaged(DamageInfo info) => Write("맞음", $"{info.amount} ({info.style}), 남은 체력 {info.remainingHealth}");
    private void HandleDied(DeathCause cause) => Write("쓰러짐", cause.ToString());
    private void HandleRespawned() => Write("다시 일어남", null);
    private void HandleLootFound(string lootKey) => Write("얻음", lootKey);
    private void HandleLootSold(int count, int gold) => Write("팔기", $"{count}개, {gold} 골드");
    private void HandleSupplyPurchased(ItemKind kind, int count) => Write("사기", $"{kind} {count}개");
    private void HandleMonsterHit(MonsterKind kind, int damage) => Write("몬스터", $"{kind}에게 {damage}");
    private void HandleStolen(int gold) => Write("몬스터", $"{gold} 골드를 도둑맞음");

    // 원정 상태는 인원수·초 세기 때문에도 자주 바뀐다. 목표나 단계가 바뀔 때만 적는다.
    private void HandleRunChanged()
    {
        if (run.TargetWaypoint == lastTarget && run.Phase == lastPhase)
        {
            return;
        }
        lastTarget = run.TargetWaypoint;
        lastPhase = run.Phase;
        Write("원정", $"목표 {lastTarget} ({run.TargetNameKey}), 단계 {lastPhase}, 걸린 시간 {run.ElapsedSeconds:F0}초");
    }

    // Console(콘솔)의 오류. 보통 글과 경고는 양이 많아 적지 않는다.
    private void HandleLog(string message, string stackTrace, LogType type)
    {
        if (type != LogType.Error && type != LogType.Exception && type != LogType.Assert)
        {
            return;
        }
        if (text.ShouldWriteError(message, out int count))
        {
            Write("오류", $"{message} ({count}번째) {PlayLogText.FirstUsefulFrame(stackTrace)}");
        }
    }

    // ---------------------------------------------------------------- 쓰기

    private void Write(string kind, string detail)
    {
        if (writer == null)
        {
            return;
        }
        // 게임이 꺼지는 중에는 플레이어가 먼저 사라졌을 수 있다
        Vector3 position = player != null ? player.position : Vector3.zero;
        float yaw = player != null ? player.eulerAngles.y : 0f;
        try
        {
            writer.WriteLine(PlayLogText.Line(Time.unscaledTime, kind, detail, position.x, position.y, position.z, yaw));
        }
        catch (IOException)
        {
            // 디스크가 꽉 참 등. 여기서 오류를 찍으면 그 오류를 또 적으려다 끝없이 돈다. 조용히 기록을 멈춘다.
            CloseFile();
        }
    }

    private void CloseFile()
    {
        StreamWriter closing = writer;
        writer = null; // 먼저 비워서, 닫다가 오류가 나도 다시 쓰지 않게
        try
        {
            closing.Dispose();
        }
        catch (IOException)
        {
            // 닫을 때 남은 글을 못 쓴 경우. 이미 기록을 멈췄으니 할 일이 없다.
        }
    }

    private void ResetSummary()
    {
        summaryTime = 0f;
        summaryFrames = 0;
        worstFrame = 0f;
    }
}
