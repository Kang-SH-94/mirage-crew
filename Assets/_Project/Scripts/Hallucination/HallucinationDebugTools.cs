// =============================================================================
// HallucinationDebugTools.cs  (개발용)
// 역할: 환각 시스템을 테스트하는 치트 키.
//   F7: 흔들림 힌트 켜기/끄기 (옵션 메뉴가 생기기 전 임시)
//   F8: 환각 모드 바꾸기 (확률대로 → 무조건 걸림 → 무조건 안 걸림) 하고 지역을 새로 시작
//   F9: 정답 보기 켜기/끄기 (가짜는 보라색 + "가짜" 이름표, 안 보이던 진짜 함정은 붉은색 + "숨은 함정" 이름표)
//       이번 지역에서 환각에 안 걸렸으면 드러날 것이 없으므로, 그렇다고 글자로 크게 알려 준다.
// 붙이는 곳: HallucinationSystem 오브젝트 (HallucinationAuthority와 같이). 맵 빌더가 붙인다.
//
// 에디터와 Development Build(개발용 빌드)에서만 동작한다. 정식 빌드에서는 안의 코드가 통째로 빠진다.
// #if UNITY_EDITOR || DEVELOPMENT_BUILD: "에디터이거나 개발용 빌드일 때만 이 코드를 넣어라"라는 뜻.
// 클래스 자체는 남겨 둬야 씬에 "스크립트 없음" 경고가 생기지 않는다.
//
// 왼쪽 아래 글자와 이름표는 개발자만 보는 것이라 번역표를 쓰지 않는다 (플레이어에게는 안 보인다).
// =============================================================================
using System.Collections.Generic;
using UnityEngine;
#if UNITY_EDITOR || DEVELOPMENT_BUILD
using UnityEngine.InputSystem;
#endif

public class HallucinationDebugTools : MonoBehaviour
{
    [SerializeField, Tooltip("서버 역할 (정답을 여기서 읽는다)")]
    private HallucinationAuthority authority;

    [SerializeField, Tooltip("화면 쪽 (색을 칠할 물체를 여기서 찾는다)")]
    private HallucinationView view;

    [SerializeField, Tooltip("정답 보기에서 가짜 물체 색")]
    private Color phantomColor = new Color(0.78f, 0.38f, 1f);

    [SerializeField, Tooltip("정답 보기에서 안 보이던 진짜 함정 색")]
    private Color hiddenTrapColor = new Color(1f, 0.35f, 0.3f);

    [SerializeField, Tooltip("왼쪽 아래에 키 안내와 상태 글자를 보여 줄지")]
    private bool showStatusText = true;

#if UNITY_EDITOR || DEVELOPMENT_BUILD
    // URP Lit 머티리얼의 기본 색 칸. 이름 대신 번호로 찾으면 빠르다.
    private static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");

    private bool revealTruth;
    private MaterialPropertyBlock tintBlock;
    // 색을 칠한 그림 목록. 정답 보기를 끄거나 지역이 바뀔 때 원래대로 돌린다.
    private readonly List<Renderer> tintedRenderers = new List<Renderer>(32);
    private readonly List<Renderer> rendererBuffer = new List<Renderer>(8);
    private string statusText = "";
    private GUIStyle statusStyle;
    private GUIStyle markerStyle;
    private int styleScreenHeight;
    private Camera mainCamera;

    // 정답 보기 이름표: 위치와 글자. 고정 크기 배열이라 게임 중에 메모리를 새로 잡지 않는다.
    private const int MaxMarkers = 16;
    private const string PhantomMarkerText = "가짜";
    private const string HiddenTrapMarkerText = "숨은 함정";
    private readonly Vector3[] markerPositions = new Vector3[MaxMarkers];
    private readonly string[] markerTexts = new string[MaxMarkers];
    private int markerCount;

    private void Awake()
    {
        tintBlock = new MaterialPropertyBlock();
        mainCamera = Camera.main;
    }

    private void OnEnable()
    {
        authority.RegionStarted += OnRegionStarted;
    }

    private void OnDisable()
    {
        authority.RegionStarted -= OnRegionStarted;
    }

