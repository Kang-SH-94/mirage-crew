// =============================================================================
// SignalDisplay.cs
// 역할: 신호탄과 위조 표식이 세워지면 모든 플레이어 화면에 그 모양을 보여 주고, 시간이 지나면 걷는다.
//       누가 세웠는지는 알 수 없다 (심리전: 믿을지 의심할지는 보는 사람 몫).
// 붙이는 곳: 씬의 "Signals" 오브젝트 (보상 시스템 만들기 도구가 만든다). 견본 모양 두 개(flareTemplate, markerTemplate)를 꺼 둔 채 연결한다.
//
// 성능 (CLAUDE.md 1번): 견본을 미리 몇 개 복제해 두고 돌려 쓴다 (풀). 신호가 떠 있는 동안에만 Update가 돈다.
//   모양은 그림자를 만들지 않고, 빛은 깜빡이지 않는다 (눈 피로 방지, CLAUDE.md 11번).
// =============================================================================
using UnityEngine;

public class SignalDisplay : MonoBehaviour
{
    [Header("연결 (만들기 도구가 채움)")]
    [SerializeField, Tooltip("신호 소식을 받을 보상 서버 역할")]
    private RewardAuthority rewards;

    [SerializeField, Tooltip("신호탄 견본 (꺼 둔 채로 둔다. 복제해서 쓴다)")]
    private GameObject flareTemplate;

    [SerializeField, Tooltip("위조 표식 견본 (꺼 둔 채로 둔다. 복제해서 쓴다)")]
    private GameObject markerTemplate;

    [Header("시간")]
    [SerializeField, Min(1f), Tooltip("신호탄 기둥이 서 있는 시간 (초)")]
    private float flareSeconds = 25f;

    [SerializeField, Min(1f), Tooltip("위조 표식이 서 있는 시간 (초). 길을 안내하는 표식이라 오래 둔다")]
    private float markerSeconds = 150f;

    [SerializeField, Min(1), Tooltip("동시에 세워 둘 수 있는 신호탄 개수. 넘으면 가장 오래된 것부터 걷는다")]
    private int flarePoolSize = 6;

    [SerializeField, Min(1), Tooltip("동시에 세워 둘 수 있는 위조 표식 개수. 넘으면 가장 오래된 것부터 걷는다")]
    private int markerPoolSize = 10;

    private GameObject[] flares;
    private float[] flareEndTimes;
    private GameObject[] markers;
    private float[] markerEndTimes;
    private int flareNext;
    private int markerNext;
    private int activeCount;

    private void Awake()
    {
        flares = CreatePool(flareTemplate, flarePoolSize, out flareEndTimes);
        markers = CreatePool(markerTemplate, markerPoolSize, out markerEndTimes);
    }

    // 견본을 꺼 둔 채로 복제해서 칸마다 하나씩 쥔다
    private GameObject[] CreatePool(GameObject template, int size, out float[] endTimes)
    {
        GameObject[] pool = new GameObject[size];
        endTimes = new float[size];
        for (int i = 0; i < size; i++)
        {
            pool[i] = Instantiate(template, transform);
            pool[i].SetActive(false);
        }
        template.SetActive(false);
        return pool;
    }

    private void Start()
    {
        // Update는 필요할 때만 돈다. 꺼 두는 일은 Awake가 아니라 여기서 한다:
        // Awake에서 끄면 Unity가 Start를 켜질 때까지 부르지 않아, 아래 알림 등록·번호 등록이 영영 안 됐다 (2026-12-13 테스트: 획득 카드·상자 금액 안 뜸).
        enabled = false;
        if (rewards != null)
        {
            rewards.SignalRaised += OnSignalRaised;
        }
    }

    private void OnDestroy()
    {
        if (rewards != null)
        {
            rewards.SignalRaised -= OnSignalRaised;
        }
    }

    private void OnSignalRaised(SignalKind kind, Vector3 position, float yaw)
    {
        bool isFlare = kind == SignalKind.Flare;
        GameObject[] pool = isFlare ? flares : markers;
        float[] endTimes = isFlare ? flareEndTimes : markerEndTimes;
        int index = isFlare ? flareNext : markerNext;
        flareNext = isFlare ? (flareNext + 1) % pool.Length : flareNext;
        markerNext = isFlare ? markerNext : (markerNext + 1) % pool.Length;

        GameObject target = pool[index];
        target.transform.SetPositionAndRotation(position, Quaternion.Euler(0f, yaw, 0f)); // 방향은 위쪽(Y) 축만 쓴다
        target.SetActive(true);
        endTimes[index] = Time.time + (isFlare ? flareSeconds : markerSeconds);
        AudioDirector.PlaySfx(isFlare ? SfxNames.PassageWhoosh : SfxNames.PlateClick, position, 0.7f);
        enabled = true;
    }

    private void Update()
    {
        activeCount = 0;
        activeCount += Retire(flares, flareEndTimes);
        activeCount += Retire(markers, markerEndTimes);
        if (activeCount == 0)
        {
            enabled = false;
        }
    }

    // 시간이 다 된 것은 걷고, 아직 서 있는 개수를 돌려준다
    private static int Retire(GameObject[] pool, float[] endTimes)
    {
        int stillUp = 0;
        for (int i = 0; i < pool.Length; i++)
        {
            if (!pool[i].activeSelf)
            {
                continue;
            }
            if (Time.time >= endTimes[i])
            {
                pool[i].SetActive(false);
            }
            else
            {
                stillUp++;
            }
        }
        return stillUp;
    }
}
