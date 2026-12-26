// =============================================================================
// CorpseSearchRules.cs
// 역할: "쓰러진 대원의 배낭 뒤지기" 규칙. 얼마나 오래 눌러야 하는지, 손이 닿는 거리, 어떤 물건이 시체에 남는지.
// 붙이는 곳: 어디에도 붙이지 않는다. 방장·혼자 PC의 CorpseLootAuthority(서버 역할)와 화면 쪽 CorpseLootTarget이 부른다.
//            Unity 없이 도는 순수 C#라 자동 검사(EditMode 테스트)가 지킨다.
//
// 기획 (2026-12-13 사용자): 멀티에서는 죽어도 끝이 아니라서 시체의 배낭을 뒤질 수 있다.
//   순서: 시체를 보고 [E 길게] → 게이지가 차는 동안 몸을 숙인다 (남이 보면 알 수 있다) → 다 차면 그때 창이 열린다.
//   창이 열린 뒤에는 게이지가 없다. 칸을 눌러 가져간다.
// 시체에 남는 것: 도구(기름, 돌, 나무 조각, 붕대, 큰 기름통, 신호탄, 위조 표식, 진실의 가루)와 보물(원석 등).
//   소매치기 장갑(장갑 수는 방장이 센다)과 작은 유물은 이번에는 남지 않는다 (LATER.md).
// =============================================================================
using System;
using UnityEngine;

[Serializable]
public class CorpseSearchRules
{
    [SerializeField, Min(0.5f), Tooltip("배낭을 뒤지는 시간 (초). E를 이만큼 길게 눌러야 창이 열린다. 길수록 남에게 들킬 틈이 커진다")]
    private float searchSeconds = 3f;

    [SerializeField, Min(0.5f), Tooltip("손이 닿는 거리 (미터, 몸 가운데끼리). 방장은 네트워크 오차를 생각해 조금 더 봐준다")]
    private float maxDistance = 2.2f;

    public float SearchSeconds => searchSeconds;
    public float MaxDistance => maxDistance;

    /// <summary>시체와 뒤지는 사람 사이(위에서 본 평면)가 손 닿는 거리 안인지. slack: 방장 판정에서 봐주는 거리.</summary>
    public bool IsInReach(float dx, float dz, float slack = 0f)
    {
        float limit = maxDistance + slack;
        return dx * dx + dz * dz <= limit * limit;
    }

    /// <summary>시체에 남는 도구 종류인지 (소매치기 장갑·작은 유물·보물은 아니다. 보물은 서버 장부가 따로 센다).</summary>
    public static bool IsToolKind(ItemKind kind)
    {
        switch (kind)
        {
            case ItemKind.LanternOil:
            case ItemKind.Stone:
            case ItemKind.WoodPiece:
            case ItemKind.Bandage:
            case ItemKind.OilCan:
            case ItemKind.Flare:
            case ItemKind.ForgedMarker:
            case ItemKind.TruthPowder:
                return true;
            default:
                return false;
        }
    }

    /// <summary>시체에서 가져갈 수 있는 종류인지 (도구 또는 보물).</summary>
    public static bool IsLootableKind(ItemKind kind)
    {
        return IsToolKind(kind) || ItemKindInfo.IsLoot(kind);
    }
}
