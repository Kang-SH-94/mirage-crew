// =============================================================================
// FakeDarknessCheck.cs  (에디터 전용)
// 역할: 맵을 다 만든 뒤, 어둠을 판·칠로 흉내 낸 물체(거의 검은 Unlit 재질, 넓고 거의 검은 면)를 찾아
//       Console(콘솔)에 "[가짜 어둠 점검] ... N곳"을 찍는다. 고치지는 않고 알리기만 한다.
// 붙이는 곳: 어디에도 붙이지 않는다. 맵 빌더(원정 맵, 넓은 지역 맵)가 FloatingObjectCheck 다음에 Run(world)을 부른다.
//
// 왜 (2026-12-13 사용자 규칙: "어둡게 보이려고 판을 세우거나 하는건 하지 말아줘 빛으로 해", CLAUDE.md 11번):
//   어둠은 빛(그림자, AmbientShade 주변광 가림, 안개)으로 만든다. 판정 기준은 FakeDarknessRules(테스트 있음).
// 성능: 맵을 만들 때 한 번만 돈다 (게임 중에는 돌지 않는다).
// =============================================================================
using System.Collections.Generic;
using UnityEngine;

public static class FakeDarknessCheck
{
    // 원래 어두운 것이 맞는 효과 (그을음 연기, 불티 등): 자기 이름에 이 글자가 있으면 건너뛴다
    private static readonly string[] SkipOwnWords = { "Smoke", "Soot", "Ash" };

    /// <summary>world 아래 보이는 물체를 검사하고 가짜 어둠으로 보이는 곳 수를 돌려준다.</summary>
    public static int Run(Transform world, string label = "")
    {
        MeshRenderer[] renderers = world.GetComponentsInChildren<MeshRenderer>(false);
        List<string> found = new List<string>();
        for (int i = 0; i < renderers.Length; i++)
        {
            MeshRenderer renderer = renderers[i];
            if (!renderer.enabled || HasSkipWord(renderer.name))
            {
                continue;
            }
            Vector3 size = renderer.bounds.size;
            Material[] materials = renderer.sharedMaterials;
            for (int m = 0; m < materials.Length; m++)
            {
                Material material = materials[m];
                if (material == null || material.shader == null)
                {
                    continue;
                }
                string shaderName = material.shader.name;
                if (shaderName.Contains("Particles"))
                {
                    continue; // 연기·불티 입자
                }
                Color color = material.HasProperty("_BaseColor") ? material.GetColor("_BaseColor")
                    : (material.HasProperty("_Color") ? material.GetColor("_Color") : Color.white);
                bool unlit = shaderName.Contains("Unlit");
                float luminance = FakeDarknessRules.Luminance(color.r, color.g, color.b);
                if (FakeDarknessRules.IsFakeDarkness(luminance, unlit, size.x, size.y, size.z))
                {
                    found.Add(PathOf(renderer.transform) + " (" + material.name + ", 밝기 " + luminance.ToString("F2") + ")");
                    break; // 한 물체는 한 번만 센다
                }
            }
        }

        string message = "[가짜 어둠 점검] " + label + " 판·칠로 흉내 낸 어둠 " + found.Count + "곳";
        if (found.Count == 0)
        {
            Debug.Log(message);
        }
        else
        {
            int shown = Mathf.Min(found.Count, 30);
            Debug.LogWarning(message + " — 검은 판·칠 대신 빛(AmbientShade, 그림자, 안개)으로 바꿔 주세요:\n"
                + string.Join("\n", found.GetRange(0, shown)));
        }
        return found.Count;
    }

    private static bool HasSkipWord(string name)
    {
        for (int i = 0; i < SkipOwnWords.Length; i++)
        {
            if (name.Contains(SkipOwnWords[i]))
            {
                return true;
            }
        }
        return false;
    }

    private static string PathOf(Transform t)
    {
        string path = t.name;
        for (Transform p = t.parent; p != null; p = p.parent)
        {
            path = p.name + "/" + path;
        }
        return path;
    }
}
