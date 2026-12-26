// =============================================================================
// MirageHeatFront.cs
// 역할: 긴박감 장치 "신기루 열기" (시제품). 지역에 들어온 뒤 조용한 시간이 지나면, 지역 입구 쪽에서
//       분홍빛 아지랑이(신기루 열기)가 피어올라 길을 따라 앞으로 밀려온다. 열기 속에 있으면 조금씩 체력이 깎이고
//       화면이 따뜻한 빛으로 흐려진다. 늑장 부리면 뒤에서 열기가 따라잡으니 서둘러야 한다 (PEAK의 안개와 같은 역할).
// 붙이는 곳: 맵의 "MirageHeat" 오브젝트 (MirageHeatBuilder가 만든다). 지역 길 하나에 하나.
//
// 왜 이 게임에 맞나 (CLAUDE.md 0번 "심리전과 속이기"):
//   - 시간이 없으니 "확인하고 갈까, 믿고 갈까"를 더 급하게 골라야 한다. 확인할 여유가 줄수록 거짓말이 잘 먹힌다.
//   - "이 길이 지름길이야"라는 말에 속아 돌아가면 열기에 따라잡힌다. 누가 일부러 그랬는지 의심하게 된다.
//   - 다음 단계(기획서): 열기 속 사람은 환각에 걸린 것으로 쳐서, 뒤처진 사람의 말은 믿기 어렵게 만든다.
//
// 켜고 끄기: Inspector의 urgencyEnabled. 끄면 아무 일도 하지 않는다 (시제품이라 끄고 비교해 볼 수 있게).
// 멀티: 열기 위치는 "지역에 들어온 시각"만으로 정해져서 각 PC가 같은 결과를 계산한다. 피해도 내 PC가 내 체력에만 준다
//   (함정과 같은 방식). 숨겨야 할 정보가 아니므로 서버만 아는 값이 아니다.
//   한계: 판 중간에 들어온 참가자는 들어온 순간부터 시계를 센다 (열기가 조금 늦게 보인다). 정식판에서 방장 시각을 받는다.
//
// 성능: 판정은 0.25초마다 한 번 (내 위치 하나를 길 위로 내리기). 화면 흐림 글자색은 값이 바뀌는 동안만 고친다.
//   새 메모리를 만들지 않는다 (CLAUDE.md 1번).
// =============================================================================
using UnityEngine;
using UnityEngine.UI;

public class MirageHeatFront : MonoBehaviour
{
    [Header("켜고 끄기 (시제품)")]
    [SerializeField, Tooltip("끄면 열기가 생기지 않는다. 2026-12 사용자 판단: 맵 제약이 크고 추리·심리전 시간이 모자라 기본은 꺼 둔다 (새 긴박감 방식을 고르는 중)")]
    private bool urgencyEnabled = false;

    [Header("시간")]
    [SerializeField, Min(0f), Tooltip("지역에 들어온 뒤 열기가 피어오르기 전까지의 조용한 시간 (초). 420 = 7분")]
    private float calmSeconds = 420f;

    [SerializeField, Min(1f), Tooltip("열기가 피어오른 뒤 길 끝(출구)까지 덮는 데 걸리는 시간 (초). 540 = 9분. 짧을수록 급하다")]
    private float sweepSeconds = 540f;

    [SerializeField, Min(0f), Tooltip("열기가 피어오르기 몇 초 전에 \"뒤에서 열기가 피어오른다\" 안내를 띄울지")]
    private float warningLeadSeconds = 60f;

    [Header("열기 속 피해")]
    [SerializeField, Min(0), Tooltip("열기 속에서 한 번에 깎이는 체력 (체력 100 기준)")]
    private int damagePerTick = 4;

    [SerializeField, Min(0.5f), Tooltip("몇 초마다 체력이 깎이는지. 4 ÷ 2.5초면 약 1분 만에 쓰러진다")]
    private float damageIntervalSeconds = 2.5f;

    [SerializeField, Min(0f), Tooltip("앞머리에서 이만큼(m) 더 뒤에 있어야 '안'으로 친다. 경계에서 들락날락할 때 피해가 깜빡이지 않게")]
    private float insideMargin = 3f;

    [Header("화면")]
    [SerializeField, Range(0f, 0.5f), Tooltip("열기 속에서 화면을 덮는 빛의 진하기. 눈이 피로하지 않게 낮게 (CLAUDE.md 11번)")]
    private float overlayMaxAlpha = 0.22f;

    [SerializeField, Min(0.1f), Tooltip("화면 흐림이 켜지고 꺼지는 데 걸리는 초. 천천히 바뀌어야 번쩍이지 않는다")]
    private float overlayFadeSeconds = 1.5f;

    [SerializeField, Min(1f), Tooltip("안내 글자가 떠 있는 초")]
    private float noticeSeconds = 5f;

    [Header("길 (맵 빌더가 채운다)")]
    [SerializeField, Tooltip("지역 입구에서 출구까지 길의 점들. 열기는 이 길을 따라 밀려온다. y는 '길 높이 쓰기'를 켰을 때만 쓴다")]
    private Vector3[] routePoints;

