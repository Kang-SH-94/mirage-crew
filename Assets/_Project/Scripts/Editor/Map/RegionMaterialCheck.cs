// =============================================================================
// RegionMaterialCheck.cs  (에디터 전용)
// 역할: 실내 지역(동굴·던전)에 야외용 재질(풀, 풀 포기, 낙엽, 나뭇잎)이 쓰인 물체가 남아 있는지 찾아서 지운다.
// 붙이는 곳: 어디에도 붙이지 않는다. ExpeditionMapBuilder가 맵을 다 만든 뒤 부른다.
//
// 왜 필요한가: 함정·장식을 만드는 함수는 야외(협곡)에서 먼저 만들어져서, 실내에 그대로 쓰면
// 돌바닥 위에 풀이 자라는 일이 생긴다 (테스트 지적: 던전 함정 풀 덮개, 동굴 사다리 아래 풀).
// CLAUDE.md 11번: 모든 배치물은 지역 재질·분위기에 맞춘다.
// Console(콘솔)에 "실내 야외 재질 0곳"이 나와야 테스트로 넘긴다.
// =============================================================================
using System.Collections.Generic;
using UnityEngine;

public static class RegionMaterialCheck
{
    // 실내에 있으면 안 되는 재질 이름 (TestMapMaterials가 지역마다 같은 이름으로 만든다)
    private static readonly string[] OutdoorOnlyMaterials =
    {
        "M_Map_Grass", "M_Map_GrassTuft", "M_Map_TrapLeafLitter",
        "M_Map_LeavesSage", "M_Map_LeavesTeal", "M_Map_LeavesOlive", "M_Map_PineNeedles",
    };

    /// <summary>
    /// indoorRoot 아래에서 야외 재질을 쓰는 장식을 찾아 지운다. 지운 수를 돌려준다.
    /// 함정·상호작용 물체 아래 것은 지우지 않고 경고만 한다 (게임 동작이 깨질 수 있어서 만드는 코드를 고쳐야 한다).
    /// </summary>
    public static int Run(Transform indoorRoot)
    {
        List<GameObject> toRemove = new List<GameObject>();
        int warnings = 0;
        MeshRenderer[] renderers = indoorRoot.GetComponentsInChildren<MeshRenderer>(true);
        for (int i = 0; i < renderers.Length; i++)
        {
            if (!UsesOutdoorMaterial(renderers[i]))
            {
                continue;
            }
            GameObject target = renderers[i].gameObject;
            bool partOfGameplay = target.GetComponentInParent<Trap>(true) != null || target.GetComponentInParent<Interactable>(true) != null;
            if (partOfGameplay)
            {
                Debug.LogWarning("[RegionMaterialCheck] 실내 함정·물체에 야외 재질: " + PathOf(target.transform) + " — 만드는 코드에서 실내용 모양을 쓰세요.");
                warnings++;
                continue;
            }
            toRemove.Add(target);
        }
        for (int i = 0; i < toRemove.Count; i++)
        {
            Object.DestroyImmediate(toRemove[i]);
        }
        Debug.Log("[RegionMaterialCheck] " + indoorRoot.name + ": 야외 장식 " + toRemove.Count + "개 정리, 남은 실내 야외 재질 " + warnings + "곳");
        return toRemove.Count;
    }

    private static bool UsesOutdoorMaterial(MeshRenderer renderer)
    {
        Material[] materials = renderer.sharedMaterials;
        for (int m = 0; m < materials.Length; m++)
        {
            if (materials[m] == null)
            {
                continue;
            }
            for (int n = 0; n < OutdoorOnlyMaterials.Length; n++)
            {
                if (materials[m].name == OutdoorOnlyMaterials[n])
                {
                    return true;
                }
            }
        }
        return false;
    }

    private static string PathOf(Transform t)
    {
        return t.parent == null ? t.name : PathOf(t.parent) + "/" + t.name;
    }
}
