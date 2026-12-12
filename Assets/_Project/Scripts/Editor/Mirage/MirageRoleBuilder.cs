// =============================================================================
// MirageRoleBuilder.cs  (에디터 전용)
// 역할: 신기루 역할 서버(MirageRoleAuthority)와 HUD의 "당신은 신기루" 한 줄(MirageRoleCardView)을 만든다.
// 붙이는 곳: 붙이지 않는다. RewardSystemBuilder가 보상 시스템을 만들 때 부른다.
// =============================================================================
using UnityEngine;
using UnityEngine.UI;

public static class MirageRoleBuilder
{
    public static MirageRoleAuthority Build(GameObject systemObject, RewardAuthority rewards, Transform hud, GameObject player)
    {
        MirageRoleAuthority authority = systemObject.AddComponent<MirageRoleAuthority>();
        MirageRoleCardView card = CreateCard(hud);
        EditorAssetUtility.SetReference(authority, "rewards", rewards);
        EditorAssetUtility.SetReference(authority, "card", card);

        // 방해 행동 "가짜 함정 심기": 판정은 RewardSystem, 손 동작·B 키는 플레이어
        MirageSabotageAuthority sabotage = systemObject.AddComponent<MirageSabotageAuthority>();
        EditorAssetUtility.SetReference(sabotage, "rewards", rewards);
        EditorAssetUtility.SetReference(sabotage, "roles", authority);
        EditorAssetUtility.SetReference(sabotage, "card", card);
        if (player != null)
        {
            MiragePlanter planter = player.AddComponent<MiragePlanter>();
            EditorAssetUtility.SetReference(planter, "interactor", player.GetComponent<PlayerInteractor>());
            EditorAssetUtility.SetReference(planter, "health", player.GetComponent<PlayerHealth>());
            EditorAssetUtility.SetReference(planter, "roles", authority);
            EditorAssetUtility.SetReference(planter, "sabotage", sabotage);
        }
        // 야영지 추방 투표 (신기루 모드). 같은 RewardSystem에 서버 역할, HUD에 투표 띠를 만든다
        ExileVoteBuilder.Build(systemObject, rewards, hud);
        return authority;
    }

    // 오른쪽 위, 비밀 의뢰 한 줄(위에서 88~124px) 바로 아래 두 줄 (위에서 128~192px). 같은 폭·같은 오른쪽 정렬.
    // 둘째 줄은 남은 방해 횟수. 오른쪽 가운데 길잡이 화살표보다 위라 겹치지 않는다.
    private static MirageRoleCardView CreateCard(Transform hud)
    {
        GameObject textObject = new GameObject("MirageRoleCard", typeof(RectTransform));
        textObject.transform.SetParent(hud, false);
        RectTransform rect = textObject.GetComponent<RectTransform>();
        rect.anchorMin = new Vector2(1f, 1f);
        rect.anchorMax = new Vector2(1f, 1f);
        rect.pivot = new Vector2(1f, 1f);
        rect.anchoredPosition = new Vector2(-30f, -128f);
        rect.sizeDelta = new Vector2(520f, 64f);
        Text text = textObject.AddComponent<Text>();
        text.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf"); // HudStyle이 나중에 게임 글꼴로 바꾼다
        text.fontSize = 22;
        text.alignment = TextAnchor.UpperRight;
        text.lineSpacing = 1.05f;
        text.horizontalOverflow = HorizontalWrapMode.Wrap;
        text.verticalOverflow = VerticalWrapMode.Truncate;
        text.resizeTextForBestFit = true; // 긴 번역도 두 줄 칸 안에
        text.resizeTextMinSize = 14;
        text.resizeTextMaxSize = 22;
        text.color = TestMapMaterials.HexColor("#E7B9C4"); // 차분한 분홍 (신기루 색). 의뢰 글자와 구분되게
        text.raycastTarget = false;
        Shadow shadow = textObject.AddComponent<Shadow>();
        shadow.effectDistance = new Vector2(2f, -2f);

        MirageRoleCardView view = textObject.AddComponent<MirageRoleCardView>();
        EditorAssetUtility.SetReference(view, "cardText", text);
        return view;
    }
}