    [SerializeField, Tooltip("켜면 아지랑이 벽 높이를 길 점의 y로 정한다 (동굴·던전처럼 천장이 있는 곳). 끄면 위에서 광선으로 땅을 잰다 (야외)")]
    private bool useRouteHeights;

    [Header("연결 (맵 빌더가 채운다)")]
    [SerializeField, Tooltip("이 PC의 플레이어 위치")]
    private Transform localPlayer;

    [SerializeField, Tooltip("이 PC의 플레이어 체력 (열기 속 피해)")]
    private PlayerHealth localHealth;

    [SerializeField, Tooltip("판 진행. 있으면 새 지역으로 출발할 때 시계를 다시 세고, 캠프에 모여 있는 동안(초 세기)과 탈출 뒤에는 피해를 멈춘다. 없으면 씬이 시작될 때부터 센다")]
    private RunDirector director;

    [SerializeField, Tooltip("앞머리에 서는 아지랑이 벽 (입자). 길을 가로지르게 돌린다")]
    private ParticleSystem frontWall;

    [SerializeField, Tooltip("열기 속에서 화면을 덮는 따뜻한 빛 (HUD 전체 화면 그림)")]
    private Image screenOverlay;

    [SerializeField, Tooltip("안내 글자 (HUD)")]
    private Text noticeText;

    [SerializeField, Tooltip("몇 초마다 위치를 판정할지")]
    private float checkInterval = 0.25f;

    // 길 점을 x, z 배열로 한 번만 바꿔 둔다 (HazeFrontMath는 Unity 없이 돌도록 float 배열을 받는다)
    private float[] routeXs;
    private float[] routeZs;
    private float[] routeYs;
    private float routeLength;

    private float regionStartTime;
    private int lastTargetWaypoint = -1;
    private float nextCheckTime;
    private float nextDamageTime;
    private float hideNoticeTime = -1f;
    private bool warned;
    private bool started;
    private bool isInside;
    private float overlayAlpha;
    private Color overlayColor;
    private float lastFrontDistance = float.MinValue;

    /// <summary>지금 이 PC의 내가 열기 속에 있는지. (다음 단계: 환각·말의 신뢰와 잇는다)</summary>
    public bool IsLocalPlayerInside => isInside;

    private void Awake()
    {
        int count = routePoints != null ? routePoints.Length : 0;
        routeXs = new float[count];
        routeZs = new float[count];
        routeYs = new float[count];
        for (int i = 0; i < count; i++)
        {
            routeXs[i] = routePoints[i].x;
            routeZs[i] = routePoints[i].z;
            routeYs[i] = routePoints[i].y;
        }
        routeLength = HazeFrontMath.RouteLength(routeXs, routeZs);

        if (screenOverlay != null)
        {
            overlayColor = screenOverlay.color;
            overlayColor.a = 0f;
            screenOverlay.color = overlayColor;
            screenOverlay.enabled = false;
            screenOverlay.raycastTarget = false; // 클릭을 막지 않게
        }
        if (noticeText != null)
        {
            noticeText.enabled = false;
        }
        SetWallVisible(false);
    }

    private void OnEnable()
    {
        if (director != null)
        {
            director.StateChanged += HandleRunStateChanged;
        }
    }

    private void OnDisable()
    {
        if (director != null)
        {
            director.StateChanged -= HandleRunStateChanged;
        }
    }

    private void Start()
    {
        ResetClock();
        if (director != null)
        {
            lastTargetWaypoint = director.TargetWaypoint;
        }
    }

    // 새 지역으로 출발하면(목표 캠프 번호가 바뀌면) 시계를 처음부터 센다.
    private void HandleRunStateChanged()
    {
        if (director.TargetWaypoint != lastTargetWaypoint)
        {
            lastTargetWaypoint = director.TargetWaypoint;
            ResetClock();
        }
    }

    private void ResetClock()
    {
        regionStartTime = Time.time;
        warned = false;
        started = false;
        isInside = false;
        lastFrontDistance = float.MinValue;
        SetWallVisible(false);
    }

