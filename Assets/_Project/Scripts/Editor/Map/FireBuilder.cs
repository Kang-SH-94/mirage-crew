// =============================================================================
// FireBuilder.cs  (에디터 전용)
// 역할: "진짜 불"로 보이는 불을 만든다. 장작 + 숯 + 불꽃 혀(겹친 원뿔) + 올라가는 불티·연기 파티클 + 불빛.
//       캠프 봉화(쇠 화로)와 모닥불이 같이 쓴다.
// 붙이는 곳: 어디에도 붙이지 않는다. ExpeditionCampSiteBuilder, CampBuilder가 부른다.
//
// 왜 만들었나: 예전 봉화는 돌기둥 위에 빛나는 공 하나(달걀처럼 보임)라 무엇인지 알 수 없었다 (테스트 지적).
// 눈 피로 규칙(CLAUDE.md 11번): 불빛은 깜빡이지 않고, 불꽃 색은 HDR이 아니라 블룸이 번쩍이지 않는다.
// 성능: 불 하나에 파티클 시스템 2개(불꽃 최대 24개, 연기 최대 14개). 그림자 없음.
// =============================================================================
using UnityEngine;
using UnityEngine.Rendering;

public static class FireBuilder
{
    private const string MaterialFolder = "Assets/_Project/Art/Materials/Effects";

    /// <summary>
    /// 쇠 화로: 세 발 달린 넓은 쇠 대야 + 테두리 + 안에 기대 세운 장작 + 불. 바닥 가운데가 basePoint (로컬).
    /// 돌기둥 위에 얹는 봉화용. 화로 전체 지름 약 1.2m.
    /// </summary>
    public static void BuildBrazier(Transform parent, Vector3 basePoint, TestMapMaterials materials, float lightIntensity, float lightRange)
    {
        Transform brazier = new GameObject("Brazier").transform;
        brazier.SetParent(parent, false);
        brazier.localPosition = basePoint;
        Material iron = IronMaterial();

        // 짧은 발 세 개 (돌 위에 선다). 발 위에 대야가 얹힌다.
        Mesh foot = NatureMeshLibrary.GetTaperedCylinder("Brazier_Foot", 0.06f, 0.045f, 0.2f, 6);
        for (int i = 0; i < 3; i++)
        {
            float angle = i * Mathf.PI * 2f / 3f + 0.3f;
            Vector3 p = new Vector3(Mathf.Cos(angle) * 0.32f, 0f, Mathf.Sin(angle) * 0.32f);
            NatureDecorator.CreateMeshObject("Foot", brazier, foot, iron, p, Quaternion.Euler(0f, 0f, 0f), Vector3.one, local: true);
        }

        // 대야: 아래가 좁고 위가 넓은 원뿔대. 윗면 뚜껑은 "숯 바닥" 높이에 있어 속이 비어 보이지 않는다.
        Mesh bowl = NatureMeshLibrary.GetTaperedCylinder("Brazier_Bowl", 0.36f, 0.6f, 0.34f, 14);
        NatureDecorator.CreateMeshObject("Bowl", brazier, bowl, iron, new Vector3(0f, 0.18f, 0f), Quaternion.identity, Vector3.one, local: true);
        // 굵은 테두리: 쇠를 말아 붙인 입술
        Mesh rim = ProceduralMeshLibrary.GetTorus("Brazier_Rim", 0.6f, 0.035f, 24, 6);
        NatureDecorator.CreateMeshObject("Rim", brazier, rim, iron, new Vector3(0f, 0.52f, 0f), Quaternion.identity, Vector3.one, local: true);
        // 손잡이 고리 두 개 (화로라는 걸 알려 주는 모양)
        Mesh handle = ProceduralMeshLibrary.GetTorus("Brazier_Handle", 0.09f, 0.018f, 12, 5);
        for (int s = -1; s <= 1; s += 2)
        {
            NatureDecorator.CreateMeshObject("Handle", brazier, handle, iron, new Vector3(s * 0.64f, 0.42f, 0f),
                Quaternion.Euler(90f, 0f, 90f), Vector3.one, local: true);
        }

        // 불: 대야 안 숯 바닥(0.52) 위
        BuildFire(brazier, new Vector3(0f, 0.5f, 0f), 1.15f, materials, lightIntensity, lightRange);
    }