    private void Update()
    {
        Keyboard keyboard = Keyboard.current;
        if (keyboard == null)
        {
            return;
        }

        if (keyboard.f7Key.wasPressedThisFrame)
        {
            VisualComfortSettings.HallucinationWobbleEnabled = !VisualComfortSettings.HallucinationWobbleEnabled;
            RefreshStatusText();
        }
        if (keyboard.f8Key.wasPressedThisFrame)
        {
            authority.ForceMode = NextMode(authority.ForceMode);
            authority.StartRegion(HallucinationAuthority.NewRandomSeed());
        }
        if (keyboard.f9Key.wasPressedThisFrame)
        {
            revealTruth = !revealTruth;
            ApplyReveal();
            RefreshStatusText();
        }
    }

    private void OnRegionStarted()
    {
        // 지역이 새로 시작되면 화면 쪽이 함정을 다시 보이게/숨기게 정리하므로, 칠한 색을 지우고 다시 칠한다.
        ApplyReveal();
        RefreshStatusText();
    }

    private void ApplyReveal()
    {
        ClearTints();
        markerCount = 0;
        if (!revealTruth)
        {
            // 정답 보기를 껐으면, 보기 때문에 켰던 숨긴 함정을 지금 숨김 상태대로 되돌린다.
            // (그사이 발동해서 드러난 함정은 그대로 보인다)
            view.DebugRestoreTrapVisibility();
            return;
        }

        HallucinationPlan plan = authority.DebugCurrentPlan;
        for (int i = 0; i < plan.HiddenRealTrapIndices.Count; i++)
        {
            int trapId = authority.DebugHiddenTrapId(plan.HiddenRealTrapIndices[i]);
            if (!view.DebugIsTrapHidden(trapId))
            {
                continue; // 이미 발동해서 드러났다
            }
            Renderer[] renderers = view.DebugGetTrapRenderers(trapId);
            if (renderers == null || renderers.Length == 0)
            {
                continue;
            }
            AddMarker(renderers[0].transform.position, HiddenTrapMarkerText);
            for (int r = 0; r < renderers.Length; r++)
            {
                renderers[r].enabled = true;
                Tint(renderers[r], hiddenTrapColor);
            }
        }
        TintPhantoms(view.DebugTrapPool);
        TintPhantoms(view.DebugTreasurePool);
    }

    private void TintPhantoms(PhantomObject[] pool)
    {
        for (int i = 0; i < pool.Length; i++)
        {
            if (!pool[i].IsInUse || !authority.DebugIsPhantom(pool[i].SightingId))
            {
                continue;
            }
            AddMarker(pool[i].transform.position, PhantomMarkerText);
            pool[i].GetComponentsInChildren(rendererBuffer);
            for (int r = 0; r < rendererBuffer.Count; r++)
            {
                Tint(rendererBuffer[r], phantomColor);
            }
        }
    }

    private void AddMarker(Vector3 position, string text)
    {
        if (markerCount >= MaxMarkers)
        {
            return;
        }
        markerPositions[markerCount] = position + Vector3.up * 1.4f; // 물체 위쪽에 띄운다
        markerTexts[markerCount] = text;
        markerCount++;
    }

    private void Tint(Renderer renderer, Color color)
    {
        // MaterialPropertyBlock: 머티리얼 파일을 바꾸지 않고 이 물체 하나만 색을 바꾼다.
        // (일괄 그리기가 깨져 조금 느려지지만 디버그 중에만 쓰므로 괜찮다)
        tintBlock.Clear();
        tintBlock.SetColor(BaseColorId, color);
        renderer.SetPropertyBlock(tintBlock);
        tintedRenderers.Add(renderer);
    }

    private void ClearTints()
    {
        for (int i = 0; i < tintedRenderers.Count; i++)
        {
            if (tintedRenderers[i] != null)
            {
                tintedRenderers[i].SetPropertyBlock(null);
            }
        }
        tintedRenderers.Clear();
    }

    private static HallucinationForceMode NextMode(HallucinationForceMode mode)
    {
        switch (mode)
        {
            case HallucinationForceMode.Random: return HallucinationForceMode.AlwaysOn;
            case HallucinationForceMode.AlwaysOn: return HallucinationForceMode.AlwaysOff;
            default: return HallucinationForceMode.Random;
        }
    }

