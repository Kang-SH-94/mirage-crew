// =============================================================================
// MirageHeatBuilder.cs  (에디터 전용)
// 역할: 긴박감 장치 "신기루 열기"(MirageHeatFront)를 씬에 만든다. 맵 빌더가 길 점들과 함께 부른다.
//       - MirageHeat 오브젝트 + 아지랑이 벽 입자 (앞머리에 서서 길을 가로지른다)
//       - HUD: 열기 속 화면 빛(전체 화면 그림), 안내 글자
// 붙이는 곳: 붙이지 않는다. WideCanyonSceneBuilder 같은 맵 빌더가 Build(...)를 부른다.
// =============================================================================
using UnityEngine;
using UnityEngine.UI;

public static class MirageHeatBuilder
{
    /// <summary>
    /// route: 위에서 본 길 점 (x, z). 지역 입구 → 출구 순서.
    /// director: 판 진행 (없으면 null. 테스트 맵처럼 지역이 하나면 씬 시작부터 시계를 센다)
    /// groundHeight: 실내(동굴·던전)처럼 천장이 있는 지역은 길 바닥 높이 공식을 넘긴다.
    ///   위에서 광선을 쏘면 천장·지붕 위에 벽이 서서 안에서는 안 보이기 때문이다. 없으면(야외) 광선으로 잰다.
    /// wallWidth: 아지랑이 벽 폭(m). 야외는 넓게(60), 실내는 굴 폭에 맞춰 좁게 (옆 굴까지 번지지 않게).
    /// </summary>
    public static MirageHeatFront Build(Vector2[] route, GameObject player, Transform hud, RunDirector director,
        System.Func<float, float, float> groundHeight = null, float wallWidth = 60f)
    {
        GameObject root = new GameObject("MirageHeat");
        MirageHeatFront heat = root.AddComponent<MirageHeatFront>();

        Vector3[] points = new Vector3[route.Length];
        for (int i = 0; i < route.Length; i++)
        {
            float y = groundHeight != null ? groundHeight(route[i].x, route[i].y) : 0f;
            points[i] = new Vector3(route[i].x, y, route[i].y);
        }

        ParticleSystem wall = CreateWall(root.transform, wallWidth);
        Image overlay = CreateOverlay(hud);
        Text notice = CreateNotice(hud);

        SerializedSetter set = new SerializedSetter(heat);
        set.Vectors("routePoints", points);
        set.Bool("useRouteHeights", groundHeight != null);
        EditorAssetUtility.SetReference(heat, "localPlayer", player.transform);
        EditorAssetUtility.SetReference(heat, "localHealth", player.GetComponent<PlayerHealth>());
        if (director != null)
        {
            EditorAssetUtility.SetReference(heat, "director", director);
        }
        EditorAssetUtility.SetReference(heat, "frontWall", wall);
        EditorAssetUtility.SetReference(heat, "screenOverlay", overlay);
        EditorAssetUtility.SetReference(heat, "noticeText", notice);
        return heat;
    }

    // 아지랑이 벽: 크고 흐릿한 분홍·살구빛 덩어리가 길을 가로질러 넓게 천천히 피어오른다.
    // 번쩍임 없이 은은하게 (CLAUDE.md 11번). 반투명 큰 입자는 겹칠수록 그래픽 카드 일이 늘어서 개수를 160개로 묶었다.
    private static ParticleSystem CreateWall(Transform parent, float wallWidth)
    {
        GameObject wallObject = new GameObject("HeatFrontWall");
        wallObject.transform.SetParent(parent, false);
        ParticleSystem particles = wallObject.AddComponent<ParticleSystem>();
        // AddComponent 직후 재생 중이면 일부 값을 못 바꾼다. 먼저 멈춘다.
        particles.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);

        ParticleSystem.MainModule main = particles.main;
        main.duration = 5f;
        main.loop = true;
        main.playOnAwake = false;
        main.startLifetime = new ParticleSystem.MinMaxCurve(6f, 9f);
        main.startSpeed = new ParticleSystem.MinMaxCurve(0.2f, 0.6f);
        main.startSize = new ParticleSystem.MinMaxCurve(6f, 10f);
        main.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
        main.startColor = new ParticleSystem.MinMaxGradient(
            new Color(0.96f, 0.74f, 0.68f, 0.10f), new Color(0.98f, 0.83f, 0.66f, 0.16f));
        main.gravityModifier = -0.02f; // 아주 천천히 떠오른다 (열기)
        main.maxParticles = 160;
        main.simulationSpace = ParticleSystemSimulationSpace.World; // 벽이 움직여도 이미 핀 아지랑이는 그 자리에 남아 뒤쪽이 흐려 보인다

        ParticleSystem.EmissionModule emission = particles.emission;
        emission.rateOverTime = 20f;