    /// <summary>
    /// 장작 + 숯 + 불꽃 + 불티·연기 + 불빛. basePoint는 장작이 닿는 바닥 (로컬). size 1 = 모닥불 크기 (지름 약 0.8m).
    /// </summary>
    /// withSound = true면 모닥불 타는 소리(CampfireAudio)를 붙인다. 캠프 모닥불은 꼭 켠다: 소리는 이름이 "Campfire"인
    /// 오브젝트에만 저절로 붙어서, 넓은 맵 쉼터 모닥불("Fire")은 소리가 없었다 (테스트 지적: "길 중간 모닥불에서 타는 소리가 안 들려").
    /// 화로(BuildBrazier)는 캠프가 아니라 켜지 않는다 (CampfireAudio는 "캠프 안" 표시도 겸해 캠프 음악이 바뀐다).
    public static void BuildFire(Transform parent, Vector3 basePoint, float size, TestMapMaterials materials, float lightIntensity, float lightRange,
        bool withSound = false)
    {
        Transform fire = new GameObject("Fire").transform;
        fire.SetParent(parent, false);
        fire.localPosition = basePoint;
        if (withSound)
        {
            fire.gameObject.AddComponent<CampfireAudio>();
        }

        // 숯 바닥: 납작한 덩어리 여러 개 (검게 탄 것 + 붉게 달아오른 것)
        Mesh lump = NatureMeshLibrary.GetLumpySphere("Lumpy_Coal", 1, 0.2f, 77);
        Material charcoal = CharcoalMaterial();
        System.Random random = new System.Random(17);
        for (int i = 0; i < 9; i++)
        {
            float angle = (float)random.NextDouble() * Mathf.PI * 2f;
            float distance = Mathf.Sqrt((float)random.NextDouble()) * 0.3f * size;
            Vector3 p = new Vector3(Mathf.Cos(angle) * distance, 0.02f * size, Mathf.Sin(angle) * distance);
            float s = (0.09f + (float)random.NextDouble() * 0.06f) * size;
            NatureDecorator.CreateMeshObject("Coal", fire, lump, i % 3 == 0 ? materials.ember : charcoal, p,
                Quaternion.Euler(0f, (float)random.NextDouble() * 360f, 0f), new Vector3(s * 1.3f, s * 0.6f, s), local: true);
        }

        // 장작 4개를 원뿔(티피)처럼 기대 세운다. 아래 끝은 숯에 묻히고 위 끝은 그을려 있다.
        Mesh log = NatureMeshLibrary.GetTaperedCylinder("Fire_Log", 0.055f, 0.045f, 1f, 7);
        for (int i = 0; i < 4; i++)
        {
            float angle = i * Mathf.PI * 0.5f + 0.4f;
            Vector3 bottom = new Vector3(Mathf.Cos(angle) * 0.32f * size, 0f, Mathf.Sin(angle) * 0.32f * size);
            Vector3 top = new Vector3(Mathf.Cos(angle) * 0.04f * size, 0.5f * size, Mathf.Sin(angle) * 0.04f * size);
            Vector3 direction = top - bottom;
            GameObject piece = NatureDecorator.CreateMeshObject("Log", fire, log, materials.bark, bottom,
                Quaternion.FromToRotation(Vector3.up, direction.normalized), new Vector3(size, direction.magnitude, size), local: true);
            piece.GetComponent<MeshRenderer>().shadowCastingMode = ShadowCastingMode.Off; // 불빛 그림자는 끈다
        }

        // 불꽃 혀: 키가 다른 원뿔 다섯 개 (안쪽 노란색, 바깥 주황색). 장작 사이에서 솟는다.
        Material flameOuter = FlameMaterial("M_FX_FlameOuter", "#F08A4B");
        Material flameInner = FlameMaterial("M_FX_FlameInner", "#FFC978");
        Mesh tongue = ProceduralMeshLibrary.GetCone("Fire_Tongue", 0.14f, 1f, 7);
        float[] heights = { 0.75f, 0.55f, 0.6f, 0.45f, 0.5f };
        for (int i = 0; i < heights.Length; i++)
        {
            float angle = i * 1.3f;
            float offset = i == 0 ? 0f : 0.1f * size;
            float h = heights[i] * size;
            Vector3 p = new Vector3(Mathf.Cos(angle) * offset, 0.05f * size + h * 0.5f, Mathf.Sin(angle) * offset); // 원뿔은 가운데가 기준점
            Quaternion lean = Quaternion.Euler(Mathf.Sin(angle) * 8f, 0f, -Mathf.Cos(angle) * 8f);
            GameObject flame = NatureDecorator.CreateMeshObject("Flame", fire, tongue, i == 0 ? flameInner : flameOuter, p, lean,
                new Vector3(size * (i == 0 ? 1.1f : 0.8f), h, size * (i == 0 ? 1.1f : 0.8f)), local: true);
            MeshRenderer renderer = flame.GetComponent<MeshRenderer>();
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            renderer.receiveShadows = false;
        }

        BuildFlameParticles(fire, size);
        BuildSmoke(fire, size);

        // 불빛: 깜빡임 없음, 그림자 없음 (점 조명 그림자는 아주 비싸다)
        GameObject lightObject = new GameObject("FireLight");
        lightObject.transform.SetParent(fire, false);
        lightObject.transform.localPosition = new Vector3(0f, 0.6f * size, 0f);
        Light light = lightObject.AddComponent<Light>();
        light.type = LightType.Point;
        light.color = TestMapMaterials.HexColor("#FFB070");
        light.intensity = lightIntensity;
        light.range = lightRange;
        light.shadows = LightShadows.None;
    }

