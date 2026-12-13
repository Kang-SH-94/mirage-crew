// =============================================================================
// TrapEffectsSetup.cs  (에디터 전용)
// 역할: 씬에 함정 효과 관리자(TrapImpactEffects)와 파티클 시스템 두 개(흙먼지, 파편)를 만들고 연결한다.
// 붙이는 곳: 어디에도 붙이지 않는다. TestMapBuilder가 부른다.
//
// 눈 피로 방지 (CLAUDE.md 11번):
//   - 먼지는 반투명하고 흐릿한 흙색. 밝게 빛나지 않는다 (Unlit이라 조명을 안 받으므로 색 자체를 어둡게 잡았다).
//   - 번쩍이는 빛, 불꽃, 깜빡임은 넣지 않는다.
// 성능: 파티클은 최대 개수를 정해 두고, 그림자를 만들지 않으며, 충돌 계산도 하지 않는다.
// =============================================================================
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

public static class TrapEffectsSetup
{
    private const string MaterialFolder = "Assets/_Project/Art/Materials/Effects";

    public static TrapImpactEffects Build()
    {
        GameObject root = new GameObject("TrapImpactEffects");
        Material material = CreateOrLoadParticleMaterial();

        ParticleSystem dust = CreateDust(root.transform, material);
        ParticleSystem debris = CreateDebris(root.transform, material);
        ParticleSystem sandDrift = CreateSandDrift(root.transform, material);

        TrapImpactEffects effects = root.AddComponent<TrapImpactEffects>();
        EditorAssetUtility.SetReference(effects, "dust", dust);
        EditorAssetUtility.SetReference(effects, "debris", debris);
        EditorAssetUtility.SetReference(effects, "sandDrift", sandDrift);
        return effects;
    }