        ParticleSystem.ShapeModule shape = particles.shape;
        shape.shapeType = ParticleSystemShapeType.Box;
        shape.scale = new Vector3(wallWidth, 1f, 6f); // 야외는 길 폭보다 훨씬 넓게 (옆으로 돌아가도 피할 수 없게), 실내는 굴 폭만큼
        shape.position = new Vector3(0f, 1.5f, 0f);

        ParticleSystem.SizeOverLifetimeModule size = particles.sizeOverLifetime;
        size.enabled = true;
        size.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0f, 0.7f, 1f, 1.4f));

        ParticleSystem.ColorOverLifetimeModule color = particles.colorOverLifetime;
        color.enabled = true;
        Gradient fade = new Gradient();
        fade.SetKeys(
            new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
            new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(1f, 0.25f), new GradientAlphaKey(1f, 0.7f), new GradientAlphaKey(0f, 1f) });
        color.color = new ParticleSystem.MinMaxGradient(fade); // 생겨날 때와 사라질 때 천천히 (번쩍임 없음)

        ParticleSystemRenderer renderer = wallObject.GetComponent<ParticleSystemRenderer>();
        renderer.sharedMaterial = TrapEffectsSetup.CreateOrLoadParticleMaterial();
        renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        renderer.receiveShadows = false;
        renderer.maxParticleSize = 0.9f; // 카메라 바로 앞에서 화면을 다 가리지 않게

        wallObject.SetActive(false); // 열기가 피어오를 때 MirageHeatFront가 켠다
        return particles;
    }

    // 열기 속 화면 빛: HUD 맨 뒤(다른 글자보다 아래)에 깔리는 전체 화면 그림. 평소에는 꺼져 있다.
    private static Image CreateOverlay(Transform hud)
    {
        GameObject overlayObject = new GameObject("HeatOverlay", typeof(RectTransform));
        overlayObject.transform.SetParent(hud, false);
        overlayObject.transform.SetAsFirstSibling(); // 글자·상태창이 열기 빛에 덮이지 않게
        RectTransform rect = overlayObject.GetComponent<RectTransform>();
        rect.anchorMin = Vector2.zero;
        rect.anchorMax = Vector2.one;
        rect.offsetMin = Vector2.zero;
        rect.offsetMax = Vector2.zero;
        Image image = overlayObject.AddComponent<Image>();
        image.color = new Color(0.95f, 0.70f, 0.60f, 0f); // 살구빛. 진하기는 MirageHeatFront가 천천히 올린다
        image.raycastTarget = false;
        image.enabled = false;
        return image;
    }

    // 안내 글자: 화면 가운데 위 290px. 몬스터 안내(가운데 위 200px, 높이 90 → 155~245)보다 위,
    // 위쪽 띠(목표·네트워크, 위에서 12~76px)보다 아래라서 겹치지 않는다.
    private static Text CreateNotice(Transform hud)
    {
        GameObject textObject = new GameObject("HeatNoticeText", typeof(RectTransform));
        textObject.transform.SetParent(hud, false);
        RectTransform rect = textObject.GetComponent<RectTransform>();
        rect.anchorMin = new Vector2(0.5f, 0.5f);
        rect.anchorMax = new Vector2(0.5f, 0.5f);
        rect.pivot = new Vector2(0.5f, 0.5f);
        rect.anchoredPosition = new Vector2(0f, 290f);
        rect.sizeDelta = new Vector2(1100f, 56f);
        Text text = textObject.AddComponent<Text>();
        text.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf"); // HudStyle이 나중에 게임 글꼴로 바꾼다
        text.fontSize = 28;
        text.alignment = TextAnchor.MiddleCenter;
        text.horizontalOverflow = HorizontalWrapMode.Wrap;
        text.verticalOverflow = VerticalWrapMode.Truncate;
        text.resizeTextForBestFit = true; // 긴 번역도 칸 안에 (잘리면 안 된다)
        text.resizeTextMinSize = 18;
        text.resizeTextMaxSize = 28;
        text.color = TestMapMaterials.HexColor("#F3D2C1");
        text.raycastTarget = false;
        Shadow shadow = textObject.AddComponent<Shadow>();
        shadow.effectDistance = new Vector2(2f, -2f);
        text.enabled = false;
        return text;
    }

    // SerializedObject로 배열 칸을 채우는 작은 도우미 (EditorAssetUtility에는 참조 칸만 있다)
    private struct SerializedSetter
    {
        private readonly UnityEditor.SerializedObject serialized;

        public SerializedSetter(Object target)
        {
            serialized = new UnityEditor.SerializedObject(target);
        }

        public void Vectors(string field, Vector3[] values)
        {
            UnityEditor.SerializedProperty property = serialized.FindProperty(field);
            property.arraySize = values.Length;
            for (int i = 0; i < values.Length; i++)
            {
                property.GetArrayElementAtIndex(i).vector3Value = values[i];
            }
            serialized.ApplyModifiedPropertiesWithoutUndo();
        }

        public void Bool(string field, bool value)
        {
            serialized.FindProperty(field).boolValue = value;
            serialized.ApplyModifiedPropertiesWithoutUndo();
        }
    }
}
