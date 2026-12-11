// =============================================================================
// HallucinationDebugTools.cs  (개발용)
// 역할: 환각 시스템을 테스트하는 치트 키.
//   F7: 흔들림 힌트 켜기/끄기 (옵션 메뉴가 생기기 전 임시)
//   F8: 환각 모드 바꾸기 (확률대로 → 무조건 걸림 → 무조건 안 걸림) 하고 지역을 새로 시작
//   F9: 정답 보기 켜기/끄기 (가짜는 보라색, 안 보이던 진짜 함정은 붉은색으로 드러난다)
// 붙이는 곳: HallucinationSystem 오브젝트 (HallucinationAuthority와 같이). 맵 빌더가 붙인다.
//
// 에디터와 Development Build(개발용 빌드)에서만 동작한다. 정식 빌드에서는 안의 코드가 통째로 빠진다.
// #if UNITY_EDITOR || DEVELOPMENT_BUILD: "에디터이거나 개발용 빌드일 때만 이 코드를 넣어라"라는 뜻.
// 클래스 자체는 남겨 둬야 씬에 "스크립트 없음" 경고가 생기지 않는다.
//
// 왼쪽 아래 글자는 개발자만 보는 것이라 번역표를 쓰지 않는다 (플레이어에게는 안 보인다).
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
    private Color phantomColor = new Color(0.62f, 0.45f, 0.85f);

    [SerializeField, Tooltip("정답 보기에서 안 보이던 진짜 함정 색")]
    private Color hiddenTrapColor = new Color(0.85f, 0.42f, 0.42f);

    [SerializeField, Tooltip("왼쪽 아래에 키 안내와 상태 글자를 보여 줄지")]
    private bool showStatusText = true;

#if UNITY_EDITOR || DEVELOPMENT_BUILD
    // URP Lit 머티리얼의 기본 색 칸. 이름 대신 번호로 찾으면 빠르다.
    private static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");

    private bool revealTruth;
    private MaterialPropertyBlock tintBlock;
    // 색을 칠한 그림 목록. 정답 보기를 끄거나 지역이 바뀔 때 원래대로 돌린다.
    private readonly List<Renderer> tintedRenderers = new List<Renderer>(32);
    private readonly List<Renderer> revealedHiddenRenderers = new List<Renderer>(16);
    private readonly List<Renderer> rendererBuffer = new List<Renderer>(8);
    private string statusText = "";
    private GUIStyle statusStyle;

    private void Awake()
    {
        tintBlock = new MaterialPropertyBlock();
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
        revealedHiddenRenderers.Clear();
        ApplyReveal();
        RefreshStatusText();
    }

    private void ApplyReveal()
    {
        ClearTints();
        if (!revealTruth)
        {
            // 정답 보기를 껐으면, 보기 때문에 켰던 숨긴 함정을 다시 끈다.
            for (int i = 0; i < revealedHiddenRenderers.Count; i++)
            {
                revealedHiddenRenderers[i].enabled = false;
            }
            revealedHiddenRenderers.Clear();
            return;
        }

        HallucinationPlan plan = authority.DebugCurrentPlan;
        for (int i = 0; i < plan.HiddenRealTrapIndices.Count; i++)
        {
            Renderer[] renderers = view.DebugGetTrapRenderers(authority.DebugHiddenTrapId(plan.HiddenRealTrapIndices[i]));
            if (renderers == null)
            {
                continue;
            }
            for (int r = 0; r < renderers.Length; r++)
            {
                renderers[r].enabled = true;
                revealedHiddenRenderers.Add(renderers[r]);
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
            pool[i].GetComponentsInChildren(rendererBuffer);
            for (int r = 0; r < rendererBuffer.Count; r++)
            {
                Tint(rendererBuffer[r], phantomColor);
            }
        }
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
        string truth = "(F9 to reveal)";
        if (revealTruth)
        {
            HallucinationPlan plan = authority.DebugCurrentPlan;
            truth = "Hallucinating: " + (plan.IsHallucinating ? "YES" : "no")
                + "  hidden traps: " + plan.HiddenRealTrapIndices.Count
                + "  fake traps: " + plan.FakeTrapSpotIndices.Count
                + "  fake treasures: " + plan.FakeTreasureSpotIndices.Count
                + "  seed: " + authority.DebugCurrentSeed;
        }
        statusText = "[DEBUG] F7 wobble: " + (VisualComfortSettings.HallucinationWobbleEnabled ? "on" : "off")
            + "   F8 mode: " + authority.ForceMode
            + "   F9 reveal: " + (revealTruth ? "on" : "off")
            + "\n" + truth;
    }

    private void OnGUI()
    {
        if (!showStatusText)
        {
            return;
        }
        if (statusStyle == null)
        {
            statusStyle = new GUIStyle(GUI.skin.label) { fontSize = 16 };
            statusStyle.normal.textColor = new Color(1f, 1f, 1f, 0.85f);
        }
        GUI.Label(new Rect(16f, Screen.height - 60f, 1200f, 50f), statusText, statusStyle);
    }
#endif
}
