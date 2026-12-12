// =============================================================================
// ScreenFader.cs
// 역할: 화면을 검게 덮었다가 다시 밝히는 장막. 지역 통로를 지날 때(순간이동) 화면이 툭 끊기지 않게 가린다.
//       어두워진 순간에 할 일(순간이동)을 한 번 부르고, 잠깐 멈춘 뒤 다시 밝아진다.
// 붙이는 곳: HUD Canvas 안의 화면 전체를 덮는 검은 Image (원정 맵 빌더가 만든다).
//
// 눈 피로 규칙(CLAUDE.md 11번): 번쩍임 없이 부드럽게. 어두워지는 데 0.35초, 밝아지는 데 0.45초.
// 매 프레임 하는 일은 알파 값 하나 바꾸기뿐이고, 할 일이 없으면 스스로 꺼져서(enabled = false) 비용이 0이다.
// =============================================================================
using System;
using UnityEngine;
using UnityEngine.UI;

[RequireComponent(typeof(Image))]
public class ScreenFader : MonoBehaviour
{
    [SerializeField, Tooltip("까맣게 되는 데 걸리는 초")]
    private float fadeOutSeconds = 0.35f;

    [SerializeField, Tooltip("까만 채로 머무는 초 (순간이동한 뒤 주변이 그려질 시간)")]
    private float holdSeconds = 0.2f;

    [SerializeField, Tooltip("다시 밝아지는 데 걸리는 초")]
    private float fadeInSeconds = 0.45f;

    private enum Stage { Idle, FadingOut, Holding, FadingIn }

    private Image image;
    private Stage stage = Stage.Idle;
    private float stageStartTime;
    private Action onBlack; // 까매진 순간 한 번 부를 일

    /// <summary>지금 장막이 움직이는 중인지 (통로가 두 번 겹쳐 불리지 않게 확인한다)</summary>
    public bool IsBusy => stage != Stage.Idle;

    private void Awake()
    {
        image = GetComponent<Image>();
        image.raycastTarget = false; // 마우스 클릭을 막지 않는다
        SetAlpha(0f);
        enabled = false;
    }

    /// <summary>
    /// 화면을 까맣게 했다가 다시 밝힌다. 까매진 순간 atBlack을 한 번 부른다.
    /// atBlack은 부르는 쪽이 미리 만들어 둔 것을 넘긴다 (매번 새로 만들면 가비지가 생긴다).
    /// </summary>
    public void FadeThroughBlack(Action atBlack)
    {
        onBlack = atBlack;
        stage = Stage.FadingOut;
        stageStartTime = Time.time;
        enabled = true;
    }

    private void Update()
    {
        float elapsed = Time.time - stageStartTime;
        switch (stage)
        {
            case Stage.FadingOut:
                SetAlpha(Mathf.Clamp01(elapsed / fadeOutSeconds));
                if (elapsed >= fadeOutSeconds)
                {
                    SetAlpha(1f);
                    Action action = onBlack;
                    onBlack = null;
                    action?.Invoke(); // ?. = 할 일이 없으면 부르지 않는다
                    NextStage(Stage.Holding);
                }
                break;
            case Stage.Holding:
                if (elapsed >= holdSeconds)
                {
                    NextStage(Stage.FadingIn);
                }
                break;
            case Stage.FadingIn:
                SetAlpha(1f - Mathf.Clamp01(elapsed / fadeInSeconds));
                if (elapsed >= fadeInSeconds)
                {
                    SetAlpha(0f);
                    stage = Stage.Idle;
                    enabled = false; // 할 일이 끝나면 Update를 멈춘다
                }
                break;
        }
    }

    private void NextStage(Stage next)
    {
        stage = next;
        stageStartTime = Time.time;
    }

    private void SetAlpha(float alpha)
    {
        Color color = image.color;
        color.a = alpha;
        image.color = color;
    }
}