    // 흙먼지: 크고 흐릿한 덩어리가 천천히 퍼지며 조금 떠올랐다 사라진다.
    private static ParticleSystem CreateDust(Transform parent, Material material)
    {
        ParticleSystem particles = CreateParticleObject("Dust", parent, material);

        // ParticleSystem의 설정은 "모듈" 단위로 나뉜다. 모듈을 변수에 받아 값을 바꾸면 바로 적용된다.
        ParticleSystem.MainModule main = particles.main;
        main.startLifetime = new ParticleSystem.MinMaxCurve(0.9f, 1.5f);
        main.startSpeed = new ParticleSystem.MinMaxCurve(0.4f, 1.3f);
        main.startSize = 0.7f;
        main.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
        main.gravityModifier = -0.03f; // 아주 조금 떠오른다
        main.maxParticles = 120;

        ParticleSystem.ShapeModule shape = particles.shape;
        shape.enabled = true;
        shape.shapeType = ParticleSystemShapeType.Hemisphere;
        shape.radius = 0.35f;

        // 퍼지다가 공기 저항으로 멈추는 느낌
        ParticleSystem.LimitVelocityOverLifetimeModule limit = particles.limitVelocityOverLifetime;
        limit.enabled = true;
        limit.limit = 0.25f;
        limit.dampen = 0.12f;

        // 생기자마자 투명 → 반투명 → 투명. 갑자기 나타나거나 사라지지 않게 (번쩍임 방지).
        SetFadeInOut(particles, 0.15f);

        // 점점 커진다
        ParticleSystem.SizeOverLifetimeModule size = particles.sizeOverLifetime;
        size.enabled = true;
        size.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0f, 0.6f, 1f, 1.7f));
        return particles;
    }

    // 파편: 작은 알갱이가 튀어 올랐다가 중력으로 떨어진다 (흙, 풀잎, 나무 조각).
    private static ParticleSystem CreateDebris(Transform parent, Material material)
    {
        ParticleSystem particles = CreateParticleObject("Debris", parent, material);

        ParticleSystem.MainModule main = particles.main;
        main.startLifetime = new ParticleSystem.MinMaxCurve(0.6f, 1f);
        main.startSpeed = new ParticleSystem.MinMaxCurve(1.8f, 3.4f);
        main.startSize = new ParticleSystem.MinMaxCurve(0.05f, 0.11f);
        main.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
        main.gravityModifier = 1.1f;
        main.maxParticles = 150;

        ParticleSystem.ShapeModule shape = particles.shape;
        shape.enabled = true;
        shape.shapeType = ParticleSystemShapeType.Hemisphere;
        shape.radius = 0.25f;

        ParticleSystem.RotationOverLifetimeModule rotation = particles.rotationOverLifetime;
        rotation.enabled = true;
        rotation.z = new ParticleSystem.MinMaxCurve(-4f, 4f); // 빙글빙글 돌며 떨어진다 (라디안/초)

        SetFadeInOut(particles, 0.02f);
        return particles;
    }

    // 바람에 날리는 모래: 가짜(신기루)가 무너질 때 알갱이가 땅 가까이 낮게 흘러가다 사라진다.
    // 속도는 내보낼 때 코드(PlaySandDrift)가 바람 방향으로 정한다. 중력은 아주 약하게(천천히 내려앉는다).
    private static ParticleSystem CreateSandDrift(Transform parent, Material material)
    {
        ParticleSystem particles = CreateParticleObject("SandDrift", parent, material);

        ParticleSystem.MainModule main = particles.main;
        main.startLifetime = new ParticleSystem.MinMaxCurve(1.2f, 2.2f);
        main.startSpeed = 0f;
        main.startSize = new ParticleSystem.MinMaxCurve(0.025f, 0.06f);
        main.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
        main.gravityModifier = 0.04f;
        main.maxParticles = 200;

        ParticleSystem.ShapeModule shape = particles.shape;
        shape.enabled = false; // 위치는 코드가 정한다

        // 바람이 잦아들듯 천천히 느려진다
        ParticleSystem.LimitVelocityOverLifetimeModule limit = particles.limitVelocityOverLifetime;
        limit.enabled = true;
        limit.limit = 0.35f;
        limit.dampen = 0.04f;

        ParticleSystem.RotationOverLifetimeModule rotation = particles.rotationOverLifetime;
        rotation.enabled = true;
        rotation.z = new ParticleSystem.MinMaxCurve(-2f, 2f);

        SetFadeInOut(particles, 0.1f);
        return particles;
    }

    private static ParticleSystem CreateParticleObject(string name, Transform parent, Material material)
    {
        GameObject go = new GameObject(name);
        go.transform.SetParent(parent, false);
        ParticleSystem particles = go.AddComponent<ParticleSystem>();
        // 새로 만든 파티클 시스템은 바로 재생을 시작하므로 멈춘다.
        particles.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);

        ParticleSystem.MainModule main = particles.main;
        main.playOnAwake = false;
        main.loop = false;
        main.duration = 1f;
        // World: 파티클이 나온 뒤에는 이 오브젝트와 상관없이 그 자리에 남는다 (여러 함정 위치에서 같이 쓰므로 필수).
        main.simulationSpace = ParticleSystemSimulationSpace.World;

        // 자동으로 내보내지 않는다. 함정이 Emit으로 필요할 때만 내보낸다.
        ParticleSystem.EmissionModule emission = particles.emission;
        emission.rateOverTime = 0f;

        ParticleSystemRenderer renderer = go.GetComponent<ParticleSystemRenderer>();
        renderer.sharedMaterial = material;
        renderer.renderMode = ParticleSystemRenderMode.Billboard;
        renderer.shadowCastingMode = ShadowCastingMode.Off;
        renderer.receiveShadows = false;
        return particles;
    }

    private static void SetFadeInOut(ParticleSystem particles, float fadeInPortion)
    {
        ParticleSystem.ColorOverLifetimeModule color = particles.colorOverLifetime;
        color.enabled = true;
        Gradient gradient = new Gradient();
        gradient.SetKeys(
            new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
            new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(1f, fadeInPortion), new GradientAlphaKey(0f, 1f) });
        color.color = gradient;
    }

    // URP 파티클용 반투명 머티리얼. 부드러운 동그라미 텍스처 하나를 먼지와 파편이 같이 쓴다 (그리기 호출 절약).
    internal static Material CreateOrLoadParticleMaterial()
    {
        EditorAssetUtility.EnsureFolder(MaterialFolder);
        string path = MaterialFolder + "/M_FX_SoftDust.mat";
        Material material = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (material != null)
        {
            return material;
        }

        material = new Material(Shader.Find("Universal Render Pipeline/Particles/Unlit"));
        material.SetTexture("_BaseMap", ProceduralTextureLibrary.GetSoftDot());
        material.SetColor("_BaseColor", Color.white);

        // 반투명(Transparent) + 알파 섞기. URP 셰이더는 아래 값과 키워드를 같이 맞춰야 제대로 반투명이 된다.
        material.SetFloat("_Surface", 1f); // 0 = 불투명, 1 = 반투명
        material.SetFloat("_Blend", 0f);   // 0 = Alpha
        material.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
        material.SetFloat("_DstBlend", (float)BlendMode.OneMinusSrcAlpha);
        material.SetFloat("_ZWrite", 0f);
        material.SetOverrideTag("RenderType", "Transparent");
        material.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
        material.renderQueue = (int)RenderQueue.Transparent;

        AssetDatabase.CreateAsset(material, path);
        return material;
    }
}
