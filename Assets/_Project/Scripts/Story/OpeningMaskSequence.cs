// =============================================================================
// OpeningMaskSequence.cs
// 역할: 첫 판을 시작할 때 글 없이 보여 주는 짧은 장면 (약 5초). 1인칭으로 두 손에 든 금 간 가면을 들여다보다가,
//       뒤집어 얼굴에 쓴다. 가면이 다가오면 두 눈구멍으로만 세상이 보이고, 다 쓰면 화면 오른쪽 위에
//       가면과 같은 자리의 금이 잠깐 비쳤다 사라진다. "가면이 나를 지킨다, 그런데 금이 갔다"를 말없이 전한다.
// 붙이는 곳: 1인칭 손(FirstPersonHands) 오브젝트 아래 "OpeningMask" 오브젝트 (이야기 소품 만들기 도구가 만든다).
//           손 묶음 아래라서 개발용 3인칭 보기(F1)에서 손과 같이 숨는다.
//
// 한 번 본 뒤로는 나오지 않는다 (진행 저장 openingSeen). 이미 탈출해 본 사람의 옛 저장도 본 것으로 친다.
// 멀티: 각자 자기 화면에서만 돈다. 그동안 몸만 제자리에 서고(약 4초), 판 진행(모이기·출발)은 그대로 흐른다.
// 성능: 장면이 도는 동안만 Update가 돌고, 끝나면 모양을 끈다. 매 프레임 새 메모리를 만들지 않는다.
// 눈 피로: 번쩍임 없음. 어둠·금 자국은 천천히 나타나고 사라진다.
// =============================================================================
using UnityEngine;

public class OpeningMaskSequence : MonoBehaviour
{
    [Header("연결 (만들기 도구가 채움)")]
    [SerializeField, Tooltip("손에 든 가면 (카메라 기준으로 움직인다)")]
    private Transform mask;
    [SerializeField, Tooltip("가면 왼쪽을 잡은 손")]
    private Transform leftHand;
    [SerializeField, Tooltip("가면 오른쪽을 잡은 손")]
    private Transform rightHand;
    [SerializeField, Tooltip("화면 전체를 덮는 검은 막 (처음과 가면을 다 쓴 순간)")]
    private CanvasGroup blackOverlay;
    [SerializeField, Tooltip("화면 오른쪽 위의 금 자국 그림")]
    private CanvasGroup crackOverlay;
    [SerializeField, Tooltip("장면 동안 제자리에 세울 내 몸")]
    private PlayerMovement movement;

    [Header("시간 (초)")]
    [SerializeField, Tooltip("검은 화면에서 손에 든 가면이 보이기까지")]
    private float fadeInSeconds = 0.8f;
    [SerializeField, Tooltip("가면 앞면(두 눈)을 들여다보는 시간")]
    private float lookSeconds = 1.4f;
    [SerializeField, Tooltip("가면을 뒤집어 들어 올리는 시간")]
    private float turnSeconds = 0.7f;
    [SerializeField, Tooltip("가면을 얼굴로 가져오는 시간")]
    private float bringSeconds = 0.8f;
    [SerializeField, Tooltip("두 눈구멍으로 보는 시간")]
    private float throughEyesSeconds = 0.6f;
    [SerializeField, Tooltip("가면을 다 쓴 뒤 금 자국이 사라지는 시간")]
    private float crackFadeSeconds = 1.6f;

    [Header("개발용")]
    [SerializeField, Tooltip("켜면 이미 봤어도 매번 장면을 보여 준다 (장면을 고칠 때)")]
    private bool alwaysPlay;

    // 카메라 기준 자리 (x 오른쪽, y 위, z 앞, 미터). 카메라 가까운 면(nearClip)은 0.05m라 0.1m까지 다가와도 잘리지 않는다
    private static readonly Vector3 HoldPosition = new Vector3(0f, -0.17f, 0.42f);
    private static readonly Vector3 RaisedPosition = new Vector3(0f, -0.05f, 0.3f);
    private static readonly Vector3 FacePosition = new Vector3(0.005f, 0.012f, 0.1f);
    private const float MaskHalfWidth = 0.19f;

    private float startTime;
    private float fadeOutStart; // 다 쓴 뒤 검은 막을 걷기 시작한 시각
    private bool finished;

    private float LookEnd => fadeInSeconds + lookSeconds;
    private float TurnEnd => LookEnd + turnSeconds;
    private float BringEnd => TurnEnd + bringSeconds;
    private float EyesEnd => BringEnd + throughEyesSeconds;

    private void Start()
    {
        bool seen = ExpeditionProgressStore.Current.openingSeen;
        if (seen && !(alwaysPlay && DevTools.Enabled))
        {
            HideAll();
            enabled = false;
            return;
        }
        startTime = Time.time;
        fadeOutStart = -1f;
        if (movement != null)
        {
            movement.SetActionLocked(true);
        }
        SetAlpha(blackOverlay, 1f);
        SetAlpha(crackOverlay, 0f);
        mask.gameObject.SetActive(true);
        leftHand.gameObject.SetActive(true);
        rightHand.gameObject.SetActive(true);
        PlaceMask(HoldPosition, Quaternion.Euler(-8f, 180f, 0f), 0f);
    }