    // 글자는 값이 바뀔 때만 새로 만든다. 매 프레임 만들면 가비지가 쌓인다.
    private void RefreshStatusText()
    {
        string truth = "F9: 정답 보기";
        if (revealTruth)
        {
            HallucinationPlan plan = authority.DebugCurrentPlan;
            if (plan.IsHallucinating)
            {
                truth = "정답 보기 켜짐 - 환각 중: 숨은 진짜 함정 " + plan.HiddenRealTrapIndices.Count + "개(붉은색), 가짜 함정 "
                    + plan.FakeTrapSpotIndices.Count + "개 / 가짜 보물 " + plan.FakeTreasureSpotIndices.Count + "개(보라색)";
            }
            else
            {
                // 환각이 아니면 드러날 것이 없다. 아무 변화가 없어서 고장 난 것처럼 보이지 않게 분명히 알려 준다.
                truth = "정답 보기 켜짐 - 이번 지역은 환각이 아니라 가짜가 없어요. F8로 '무조건 걸림'으로 바꿔 보세요.";
            }
        }
        statusText = "[개발용] F7 흔들림: " + (VisualComfortSettings.HallucinationWobbleEnabled ? "켬" : "끔")
            + "   F8 환각 모드: " + ModeName(authority.ForceMode)
            + "   seed " + authority.DebugCurrentSeed
            + "\n" + truth;
    }

    private static string ModeName(HallucinationForceMode mode)
    {
        switch (mode)
        {
            case HallucinationForceMode.AlwaysOn: return "무조건 걸림";
            case HallucinationForceMode.AlwaysOff: return "무조건 안 걸림";
            default: return "확률대로";
        }
    }

    private void OnGUI()
    {
        // 옵션 메뉴가 열려 있으면 그리지 않는다. OnGUI 글자는 어떤 UI보다도 위에 그려져서 메뉴를 덮기 때문.
        if (GameplayInputGate.IsMenuOpen)
        {
            return;
        }
        if (!showStatusText && markerCount == 0)
        {
            return;
        }
        // 글자 크기를 화면 높이에 맞춘다. Game 창이 작아도 읽히고, 커져도 너무 작지 않게.
        if (statusStyle == null || styleScreenHeight != Screen.height)
        {
            styleScreenHeight = Screen.height;
            int fontSize = Mathf.Max(13, Screen.height / 42);
            statusStyle = new GUIStyle(GUI.skin.box) { fontSize = fontSize, alignment = TextAnchor.MiddleLeft, wordWrap = true };
            statusStyle.normal.textColor = Color.white;
            markerStyle = new GUIStyle(GUI.skin.box) { fontSize = fontSize, alignment = TextAnchor.MiddleCenter };
            markerStyle.normal.textColor = Color.white;
        }

        if (showStatusText)
        {
            // 화면 아래쪽 가운데 띠. 왼쪽 위 체력바·HUD와 겹치지 않는다.
            float height = statusStyle.fontSize * 3.2f;
            // 왼쪽 위 체력 막대 바로 아래에 둔다. HUD는 1080 높이 기준으로 그려지므로 같은 비율로 맞춘다
            // (체력 막대 아래 끝 = 기준 높이 64, 여유를 두고 80부터). 화면 아래 가운데는 상호작용 안내 자리라 비운다.
            float hudScale = Screen.height / 1080f;
            GUI.Box(new Rect(30f * hudScale, 80f * hudScale, Screen.width * 0.42f, height), statusText, statusStyle);
        }

        if (revealTruth && mainCamera != null)
        {
            float width = markerStyle.fontSize * 6f;
            float height = markerStyle.fontSize * 1.8f;
            for (int i = 0; i < markerCount; i++)
            {
                Vector3 screen = mainCamera.WorldToScreenPoint(markerPositions[i]);
                if (screen.z <= 0f)
                {
                    continue; // 카메라 뒤쪽
                }
                // 화면 좌표는 아래가 0, GUI 좌표는 위가 0이라 y를 뒤집는다.
                GUI.Box(new Rect(screen.x - width * 0.5f, Screen.height - screen.y - height * 0.5f, width, height), markerTexts[i], markerStyle);
            }
        }
    }
#endif
}