    private void Update()
    {
        if (!urgencyEnabled || routeLength <= 0f || localPlayer == null)
        {
            FadeOverlay(false);
            return;
        }

        // 화면 흐림은 매 프레임 부드럽게 (값이 다 바뀌면 바로 빠져나간다)
        FadeOverlay(isInside);
        UpdateNotice();

        if (Time.time < nextCheckTime)
        {
            return;
        }
        nextCheckTime = Time.time + checkInterval;

        float secondsInRegion = Time.time - regionStartTime;
        float front = HazeFrontMath.FrontDistance(secondsInRegion, calmSeconds, sweepSeconds, routeLength);

        // 안내: 피어오르기 직전 한 번, 피어오를 때 한 번
        if (!warned && secondsInRegion >= calmSeconds - warningLeadSeconds)
        {
            warned = true;
            ShowNotice("urgency.heat.warning");
        }
        if (!started && front != HazeFrontMath.NotStarted)
        {
            started = true;
            SetWallVisible(true);
            ShowNotice("urgency.heat.started");
        }
        if (!started)
        {
            return;
        }

        MoveWall(front);

        // 캠프에 모여 출발을 기다리는 중이거나 판이 끝났으면 쉬게 한다 (캠프는 안전한 곳)
        bool paused = director != null && (director.Phase == RunPhase.Gathering || director.Phase == RunPhase.Finished);
        bool canBeHurt = !paused && localHealth != null && !localHealth.IsDead;
        Vector3 position = localPlayer.position;
        float progress = HazeFrontMath.ProjectOnRoute(routeXs, routeZs, position.x, position.z);
        bool insideNow = canBeHurt && HazeFrontMath.IsInside(progress + insideMargin, front);

        if (insideNow && !isInside)
        {
            ShowNotice("urgency.heat.inside");
            nextDamageTime = Time.time + damageIntervalSeconds; // 들어온 순간이 아니라 조금 뒤부터 (도망칠 틈)
        }
        isInside = insideNow;

        if (isInside && Time.time >= nextDamageTime)
        {
            nextDamageTime = Time.time + damageIntervalSeconds;
            // 맞은 곳 = 앞머리 쪽이 아니라 내 발밑 (몸이 크게 젖혀지지 않게 작게 따끔한 방식)
            localHealth.TakeDamage(damagePerTick, position, HitStyle.Sting);
        }
    }

    // 아지랑이 벽을 앞머리 자리로 옮기고 길을 가로지르게 돌린다. 앞머리가 1m 넘게 움직였을 때만.
    private void MoveWall(float front)
    {
        if (frontWall == null || Mathf.Abs(front - lastFrontDistance) < 1f)
        {
            return;
        }
        lastFrontDistance = front;
        HazeFrontMath.PointAt(routeXs, routeZs, front, out float x, out float z, out float dirX, out float dirZ);
        Transform wall = frontWall.transform;
        // 실내는 위에서 광선을 쏘면 굴 천장 위(바깥 지붕)에 맞는다 → 길 점 높이를 쓴다
        float y = useRouteHeights ? RouteHeightAt(front) : SampleGroundHeight(x, z, wall.position.y);
        wall.position = new Vector3(x, y, z);
        // 벽의 앞(forward)이 길이 가는 방향을 보게 하면, 넓은 면이 길을 가로지른다
        wall.rotation = Quaternion.LookRotation(new Vector3(dirX, 0f, dirZ), Vector3.up);
    }

    // 길 시작에서 distance(m) 간 자리의 길 높이. 이웃한 두 길 점 사이를 곧게 잇는다.
    // 벽이 1m 넘게 움직일 때만 불리고 새 메모리를 쓰지 않는다.
    private float RouteHeightAt(float distance)
    {
        int count = routeYs.Length;
        if (count == 0)
        {
            return 0f;
        }
        float walked = 0f;
        for (int i = 1; i < count; i++)
        {
            float dx = routeXs[i] - routeXs[i - 1];
            float dz = routeZs[i] - routeZs[i - 1];
            float segment = Mathf.Sqrt(dx * dx + dz * dz);
            if (walked + segment >= distance && segment > 0f)
            {
                return Mathf.Lerp(routeYs[i - 1], routeYs[i], (distance - walked) / segment);
            }
            walked += segment;
        }
        return distance <= 0f ? routeYs[0] : routeYs[count - 1];
    }

    // 땅 높이를 위에서 광선으로 잰다. 못 찾으면 예전 높이를 그대로 쓴다. (앞머리가 1m 움직일 때만 불린다)
    private static float SampleGroundHeight(float x, float z, float fallback)
    {
        if (Physics.Raycast(new Vector3(x, 400f, z), Vector3.down, out RaycastHit hit, 800f, ~0, QueryTriggerInteraction.Ignore))
        {
            return hit.point.y;
        }
        return fallback;
    }

    private void SetWallVisible(bool visible)
    {
        if (frontWall == null)
        {
            return;
        }
        if (visible)
        {
            frontWall.gameObject.SetActive(true);
            frontWall.Play();
        }
        else
        {
            frontWall.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            frontWall.gameObject.SetActive(false);
        }
    }

    private void FadeOverlay(bool show)
    {
        if (screenOverlay == null)
        {
            return;
        }
        float target = show ? overlayMaxAlpha : 0f;
        if (Mathf.Approximately(overlayAlpha, target))
        {
            return;
        }
        overlayAlpha = Mathf.MoveTowards(overlayAlpha, target, overlayMaxAlpha / overlayFadeSeconds * Time.deltaTime);
        overlayColor.a = overlayAlpha;
        screenOverlay.color = overlayColor;
        screenOverlay.enabled = overlayAlpha > 0.001f;
    }

    private void ShowNotice(string key)
    {
        if (noticeText == null)
        {
            return;
        }
        noticeText.text = Localization.Get(key);
        noticeText.enabled = true;
        hideNoticeTime = Time.time + noticeSeconds;
    }

    private void UpdateNotice()
    {
        if (hideNoticeTime > 0f && Time.time >= hideNoticeTime)
        {
            hideNoticeTime = -1f;
            noticeText.enabled = false;
        }
    }
}
