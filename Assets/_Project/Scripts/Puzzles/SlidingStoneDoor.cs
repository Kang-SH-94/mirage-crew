// =============================================================================
// SlidingStoneDoor.cs
// 역할: 돌문. Open()을 부르면 문 돌판이 땅속으로 천천히 내려가 길이 열린다. 한 번 열리면 다시 닫히지 않는다
//       (사람이 안에 갇히는 일을 막는다).
// 붙이는 곳: 문 돌판 오브젝트 (BoxCollider 포함). 유적 빌더가 만든다.
//            여는 쪽: PressurePlateDoorLock(발판 둘), MaskDialPuzzle(가면 무늬).
//
// 문 돌판은 움직이므로 "정적(Static)" 표시를 하지 않는다 (정적 묶음 그리기에 들어가면 움직일 수 없다).
// =============================================================================
using UnityEngine;

public class SlidingStoneDoor : MonoBehaviour
{
    [SerializeField, Tooltip("열릴 때 내려가는 깊이 (미터). 문 높이보다 조금 더")]
    private float sinkDepth = 3.4f;

    [SerializeField, Tooltip("다 열리는 데 걸리는 시간 (초). 무거운 돌이 천천히 내려가는 느낌")]
    private float openSeconds = 2.5f;

    [SerializeField, Tooltip("열리기 시작할 때 화면 흔들림 (0이면 안 흔든다). 설정에서 흔들림을 끄면 CameraShake가 무시한다")]
    private float shakeAmount = 0.15f;

    private Vector3 closedPosition;
    private float openProgress; // 0 = 닫힘, 1 = 다 열림
    private bool isOpening;

    public bool IsOpen => isOpening;

    private void Awake()
    {
        closedPosition = transform.localPosition;
        enabled = false;
    }

    /// <summary>문을 연다. 이미 열렸으면 아무 일도 없다.</summary>
    public void Open()
    {
        if (isOpening)
        {
            return;
        }
        isOpening = true;
        AudioDirector.PlaySfx(SfxNames.StoneSlide, transform.position);
        enabled = true;
        if (shakeAmount > 0f)
        {
            CameraShake.Shake(transform.position, shakeAmount);
        }
    }

    private void Update()
    {
        openProgress = Mathf.MoveTowards(openProgress, 1f, Time.deltaTime / openSeconds);
        // SmoothStep: 처음과 끝은 천천히, 가운데는 빠르게. 무거운 물체가 움직이는 느낌.
        float eased = Mathf.SmoothStep(0f, 1f, openProgress);
        transform.localPosition = closedPosition + Vector3.down * (sinkDepth * eased);
        if (openProgress >= 1f)
        {
            enabled = false;
        }
    }
}
