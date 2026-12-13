// =============================================================================
// LanternFuel.cs
// 역할: 랜턴 연료. 불이 필요한 어두운 지역(동굴·던전)에서만 줄고, 다 떨어지면 불빛이 약해진다.
//       랜턴 기름을 쓰면(ItemUser) 다시 찬다.
// 붙이는 곳: 플레이어 오브젝트 (CrewLantern과 같은 플레이어 아래). 야영지 활동 만들기 도구가 붙인다.
//
// 완전히 깜깜해지지는 않는다 (emptyBrightness). 어둠이 무서운 게임이 아니라 준비를 챙기는 게임이고,
// 눈이 피로해지거나 아무것도 안 보여 길을 잃는 일을 막으려고 한다 (CLAUDE.md 11번).
//
// 성능: 밝은 지역에서는 Update가 숫자 하나(LanternNeeded)만 보고 끝난다. 밝기 배율은 바뀔 때만 랜턴에 알린다.
// =============================================================================
using System;
using UnityEngine;

public class LanternFuel : MonoBehaviour
{
    [Header("연결")]
    [SerializeField, Tooltip("연료에 따라 밝기를 줄일 랜턴 (플레이어 아래 Lantern 오브젝트)")]
    private CrewLantern lantern;

    [Header("연료")]
    [SerializeField, Min(10f), Tooltip("가득 찼을 때 연료 시간 (초). 어두운 지역에서 불이 켜져 있는 동안만 줄어든다")]
    private float fuelSeconds = 240f;

    [SerializeField, Min(1f), Tooltip("랜턴 기름 한 병이 채워 주는 시간 (초)")]
    private float oilRefillSeconds = 150f;

    [SerializeField, Range(0.05f, 1f), Tooltip("연료가 다 떨어졌을 때 남는 밝기 배율 (불씨만 남은 정도). 1이면 연료가 없어도 그대로 밝다")]
    private float emptyBrightness = 0.12f; // 0.3은 "연료 0인데 여전히 밝다"는 테스트 지적을 받았다. 벽 윤곽은 지역 주변광이 지킨다

    [SerializeField, Range(0.05f, 0.9f), Tooltip("연료가 이 비율 아래로 내려가면 서서히 어두워지기 시작한다 (0.2 = 20%)")]
    private float dimStartFraction = 0.2f;

    private LanternFuelState state;
    private float shownFactor = 1f;
    private int shownPercent = 100;

    /// <summary>연료 퍼센트(0~100)가 바뀔 때. 화면(InventoryStripView)이 듣는다.</summary>
    public event Action<int> FuelPercentChanged;

    public int FuelPercent => shownPercent;
    public bool IsFull => state.IsFull;
    public bool IsEmpty => state.IsEmpty;
    public float OilRefillSeconds => oilRefillSeconds;

    /// <summary>연결된 랜턴 (켜기·끄기 스위치를 ItemUser가 여기로 찾는다).</summary>
    public CrewLantern Lantern => lantern;

    private void Awake()
    {
        state = new LanternFuelState(fuelSeconds);
    }

    private void Update()
    {
        // 밝은 지역이거나 이미 다 떨어졌으면 아무것도 하지 않는다 (비용: 비교 두 번)
        // 스위치를 꺼 두었거나 빛먹이에게 꺼진 동안에도 연료는 줄지 않는다 (끄면 기름을 아낄 수 있다)
        if (!RegionLookSwitcher.LanternNeeded || state.IsEmpty || (lantern != null && (!lantern.IsPlayerOn || lantern.IsSnuffed)))
        {
            return;
        }
        state.Drain(Time.deltaTime);
        Publish();
    }

    /// <summary>기름 한 병을 쓴다. 이미 가득이면 false (기름을 아끼게).</summary>
    public bool TryRefill()
    {
        if (state.IsFull)
        {
            return false;
        }
        state.Refill(oilRefillSeconds);
        Publish();
        return true;
    }

    /// <summary>연료를 한꺼번에 쓴다 (랜턴 비추기 같은 특별한 사용). 남은 연료가 모자라면 아무것도 쓰지 않고 false.</summary>
    public bool TrySpend(float seconds)
    {
        if (state.CurrentSeconds < seconds)
        {
            return false;
        }
        state.Drain(seconds);
        Publish();
        return true;
    }

    /// <summary>큰 기름통: 연료를 가득 채운다. 이미 가득이면 false.</summary>
    public bool TryRefillFull()
    {
        if (state.IsFull)
        {
            return false;
        }
        state.Refill(state.MaxSeconds);
        Publish();
        return true;
    }

    // 퍼센트와 밝기 배율이 바뀐 때만 밖에 알린다 (매 프레임 알리면 화면 글자를 매번 새로 만든다)
    private void Publish()
    {
        int percent = Mathf.CeilToInt(state.Fraction01 * 100f);
        if (percent != shownPercent)
        {
            shownPercent = percent;
            FuelPercentChanged?.Invoke(percent);
        }

        // 연료가 dimStartFraction 이상이면 1, 그 아래에서 0이 될 때까지 emptyBrightness로 부드럽게 내려간다
        float factor = LanternFuelState.BrightnessFactor(state.Fraction01, dimStartFraction, emptyBrightness);
        if (Mathf.Abs(factor - shownFactor) > 0.01f || (factor >= 0.999f && shownFactor < 0.999f))
        {
            shownFactor = factor;
            if (lantern != null)
            {
                lantern.SetFuelFactor(factor);
            }
        }
    }
}
