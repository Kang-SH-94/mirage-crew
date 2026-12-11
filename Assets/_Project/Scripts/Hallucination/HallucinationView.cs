// =============================================================================
// HallucinationView.cs
// 역할: 환각의 "화면 쪽". 서버 역할(HallucinationAuthority)이 보낸 목록대로
//       진짜 함정 일부를 안 보이게 하고, 추가 물체(함정·보물 모양)를 풀에서 꺼내 그린다.
//       플레이어가 추가 물체를 만지면 서버에 번호만 알리고, 돌아온 결과대로 연출한다.
// 붙이는 곳: 씬의 LocalHallucinationView 오브젝트 (맵 빌더가 만든다). 이 컴퓨터의 플레이어 하나당 하나.
//
// 이 스크립트는 "누가 환각에 걸렸는지", "어떤 물체가 가짜인지"를 모른다. 받은 목록만 따른다. (CLAUDE.md 7번)
//
// 진짜 함정을 숨길 때는 그림(Renderer)만 끈다. 밟는 판정(Collider와 Trap)은 그대로 살아 있어서 밟으면 아프다.
// 추가 물체는 미리 만들어 둔 풀(pool)에서 꺼내 쓴다. 게임 중에 새로 만들거나 지우지 않는다. (CLAUDE.md 1번)
// =============================================================================
using UnityEngine;

public class HallucinationView : MonoBehaviour
{
    [Header("연결")]
    [SerializeField, Tooltip("서버 역할. 물체를 만지면 여기에 알린다")]
    private HallucinationAuthority authority;

    [SerializeField, Tooltip("가짜 물체 흔들림 담당")]
    private HallucinationWobble wobble;

    [Header("이 지역의 물체 (맵 빌더가 채운다)")]
    [SerializeField, Tooltip("진짜 함정 목록. 순서 번호가 id다. 서버 역할의 목록과 순서가 같아야 한다")]
    private Trap[] worldTraps;

    [SerializeField, Tooltip("함정 모양 추가 물체 풀. 한 지역에서 동시에 보일 수 있는 최대 개수만큼 둔다")]
    private PhantomObject[] trapPool;

    [SerializeField, Tooltip("보물 모양 추가 물체 풀")]
    private PhantomObject[] treasurePool;

    // 함정마다 그림(Renderer) 목록을 미리 찾아 둔다. 숨길 때마다 찾으면 느리다.
    // Renderer[][]: "목록의 목록". 함정 하나에 덮개와 나뭇가지 여러 개가 있어서 이렇게 담는다.
    private Renderer[][] trapRenderers;

    private void Awake()
    {
        trapRenderers = new Renderer[worldTraps.Length][];
        for (int i = 0; i < worldTraps.Length; i++)
        {
            trapRenderers[i] = worldTraps[i].GetComponentsInChildren<Renderer>(true);
        }

        InitPool(trapPool);
        InitPool(treasurePool);
    }

    /// <summary>
    /// 서버가 보낸 "보여 줄 목록"을 화면에 적용한다. 지난 지역의 환각은 먼저 모두 지운다.
    /// </summary>
    public void ApplyView(HallucinationViewData data)
    {
        ClearView();

        for (int i = 0; i < data.hiddenTrapIds.Count; i++)
        {
            SetTrapVisible(data.hiddenTrapIds[i], false);
        }

        for (int i = 0; i < data.sightings.Count; i++)
        {
            Sighting sighting = data.sightings[i];
            PhantomObject phantom = TakeFreeFromPool(sighting.kind == SightingKind.Trap ? trapPool : treasurePool);
            if (phantom == null)
            {
                // 풀이 모자라면 그 물체는 그리지 않는다. 맵 빌더의 풀 개수를 늘리라는 경고.
                Debug.LogWarning("[HallucinationView] " + sighting.kind + " 풀이 모자랍니다. 맵 빌더의 풀 크기를 늘리세요.");
                continue;
            }
            phantom.Show(sighting.id, sighting.position, sighting.yawDegrees);
            wobble.Add(phantom.Visual);
        }
    }

    /// <summary>
    /// 추가 물체가 플레이어에 닿았을 때 PhantomObject가 부른다. 서버에 번호를 알리고 결과대로 연출한다.
    /// </summary>
    public void ReportTouch(PhantomObject phantom)
    {
        SightingTouchResult result = authority.ResolveSightingTouch(phantom.SightingId);
        if (result == SightingTouchResult.Dispel)
        {
            // 흔들림을 먼저 멈춰야 사라지는 연출과 크기 조절이 부딪히지 않는다.
            wobble.Remove(phantom.Visual);
            phantom.BeginDispel();
        }
    }

    private void ClearView()
    {
        wobble.Clear();
        for (int i = 0; i < worldTraps.Length; i++)
        {
            SetTrapVisible(i, true);
        }
        HideAll(trapPool);
        HideAll(treasurePool);
    }

    private void SetTrapVisible(int trapId, bool visible)
    {
        if (trapId < 0 || trapId >= trapRenderers.Length)
        {
            return;
        }
        Renderer[] renderers = trapRenderers[trapId];
        for (int i = 0; i < renderers.Length; i++)
        {
            renderers[i].enabled = visible;
        }
    }

    private void InitPool(PhantomObject[] pool)
    {
        for (int i = 0; i < pool.Length; i++)
        {
            pool[i].Init(this);
            pool[i].Hide();
        }
    }

    private static PhantomObject TakeFreeFromPool(PhantomObject[] pool)
    {
        for (int i = 0; i < pool.Length; i++)
        {
            if (!pool[i].IsInUse)
            {
                return pool[i];
            }
        }
        return null;
    }

    private static void HideAll(PhantomObject[] pool)
    {
        for (int i = 0; i < pool.Length; i++)
        {
            pool[i].Hide();
        }
    }

    // ---------------------------------------------------------------- 디버그 도구 전용

    public Renderer[] DebugGetTrapRenderers(int trapId)
    {
        return trapId >= 0 && trapId < trapRenderers.Length ? trapRenderers[trapId] : null;
    }

    public PhantomObject[] DebugTrapPool => trapPool;
    public PhantomObject[] DebugTreasurePool => treasurePool;
}
