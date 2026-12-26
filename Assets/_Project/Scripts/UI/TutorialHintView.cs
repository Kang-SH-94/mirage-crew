// =============================================================================
// TutorialHintView.cs
// 역할: 화면 왼쪽 아래(가방 칸 위)에 작은 상황 안내 한 줄을 잠깐 띄운다. 예: "[Space] 점프로 턱을 넘어요".
//       안내는 FirstTimeHints가 "그 일이 처음 생긴 순간"에만 부른다 (조작법을 처음부터 줄줄이 설명하지 않는다).
// 붙이는 곳: HUD 캔버스 오브젝트. 판과 글자를 연결한다 (이야기 소품 만들기 도구가 만든다).
//
// 글자 겹침 (CLAUDE.md 9번): 판은 x 30~550, 바닥에서 380~450. 아래 가방 칸(30~276), 가운데 안내 글(x 360~1560, y 296~344),
//   획득 카드(x 580~1340, y 390~500)와 겹치지 않는다. 글은 칸 안에서 자동으로 줄어든다.
// 한 번에 하나만 보이고, 그사이 온 안내는 줄을 세웠다가 차례로 보여 준다 (최대 3개, 넘치면 버린다).
// 눈 피로: 천천히 나타나고 사라진다. 성능: 보일 때만 Update가 돈다. 줄은 미리 만든 배열이라 새 메모리가 없다.
// =============================================================================
using UnityEngine;
using UnityEngine.UI;

public class TutorialHintView : MonoBehaviour
{
    [SerializeField, Tooltip("안내 판 전체 (안 쓸 때는 꺼 둔다)")]
    private CanvasGroup panel;
    [SerializeField, Tooltip("안내 글자")]
    private Text hintText;
    [SerializeField, Min(1f), Tooltip("안내가 떠 있는 시간 (초)")]
    private float showSeconds = 6f;
    [SerializeField, Min(0.1f), Tooltip("나타나고 사라지는 시간 (초)")]
    private float fadeSeconds = 0.5f;

    private const int QueueSize = 3;
    private readonly string[] queue = new string[QueueSize];
    private int queueCount;
    private float shownAt = -100f;
    private bool showing;

    private void Awake()
    {
        panel.alpha = 0f;
        panel.gameObject.SetActive(false);
        enabled = false;
    }

    /// <summary>이미 다 만든 안내 글을 보여 준다 (보이는 게 있으면 줄을 선다).</summary>
    public void Show(string text)
    {
        if (string.IsNullOrEmpty(text))
        {
            return;
        }
        if (!showing)
        {
            Begin(text);
            return;
        }
        if (queueCount < QueueSize)
        {
            queue[queueCount] = text;
            queueCount++;
        }
    }

    private void Begin(string text)
    {
        hintText.text = text;
        shownAt = Time.time;
        showing = true;
        panel.alpha = 0f;
        panel.gameObject.SetActive(true);
        enabled = true;
    }

    private void Update()
    {
        float age = Time.time - shownAt;
        if (age < fadeSeconds)
        {
            panel.alpha = age / fadeSeconds;
        }
        else if (age < showSeconds)
        {
            panel.alpha = 1f;
        }
        else if (age < showSeconds + fadeSeconds)
        {
            panel.alpha = 1f - (age - showSeconds) / fadeSeconds;
        }
        else
        {
            showing = false;
            if (queueCount > 0)
            {
                string next = queue[0];
                for (int i = 1; i < queueCount; i++)
                {
                    queue[i - 1] = queue[i];
                }
                queueCount--;
                queue[queueCount] = null;
                Begin(next);
                return;
            }
            panel.alpha = 0f;
            panel.gameObject.SetActive(false);
            enabled = false;
        }
    }
}
