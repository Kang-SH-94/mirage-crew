// =============================================================================
// TrapLanternTell.cs
// 역할: 함정 둘레의 "랜턴 단서". 평소에는 숨겨져 있다가, 랜턴을 든 사람이 가까이(몇 걸음) 다가가 불빛을 비추면
//       덮개 둘레에 작은 자갈이 둥글게 몰려 있는 것이 보인다. 어두운 곳에서도 쓸 수 있는 실력 단서이고,
//       랜턴을 들면 걸음이 느려지고 연료가 닳는 대가가 따른다.
//       (사용자 요청 2026-12-13: 저사양이라 작은 차이도 티가 많이 나니, 평소엔 안 보이고 가까이 비출 때만 미세하게 보이게)
// 붙이는 곳: 진짜 함정 오브젝트 루트 (TrapShapeBuilder.AddLanternTell이 단서 자갈과 함께 자동으로 붙인다).
//            가짜 함정(환각)에는 붙이지 않는다 → 단서가 보이면 진짜라는 뜻이 되어, 진짜와 가짜를 가르는 단서도 된다.
//
// 성능 (CLAUDE.md 1번): 함정마다 Update를 돌리지 않는다. 씬에 하나뿐인 감독(TrapLanternTellDirector)이 0.25초마다
//   랜턴과의 거리만 재서 켜고 끈다. 단서 자갈은 평소에 꺼져 있어(SetActive false) 그리지도 않는다.
// 눈 피로 규칙: 깜빡임·번쩍임 없음. 자갈은 주변 돌과 같은 재질이라 가까이서 자세히 볼 때만 눈에 띈다.
// =============================================================================
using System.Collections.Generic;
using UnityEngine;

public class TrapLanternTell : MonoBehaviour
{
    [SerializeField, Tooltip("랜턴을 비추면 켜지는 단서 자갈 묶음 (함정 겉모습 아래에 있다). 평소에는 꺼 둔다")]
    private GameObject tellGroup;

    [SerializeField, Tooltip("랜턴이 이 거리(미터) 안에 있어야 단서가 보인다. 불빛이 닿는 가까운 거리")]
    private float revealRange = 3.5f;

    public float RevealRange => revealRange;

    // 단서가 켜져 있는지. 같은 상태를 매번 다시 설정하지 않으려고 기억한다.
    private bool isShown;

    private void Awake()
    {
        if (tellGroup != null)
        {
            tellGroup.SetActive(false);
        }
        TrapLanternTellDirector.Register(this);
    }

    private void OnDestroy()
    {
        TrapLanternTellDirector.Unregister(this);
    }

    /// <summary>감독이 부른다: 랜턴 위치와 거리로 단서를 켜거나 끈다. lanternLit이 false면 늘 끈다.</summary>
    public void Refresh(bool lanternLit, Vector3 lanternPosition)
    {
        bool shouldShow = false;
        if (lanternLit && tellGroup != null)
        {
            // 위에서 본 거리만 잰다 (랜턴을 든 높이와 상관없이 공평하게)
            Vector3 offset = lanternPosition - transform.position;
            offset.y = 0f;
            shouldShow = offset.sqrMagnitude <= revealRange * revealRange;
        }
        if (shouldShow != isShown && tellGroup != null)
        {
            isShown = shouldShow;
            tellGroup.SetActive(shouldShow);
        }
    }
}

/// <summary>
/// 단서들을 한꺼번에 돌보는 감독. 따로 붙일 곳이 없다: 첫 단서가 깨어날 때 스스로 하나 만든다.
/// 내 랜턴(CrewLantern)이 켜져 있는지(손에 듦, 불이 안 꺼짐, 연료 있음)와 위치를 0.25초마다 읽어 단서에게 알린다.
/// </summary>
public class TrapLanternTellDirector : MonoBehaviour
{
    private const float CheckInterval = 0.25f;
    private const float FindLanternInterval = 2f; // 랜턴을 못 찾았을 때 다시 찾는 간격 (매번 찾지 않는다)

    private static TrapLanternTellDirector instance;
    private static readonly List<TrapLanternTell> Tells = new List<TrapLanternTell>();

    private CrewLantern lantern;
    private float nextCheckTime;
    private float nextFindTime;

    public static void Register(TrapLanternTell tell)
    {
        Tells.Add(tell);
        if (instance == null)
        {
            GameObject go = new GameObject("TrapLanternTellDirector");
            instance = go.AddComponent<TrapLanternTellDirector>();
        }
    }

    public static void Unregister(TrapLanternTell tell)
    {
        Tells.Remove(tell);
    }

    private void OnDestroy()
    {
        if (instance == this)
        {
            instance = null;
        }
    }

    private void Update()
    {
        if (Time.time < nextCheckTime)
        {
            return;
        }
        nextCheckTime = Time.time + CheckInterval;

        if (lantern == null)
        {
            if (Time.time < nextFindTime)
            {
                return;
            }
            nextFindTime = Time.time + FindLanternInterval;
            lantern = FindFirstObjectByType<CrewLantern>(); // 2초에 한 번만, 랜턴을 못 찾았을 때만
            if (lantern == null)
            {
                return;
            }
        }

        bool lit = lantern.IsPlayerOn && !lantern.IsSnuffed && lantern.FuelFactor > 0.05f;
        Vector3 position = lantern.transform.position;
        for (int i = 0; i < Tells.Count; i++)
        {
            Tells[i].Refresh(lit, position);
        }
    }
}
