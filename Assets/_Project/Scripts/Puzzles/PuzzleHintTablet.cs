// =============================================================================
// PuzzleHintTablet.cs
// 역할: 무늬 힌트가 새겨진 석판의 "화면 쪽". 받은 무늬 번호대로 칸마다 무늬 하나만 보이게 한다.
//       어떤 무늬를 보여 줄지는 MaskDialPuzzle(서버 역할)이 정해서 알려 준다. 이 스크립트는 정답을 모른다.
// 붙이는 곳: 석판 오브젝트. 칸마다 무늬 4개(0~3번)가 자식으로 미리 만들어져 있다 (켜고 끄기만 한다).
// =============================================================================
using UnityEngine;

public class PuzzleHintTablet : MonoBehaviour
{
    // 칸 0의 무늬 0~3, 칸 1의 무늬 0~3, ... 순서로 한 줄로 넣는다 (Inspector가 2차원 배열을 못 보여 줘서)
    [SerializeField, Tooltip("칸별 무늬 오브젝트. 칸0 무늬0~3, 칸1 무늬0~3, 칸2 무늬0~3 순서")]
    private GameObject[] symbolObjects;

    [SerializeField, Tooltip("무늬 종류 수 (칸 하나에 들어 있는 무늬 수)")]
    private int symbolsPerSlot = 4;

    /// <summary>칸마다 보여 줄 무늬 번호를 받는다. 길이는 칸 수와 같다.</summary>
    public void ShowSymbols(int[] symbols)
    {
        if (symbolObjects == null || symbols == null)
        {
            return;
        }
        for (int slot = 0; slot < symbols.Length; slot++)
        {
            for (int s = 0; s < symbolsPerSlot; s++)
            {
                int index = slot * symbolsPerSlot + s;
                if (index < symbolObjects.Length && symbolObjects[index] != null)
                {
                    symbolObjects[index].SetActive(s == symbols[slot]);
                }
            }
        }
    }
}
