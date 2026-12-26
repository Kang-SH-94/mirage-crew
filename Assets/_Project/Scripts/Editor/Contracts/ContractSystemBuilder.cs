// =============================================================================
// ContractSystemBuilder.cs  (에디터 전용)
// 역할: 비밀 의뢰 서버 역할(ContractAuthority)과 HUD의 내 의뢰 한 줄(ContractCardView)을 만든다.
// 붙이는 곳: 붙이지 않는다. RewardSystemBuilder가 보상 시스템을 만들 때 부른다.
// =============================================================================
using UnityEngine;
using UnityEngine.UI;

public static class ContractSystemBuilder
{
    public static ContractAuthority Build(GameObject systemObject, RewardAuthority rewards, Transform hud)
    {
        ContractAuthority authority = systemObject.AddComponent<ContractAuthority>();
        ContractCardView card = CreateCard(hud);
        EditorAssetUtility.SetReference(authority, "rewards", rewards);
        EditorAssetUtility.SetReference(authority, "card", card);
        return authority;
    }

    // 오른쪽 위, 골드 판(위에서 26~78px, 오른쪽에서 30~280px) 바로 아래 한 줄 (위에서 88~124px).
    // 오른쪽 가운데 길잡이 화살표, 위 가운데 목표·네트워크 글자와 겹치지 않는 자리다.
    private static ContractCardView CreateCard(Transform hud)
    {
        GameObject textObject = new GameObject("ContractCard", typeof(RectTransform));
        textObject.transform.SetParent(hud, false);
        RectTransform rect = textObject.GetComponent<RectTransform>();
        rect.anchorMin = new Vector2(1f, 1f);
        rect.anchorMax = new Vector2(1f, 1f);
        rect.pivot = new Vector2(1f, 1f);
        rect.anchoredPosition = new Vector2(-30f, -88f);
        rect.sizeDelta = new Vector2(520f, 36f);
        Text text = textObject.AddComponent<Text>();
        text.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf"); // HudStyle이 나중에 게임 글꼴로 바꾼다
        text.fontSize = 22;
        text.alignment = TextAnchor.MiddleRight;
        text.horizontalOverflow = HorizontalWrapMode.Wrap;
        text.verticalOverflow = VerticalWrapMode.Truncate;
        text.resizeTextForBestFit = true; // 긴 번역도 한 줄 칸 안에
        text.resizeTextMinSize = 14;
        text.resizeTextMaxSize = 22;
        text.color = TestMapMaterials.HexColor("#E9D9BE");
        text.raycastTarget = false;
        Shadow shadow = textObject.AddComponent<Shadow>();
        shadow.effectDistance = new Vector2(2f, -2f);

        ContractCardView view = textObject.AddComponent<ContractCardView>();
        EditorAssetUtility.SetReference(view, "cardText", text);
        return view;
    }
}