    // 불꽃 위로 날리는 작은 불 덩어리. 원뿔 불꽃만 있으면 멈춘 그림처럼 보여서 움직임을 조금 준다 (깜빡임은 아니다).
    private static void BuildFlameParticles(Transform fire, float size)
    {
        ParticleSystem particles = CreateLooping("FlameWisps", fire, new Vector3(0f, 0.25f * size, 0f));
        ParticleSystem.MainModule main = particles.main;
        main.startLifetime = new ParticleSystem.MinMaxCurve(0.5f, 0.9f);
        main.startSpeed = new ParticleSystem.MinMaxCurve(0.5f * size, 0.9f * size);
        main.startSize = new ParticleSystem.MinMaxCurve(0.22f * size, 0.36f * size);
        main.startColor = new ParticleSystem.MinMaxGradient(TestMapMaterials.HexColor("#FFB25E"), TestMapMaterials.HexColor("#F07A42"));
        main.maxParticles = 24;
        main.simulationSpace = ParticleSystemSimulationSpace.Local;

        ParticleSystem.EmissionModule emission = particles.emission;
        emission.rateOverTime = 18f;
        ParticleSystem.ShapeModule shape = particles.shape;
        shape.enabled = true;
        shape.shapeType = ParticleSystemShapeType.Cone;
        shape.angle = 8f;
        shape.radius = 0.16f * size;

        ParticleSystem.SizeOverLifetimeModule shrink = particles.sizeOverLifetime;
        shrink.enabled = true;
        shrink.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0f, 1f, 1f, 0.15f));
        Fade(particles, 0.15f, 0.85f);
    }

    // 연기: 천천히 오르며 커지고 옅어진다. 멀리서 "저기 불이 있다"를 알려 준다 (봉화의 역할).
    private static void BuildSmoke(Transform fire, float size)
    {
        ParticleSystem particles = CreateLooping("Smoke", fire, new Vector3(0f, 0.8f * size, 0f));
        ParticleSystem.MainModule main = particles.main;
        main.startLifetime = new ParticleSystem.MinMaxCurve(4f, 6f);
        main.startSpeed = new ParticleSystem.MinMaxCurve(0.5f, 0.8f);
        main.startSize = new ParticleSystem.MinMaxCurve(0.5f * size, 0.8f * size);
        main.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
        main.startColor = new Color(0.42f, 0.39f, 0.37f, 0.3f);
        main.maxParticles = 14;
        main.simulationSpace = ParticleSystemSimulationSpace.World; // 오른 연기는 그 자리에 남아 흩어진다

        ParticleSystem.EmissionModule emission = particles.emission;
        emission.rateOverTime = 2.5f;
        ParticleSystem.ShapeModule shape = particles.shape;
        shape.enabled = true;
        shape.shapeType = ParticleSystemShapeType.Cone;
        shape.angle = 6f;
        shape.radius = 0.1f * size;

        // 바람에 살짝 한쪽으로 흐른다
        ParticleSystem.VelocityOverLifetimeModule drift = particles.velocityOverLifetime;
        drift.enabled = true;
        drift.space = ParticleSystemSimulationSpace.World;
        drift.x = new ParticleSystem.MinMaxCurve(0.15f);
        drift.y = new ParticleSystem.MinMaxCurve(0f);
        drift.z = new ParticleSystem.MinMaxCurve(0.05f);

        ParticleSystem.SizeOverLifetimeModule grow = particles.sizeOverLifetime;
        grow.enabled = true;
        grow.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0f, 1f, 1f, 3.5f));
        Fade(particles, 0.2f, 0.6f);
    }

    private static ParticleSystem CreateLooping(string name, Transform parent, Vector3 localPosition)
    {
        GameObject go = new GameObject(name);
        go.transform.SetParent(parent, false);
        go.transform.localPosition = localPosition;
        go.transform.localRotation = Quaternion.Euler(-90f, 0f, 0f); // 파티클 원뿔은 Z축으로 나간다 → 위를 보게 돌린다
        ParticleSystem particles = go.AddComponent<ParticleSystem>();
        ParticleSystem.MainModule main = particles.main;
        main.loop = true;
        main.playOnAwake = true;
        main.duration = 5f;
        main.prewarm = true; // 켜자마자 이미 타고 있는 불처럼

        ParticleSystemRenderer renderer = go.GetComponent<ParticleSystemRenderer>();
        renderer.sharedMaterial = TrapEffectsSetup.CreateOrLoadParticleMaterial(); // 부드러운 동그라미 (먼지와 같이 써서 그리기 호출 절약)
        renderer.renderMode = ParticleSystemRenderMode.Billboard;
        renderer.shadowCastingMode = ShadowCastingMode.Off;
        renderer.receiveShadows = false;
        return particles;
    }

    // 나타날 때 부드럽게 생기고, peakEnd 뒤로 서서히 사라진다 (톡 끊기면 깜빡임처럼 보인다)
    private static void Fade(ParticleSystem particles, float fadeIn, float peakEnd)
    {
        ParticleSystem.ColorOverLifetimeModule color = particles.colorOverLifetime;
        color.enabled = true;
        Gradient gradient = new Gradient();
        gradient.SetKeys(
            new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
            new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(1f, fadeIn), new GradientAlphaKey(0.8f, peakEnd), new GradientAlphaKey(0f, 1f) });
        color.color = gradient;
    }

    // 불꽃 원뿔: 빛을 받지 않는(Unlit) 따뜻한 색. HDR이 아닌 보통 색이라 블룸으로 번쩍이지 않는다.
    private static Material FlameMaterial(string name, string hex)
    {
        EditorAssetUtility.EnsureFolder(MaterialFolder);
        string path = MaterialFolder + "/" + name + ".mat";
        Material material = UnityEditor.AssetDatabase.LoadAssetAtPath<Material>(path);
        if (material == null)
        {
            material = new Material(Shader.Find("Universal Render Pipeline/Unlit"));
            UnityEditor.AssetDatabase.CreateAsset(material, path);
        }
        material.SetColor("_BaseColor", TestMapMaterials.HexColor(hex));
        material.SetFloat("_Cull", 0f); // 원뿔 안쪽이 보여도 구멍처럼 보이지 않게 양면
        return material;
    }

    private static Material IronMaterial()
    {
        return EditorAssetUtility.CreateOrLoadLitMaterial("Assets/_Project/Art/Materials/Map/RegionProps", "M_Prop_BlackIron",
            TestMapMaterials.HexColor("#3B3633"), 0.35f, null);
    }

    private static Material CharcoalMaterial()
    {
        return EditorAssetUtility.CreateOrLoadLitMaterial("Assets/_Project/Art/Materials/Map/RegionProps", "M_Prop_Charcoal",
            TestMapMaterials.HexColor("#2A2522"), 0.05f, null);
    }
}
