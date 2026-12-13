// =============================================================================
// BreakableFence.cs
// 역할: 낡아서 썩은 나무 울타리. E를 길게 눌러(약 2초) 발로 차고 비틀어 부순다.
//       부서지면 나무 조각이 울타리에서 튀어나와 앞 땅에 떨어지고, 누구든 E로 줍는다 (캠프 모닥불 땔감).
//       조각이 튀어나오는 이유 (2026-12-13 테스트 지적): 바닥에 미리 놓인 조각은 흩어진 잔해와 섞여
//       "무엇을 주울 수 있나"가 안 보였다. 날아가 떨어지는 움직임이 눈을 끌어 줍는 물건을 알려 준다 (글 안내 없이).
// 붙이는 곳: 울타리 가운데의 오브젝트 (맵 빌더가 만든다).
//
// 부서졌는지와 나무 조각 개수는 FenceDirector(혼자 하기·방장 PC)가 정한다. 이 PC는 "다 부쉈어요"만 알린다.
// =============================================================================
using UnityEngine;

public class BreakableFence : FenceGimmick
{
    [SerializeField, Tooltip("부수는 데 걸리는 초 (E를 누르고 있는 시간)")]
    private float breakSeconds = 2f;

    [SerializeField, Tooltip("부수는 동안 울타리가 흔들리는 세기 (도). 0이면 흔들리지 않는다")]
    private float shakeAngle = 3f;

    [SerializeField, Tooltip("흔들리는 판 (닫힌 모양의 울타리 판)")]
    private Transform shakingPanel;

    [SerializeField, Tooltip("나무 조각이 튀어나와 땅에 닿기까지 걸리는 초")]
    private float popSeconds = 0.6f;

    [SerializeField, Tooltip("튀어나오는 나무 조각이 그리는 포물선 꼭대기 높이 (미터, 출발점 위)")]
    private float popHeight = 0.7f;

    [SerializeField, Tooltip("날아가는 동안 나무 조각이 도는 바퀴 수")]
    private float popTurns = 1.25f;

    private Quaternion panelRestRotation;

    // 튀어나오기: 조각들과 그 놓일 자리(맵 빌더가 정한 땅 위 자리)를 처음에 한 번 저장한다
    private WoodPiecePickup[] pieces;
    private Vector3[] pieceRestPositions;   // 부모 기준 자리
    private Quaternion[] pieceRestRotations;
    private Vector3[] pieceStartPositions;  // 부모 기준 출발 자리 (부서지는 판 가운데)
    private bool popping;
    private float popTime;

    public override bool GivesWood => true;

    private void Start()
    {
        if (shakingPanel != null)
        {
            panelRestRotation = shakingPanel.localRotation;
        }
        CachePieces();
    }

    // 나무 조각은 손잡이(이 오브젝트)가 아니라 울타리 뿌리의 Open 묶음 아래에 있어서 뿌리에서 찾는다.
    // 시작할 때 한 번만 돈다 (매 프레임 아님).
    private void CachePieces()
    {
        Transform root = transform.parent != null ? transform.parent : transform;
        pieces = root.GetComponentsInChildren<WoodPiecePickup>(true);
        pieceRestPositions = new Vector3[pieces.Length];
        pieceRestRotations = new Quaternion[pieces.Length];
        pieceStartPositions = new Vector3[pieces.Length];
        for (int i = 0; i < pieces.Length; i++)
        {
            Transform piece = pieces[i].transform;
            pieceRestPositions[i] = piece.localPosition;
            pieceRestRotations[i] = piece.localRotation;
            // 출발: 부서지는 판(손잡이 자리) 가운데, 조각끼리 겹치지 않게 놓일 자리 쪽으로 조금 벌린다
            Vector3 handleLocal = piece.parent != null ? piece.parent.InverseTransformPoint(transform.position) : transform.position;
            Vector3 toward = pieceRestPositions[i] - handleLocal;
            toward.y = 0f;
            pieceStartPositions[i] = handleLocal + Vector3.ClampMagnitude(toward, 0.25f);
        }
    }