    private void Update()
    {
        float t = Time.time - startTime;

        if (t < LookEnd)
        {
            // 1) 검은 화면이 걷히며, 두 손에 든 가면이 나를 마주 본다 (앞면의 짝짝이 눈). 숨 쉬듯 아주 조금 흔들린다
            SetAlpha(blackOverlay, 1f - Smooth(t / fadeInSeconds));
            float breathe = Mathf.Sin(t * 2.2f) * 0.006f;
            PlaceMask(HoldPosition + new Vector3(0f, breathe, 0f), Quaternion.Euler(-8f, 180f, Mathf.Sin(t * 1.3f) * 2f), 0f);
        }
        else if (t < TurnEnd)
        {
            // 2) 가면을 뒤집어(안쪽이 나를 향하게) 조금 들어 올린다
            float s = Smooth((t - LookEnd) / turnSeconds);
            PlaceMask(Vector3.Lerp(HoldPosition, RaisedPosition, s), Quaternion.Euler(Mathf.Lerp(-8f, 0f, s), Mathf.Lerp(180f, 0f, s), 0f), s * 0.4f);
        }
        else if (t < BringEnd)
        {
            // 3) 얼굴로 가져온다. 다가올수록 손이 화면 양옆 밖으로 벌어진다 (가면 가장자리를 잡고 있어서)
            float s = Smooth((t - TurnEnd) / bringSeconds);
            PlaceMask(Vector3.Lerp(RaisedPosition, FacePosition, s), Quaternion.identity, 0.4f + s * 0.6f);
        }
        else if (t < EyesEnd)
        {
            // 4) 두 눈구멍으로만 세상이 보인다. 끝 무렵 눈을 감듯 어두워진다
            PlaceMask(FacePosition, Quaternion.identity, 1f);
            float s = (t - BringEnd) / throughEyesSeconds;
            SetAlpha(blackOverlay, Smooth(Mathf.InverseLerp(0.55f, 1f, s)));
        }
        else
        {
            // 5) 다 썼다: 가면과 손을 치우고, 검은 막을 걷으며 오른쪽 위 금 자국을 잠깐 비춘다
            if (fadeOutStart < 0f)
            {
                fadeOutStart = Time.time;
                mask.gameObject.SetActive(false);
                leftHand.gameObject.SetActive(false);
                rightHand.gameObject.SetActive(false);
                Finish(); // 몸은 여기서 풀어 준다 (금 자국이 사라지는 동안에도 걸을 수 있게)
            }
            float s = (Time.time - fadeOutStart) / crackFadeSeconds;
            SetAlpha(blackOverlay, 1f - Smooth(s * 2.5f));
            SetAlpha(crackOverlay, 0.6f * (s < 0.25f ? Smooth(s / 0.25f) : 1f - Smooth((s - 0.25f) / 0.75f)));
            if (s >= 1f)
            {
                HideAll();
                enabled = false;
            }
        }
    }

    // 가면과 두 손을 놓는다. spread 0~1: 손이 가면 가장자리에서 얼마나 바깥으로 벌어지는지 (얼굴에 가까울수록 커진다)
    private void PlaceMask(Vector3 position, Quaternion rotation, float spread)
    {
        mask.localPosition = position;
        mask.localRotation = rotation;
        float handX = MaskHalfWidth + 0.035f + spread * 0.05f;
        for (int side = -1; side <= 1; side += 2)
        {
            Transform hand = side < 0 ? leftHand : rightHand;
            // 손바닥이 가면 옆면을 감싼다: 손끝(+z)은 앞·위로, 손등은 바깥을 보게 굴린다
            hand.localPosition = position + new Vector3(side * handX, -0.035f, -0.02f);
            // 손바닥(손 기준 -y)이 가면 쪽(-side x)을 보려면 z축으로 -side x 72도 굴린다
            hand.localRotation = Quaternion.Euler(-25f, -side * 12f, -side * 72f);
        }
    }

    private void Finish()
    {
        if (finished)
        {
            return;
        }
        finished = true;
        if (movement != null)
        {
            movement.SetActionLocked(false);
        }
        ExpeditionProgressSave progress = ExpeditionProgressStore.Current;
        if (!progress.openingSeen)
        {
            progress.openingSeen = true;
            ExpeditionProgressStore.Save();
        }
    }

    private void HideAll()
    {
        if (mask != null) mask.gameObject.SetActive(false);
        if (leftHand != null) leftHand.gameObject.SetActive(false);
        if (rightHand != null) rightHand.gameObject.SetActive(false);
        SetAlpha(blackOverlay, 0f);
        SetAlpha(crackOverlay, 0f);
    }

    private void OnDisable()
    {
        // 장면 도중 씬이 바뀌거나 꺼지면 몸이 묶인 채 남지 않게 푼다
        if (!finished && movement != null)
        {
            movement.SetActionLocked(false);
        }
    }

    private static void SetAlpha(CanvasGroup group, float alpha)
    {
        if (group == null)
        {
            return;
        }
        group.alpha = alpha;
        bool visible = alpha > 0.001f;
        if (group.gameObject.activeSelf != visible)
        {
            group.gameObject.SetActive(visible);
        }
    }

    // 0~1을 부드럽게 (처음과 끝이 느리다)
    private static float Smooth(float x)
    {
        x = Mathf.Clamp01(x);
        return x * x * (3f - 2f * x);
    }
}
