// =============================================================================
// ComponentRemoval.cs  (에디터 전용)
// 역할: 복사한 오브젝트에서 스크립트(컴포넌트)를 여러 개 뺄 때, 서로 기대는 순서를 지켜서 뺀다.
// 붙이는 곳: 어디에도 붙이지 않는다. 맵·프리팹을 만드는 에디터 코드가 부른다 (예: GhostVisualBuilder).
//
// 왜 필요한가: [RequireComponent(typeof(A))]가 붙은 스크립트 B가 남아 있으면 Unity는 A를 지우지 않고
//   Console(콘솔)에 "Can't remove A because B depends on it" 오류를 찍는다. A는 그대로 남는다.
//   GetComponentsInChildren이 돌려주는 순서는 붙인 순서라서, 기대는 쪽(B)이 뒤에 있으면 이 오류가 난다.
//   (2026-12-13 테스트: 유령 모양에서 CharacterLimbAnimator를 먼저 지우려다 CharacterHitReaction 등 때문에 실패)
// 방법: "아직 남은 다른 스크립트가 기대지 않는 것"부터 여러 바퀴에 걸쳐 지운다. 기대는 쪽이 먼저 지워진다.
//   에디터에서 맵을 만들 때 한 번만 도는 코드라 반사(Reflection)로 특성을 읽어도 게임 성능과 상관없다.
// =============================================================================
using System;
using System.Collections.Generic;
using UnityEngine;
using Object = UnityEngine.Object;

public static class ComponentRemoval
{
    /// <summary>
    /// root와 그 아래 모든 MonoBehaviour 중 keep(true를 돌려주는 것)이 아닌 것을 지운다.
    /// 다른 스크립트가 [RequireComponent]로 기대는 스크립트는 기대는 쪽을 먼저 지운 뒤에 지운다.
    /// 남긴 스크립트가 기대는 스크립트는 지우지 않고 경고를 남긴다 (지우면 Unity가 어차피 막는다).
    /// </summary>
    public static void RemoveScriptsExcept(GameObject root, Predicate<MonoBehaviour> keep)
    {
        MonoBehaviour[] all = root.GetComponentsInChildren<MonoBehaviour>(true);
        List<MonoBehaviour> pending = new List<MonoBehaviour>(all.Length);
        for (int i = 0; i < all.Length; i++)
        {
            if (all[i] != null && !keep(all[i]))
            {
                pending.Add(all[i]);
            }
        }

        // 한 바퀴에 하나도 못 지우면 멈춘다 (남긴 스크립트가 기대는 경우). 무한 반복을 막는다.
        bool removedAny = true;
        while (pending.Count > 0 && removedAny)
        {
            removedAny = false;
            for (int i = pending.Count - 1; i >= 0; i--)
            {
                MonoBehaviour script = pending[i];
                if (IsRequiredByOther(script))
                {
                    continue;
                }
                pending.RemoveAt(i);
                Object.DestroyImmediate(script);
                removedAny = true;
            }
        }

        for (int i = 0; i < pending.Count; i++)
        {
            Debug.LogWarning("[ComponentRemoval] 남긴 스크립트가 기대고 있어 지우지 못함: " + pending[i].GetType().Name
                + " (" + pending[i].gameObject.name + ")");
        }
    }

    // 같은 오브젝트의 다른 컴포넌트 중 [RequireComponent]로 target의 형식을 요구하는 것이 있는지 본다.
    private static bool IsRequiredByOther(Component target)
    {
        Type targetType = target.GetType();
        Component[] siblings = target.GetComponents<Component>();
        for (int i = 0; i < siblings.Length; i++)
        {
            Component other = siblings[i];
            if (other == null || other == target)
            {
                continue;
            }
            object[] requires = other.GetType().GetCustomAttributes(typeof(RequireComponent), true);
            for (int r = 0; r < requires.Length; r++)
            {
                RequireComponent require = (RequireComponent)requires[r];
                if (Requires(require.m_Type0, targetType) || Requires(require.m_Type1, targetType) || Requires(require.m_Type2, targetType))
                {
                    return true;
                }
            }
        }
        return false;
    }

    // 요구하는 형식이 target 형식과 같거나 그 부모 형식이면 "기댄다"로 본다.
    private static bool Requires(Type required, Type targetType)
    {
        return required != null && required.IsAssignableFrom(targetType);
    }
}