    protected override void OnOpened()
    {
        if (pieces == null || pieces.Length == 0)
        {
            return;
        }
        popping = true;
        popTime = 0f;
        UpdatePop(0f);
    }

    // 포물선으로 날아가며 돌다가 놓일 자리에 눕는다. 땅에 닿으면 짧은 소리.
    private void UpdatePop(float deltaTime)
    {
        popTime += deltaTime;
        float t = popSeconds > 0.01f ? Mathf.Clamp01(popTime / popSeconds) : 1f;
        for (int i = 0; i < pieces.Length; i++)
        {
            if (pieces[i] == null || !pieces[i].gameObject.activeSelf)
            {
                continue; // 벌써 주워 갔다
            }
            Transform piece = pieces[i].transform;
            Vector3 position = Vector3.Lerp(pieceStartPositions[i], pieceRestPositions[i], t);
            // 4t(1-t): 처음과 끝은 0, 가운데서 1. 출발점이 땅보다 높으니 끝으로 갈수록 내려앉는다
            position.y += popHeight * 4f * t * (1f - t);
            piece.localPosition = position;
            // 조각마다 도는 축을 조금 다르게 해서 똑같이 돌지 않게 한다. 끝(t=1)에서 회전 0 = 놓일 자세
            float spin = (1f - t) * popTurns * 360f;
            Vector3 axis = (i % 2 == 0) ? new Vector3(1f, 0.3f, 0.2f) : new Vector3(0.2f, 0.4f, -1f);
            piece.localRotation = Quaternion.AngleAxis(spin, axis.normalized) * pieceRestRotations[i];
        }
        if (t >= 1f)
        {
            popping = false;
            AudioDirector.PlaySfx(SfxNames.LandDirt, transform.position, 0.5f);
        }
    }

    // 누르는 동안: 팔을 벌려 균형을 잡고 발로 걷어찬다
    protected override ActionPoseKind HoldPose => ActionPoseKind.KickBreak;

    public override string GetPromptKey(PlayerInteractor who)
    {
        return "interact.breakFence";
    }

    public override bool CanInteract(PlayerInteractor who)
    {
        return !IsOpen && who.CarriedRelic == null;
    }

    public override float Progress01 => Actor != null ? Mathf.Clamp01(HoldTime / breakSeconds) : -1f;

    public override void BeginInteraction(PlayerInteractor who)
    {
        BeginHold(who);
    }

    private void Update()
    {
        if (popping)
        {
            UpdatePop(Time.deltaTime);
        }
        if (!TickHold(Time.deltaTime))
        {
            RestPanel();
            EndHold();
            return;
        }
        // 차고 비트는 느낌: 진행할수록 조금씩 더 크게 흔들린다 (사인 곡선, 깜빡임 없는 부드러운 움직임)
        if (shakingPanel != null && shakeAngle > 0f)
        {
            float angle = Mathf.Sin(HoldTime * 18f) * shakeAngle * Mathf.Clamp01(HoldTime / breakSeconds);
            shakingPanel.localRotation = panelRestRotation * Quaternion.Euler(angle, 0f, 0f);
        }
        if (HoldTime >= breakSeconds)
        {
            RestPanel();
            EndHold();
            Director.RequestOpen(FenceId);
        }
    }

    protected override void OnHoldCancelled()
    {
        RestPanel();
    }

    // 판을 처음부터 다시 할 때: 주워 간 나무 조각을 놓일 자리에 다시 둔다 (부서진 모양 안에 들어 있어 울타리가 다시 부서지면 튀어나온다).
    // 예전에는 손잡이 아래에서 찾아서 조각을 못 찾았다 (조각은 울타리 뿌리의 Open 묶음 아래에 있다).
    protected override void OnReset()
    {
        popping = false;
        if (pieces == null)
        {
            CachePieces();
        }
        for (int i = 0; i < pieces.Length; i++)
        {
            pieces[i].gameObject.SetActive(true);
            pieces[i].transform.localPosition = pieceRestPositions[i];
            pieces[i].transform.localRotation = pieceRestRotations[i];
        }
    }

    private void RestPanel()
    {
        if (shakingPanel != null)
        {
            shakingPanel.localRotation = panelRestRotation;
        }
    }
}
