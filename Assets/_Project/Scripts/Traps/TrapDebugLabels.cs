// =============================================================================
// TrapDebugLabels.cs  (개발용)
// 역할: 테스트할 때 F10을 누르면 모든 함정(진짜와 환각 속 가짜) 머리 위에 이름표를 띄우고,
//       왼쪽 위에 함정 이름과 위치 목록을 보여 준다. 다시 누르면 끈다.
// 붙이는 곳: 씬의 "TrapDebugLabels" 오브젝트. 맵 빌더(Build Test Map)가 자동으로 만든다.
//
// 에디터와 Development Build(개발용 빌드)에서만 동작한다. 정식 빌드에서는 안의 코드가 통째로 빠져서
// 숨은 함정 위치나 가짜 여부 같은 숨겨진 정보가 플레이어에게 새지 않는다 (CLAUDE.md 7번).
// #if UNITY_EDITOR || DEVELOPMENT_BUILD: "에디터이거나 개발용 빌드일 때만 이 코드를 넣어라"라는 뜻.
//
// 성능: 함정 목록과 이름 글자는 시작할 때(그리고 언어가 바뀔 때) 한 번만 만든다.
//       왼쪽 위 목록 글자는 켜져 있을 때 1초에 한 번만 새로 만든다 (가짜 함정 위치가 지역마다 바뀌므로).
// =============================================================================
using UnityEngine;
#if UNITY_EDITOR || DEVELOPMENT_BUILD
using System.Text;
using UnityEngine.InputSystem;
#endif

public class TrapDebugLabels : MonoBehaviour
{
    [SerializeField, Tooltip("시작할 때부터 이름표를 켜 둘지")]
    private bool showOnStart = false;

    [SerializeField, Tooltip("이름표를 함정 위 몇 미터에 띄울지")]
    private float labelHeight = 1.6f;

    [SerializeField, Tooltip("왼쪽 위 목록을 새로 만드는 간격 (초)")]
    private float listRefreshInterval = 1f;

#if UNITY_EDITOR || DEVELOPMENT_BUILD
    private bool isShowing;
    private Camera mainCamera;

    // 시작할 때 한 번 찾아 둔 함정 움직임 목록 (진짜 함정과 가짜 풀 모두). 각각 종류(Kind)를 알고 있다.
    private TrapMotion[] motions;
    private bool[] isPhantom;
    private string[] labels;

    private readonly StringBuilder listBuilder = new StringBuilder(512);
    private string listText = "";
    private float nextListRefreshTime;

    private GUIStyle labelStyle;
    private GUIStyle listStyle;

    private void Start()
    {
        mainCamera = Camera.main;
        isShowing = showOnStart;

        // FindObjectsInactive.Include: 꺼져 있는 가짜 함정 풀도 같이 찾는다 (환각에 걸리면 켜진다).
        motions = FindObjectsByType<TrapMotion>(FindObjectsInactive.Include, FindObjectsSortMode.None);
        isPhantom = new bool[motions.Length];
        labels = new string[motions.Length];
        for (int i = 0; i < motions.Length; i++)
        {
            isPhantom[i] = motions[i].TryGetComponent(out PhantomObject _); // _ = 결과는 필요 없고 있는지만 본다
        }
        BuildLabels();
        Localization.LanguageChanged += BuildLabels;
    }

    private void OnDestroy()
    {
        Localization.LanguageChanged -= BuildLabels;
    }

    private void Update()
    {
        if (!DevTools.Enabled)
        {
            return;
        }
        Keyboard keyboard = Keyboard.current;
        if (keyboard != null && keyboard.f10Key.wasPressedThisFrame)
        {
            isShowing = !isShowing;
            nextListRefreshTime = 0f; // 켜자마자 목록을 바로 만든다
        }

        if (isShowing && Time.unscaledTime >= nextListRefreshTime)
        {
            nextListRefreshTime = Time.unscaledTime + listRefreshInterval;
            RebuildList();
        }
    }

    // 이름 글자: "가시 발판", 가짜면 "가시 발판 (환각)". 번역표에서 읽는다.
    private void BuildLabels()
    {
        string phantomSuffix = " " + Localization.Get("trap.debug.phantom");
        for (int i = 0; i < motions.Length; i++)
        {
            string name = Localization.Get(GetNameKey(motions[i].Kind));
            labels[i] = isPhantom[i] ? name + phantomSuffix : name;
        }
        nextListRefreshTime = 0f;
    }

    private static string GetNameKey(TrapKind kind)
    {
        switch (kind)
        {
            case TrapKind.SpikePlate: return "trap.name.spikePlate";
            case TrapKind.Snare: return "trap.name.snare";
            case TrapKind.SwingingLog: return "trap.name.swingingLog";
            case TrapKind.DartRock: return "trap.name.dartRock";
            case TrapKind.JawTrap: return "trap.name.jawTrap";
            case TrapKind.RollingBoulder: return "trap.name.rollingBoulder";
            case TrapKind.SporePuff: return "trap.name.sporePuff";
            case TrapKind.SpearWall: return "trap.name.spearWall";
            default: return "trap.name.pitfall";
        }
    }

    private void RebuildList()
    {
        listBuilder.Length = 0;
        listBuilder.Append("F10 traps\n");
        for (int i = 0; i < motions.Length; i++)
        {
            if (motions[i] == null || !motions[i].gameObject.activeInHierarchy)
            {
                continue; // 지금 쓰지 않는 가짜 함정
            }
            Vector3 p = motions[i].transform.position;
            listBuilder.Append(labels[i]).Append("  (")
                .Append(Mathf.RoundToInt(p.x)).Append(", ").Append(Mathf.RoundToInt(p.z)).Append(")\n");
        }
        listText = listBuilder.ToString();
    }

    private void OnGUI()
    {
        // 옵션 메뉴가 열려 있으면 그리지 않는다. OnGUI 글자는 어떤 UI보다도 위에 그려져서 메뉴를 덮기 때문.
        if (GameplayInputGate.IsMenuOpen)
        {
            return;
        }
        if (!isShowing || mainCamera == null)
        {
            return;
        }
        if (labelStyle == null)
        {
            labelStyle = new GUIStyle(GUI.skin.label) { fontSize = 15, alignment = TextAnchor.MiddleCenter };
            labelStyle.normal.textColor = new Color(1f, 0.95f, 0.85f, 0.95f);
            listStyle = new GUIStyle(GUI.skin.label) { fontSize = 14 };
            listStyle.normal.textColor = new Color(1f, 1f, 1f, 0.85f);
        }

        for (int i = 0; i < motions.Length; i++)
        {
            if (motions[i] == null || !motions[i].gameObject.activeInHierarchy)
            {
                continue;
            }
            Vector3 screen = mainCamera.WorldToScreenPoint(motions[i].transform.position + Vector3.up * labelHeight);
            if (screen.z <= 0f)
            {
                continue; // 카메라 뒤쪽
            }
            // 화면 좌표는 아래가 0, GUI 좌표는 위가 0이라 y를 뒤집는다.
            GUI.Label(new Rect(screen.x - 90f, Screen.height - screen.y - 12f, 180f, 24f), labels[i], labelStyle);
        }
        // 오른쪽 위 골드 글자 아래에 둔다 (왼쪽 위는 체력 막대와 개발용 안내 자리).
        float hudScale = Screen.height / 1080f;
        GUI.Label(new Rect(Screen.width - 436f, 140f * hudScale, 420f, 400f), listText, listStyle);
    }
#endif
}
