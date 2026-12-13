// =============================================================================
// LightEatersPose.cs
// 역할: 빛먹이 무리의 자세. 작은 나방 같은 생물들이 가운데를 중심으로 빙빙 돈다.
//       몰려갈 때는 촘촘하게, 흩어질 때는 조금 넓게. 날개는 은은하게 파닥인다 (번쩍임 없음).
//       빛을 먹은 뒤(배불러 쉬는 Tired 상태)에는 날개가 먹은 빛으로 따뜻하게 빛나다가 서서히 어두워진다.
// 붙이는 곳: 빛먹이 몬스터 루트 (MonsterShapeBuilder가 붙인다).
//
// 테스트 지적 (2026-12-13): "덩치가 너무 커서 맵 크기에 비해 피하기가 너무 힘들어, 길목을 틀어막는 수준이야"
//   → 무리가 퍼지는 폭을 반쯤으로 줄였다 (예전 지름 약 2m → 1.1m). 좁은 길에서도 옆으로 비켜 지나갈 수 있다.
// "빛을 먹고 나면 빛나는 것도 괜찮겠어" → 먹은 뒤 빛남 (MonsterRuleMath.LightEatersGlow).
//
// 성능: 생물마다 Transform 하나. 위치만 sin/cos으로 계산한다 (물리 없음, 메모리 할당 없음).
//       빛남은 밝기가 눈에 띄게 바뀔 때만 MaterialPropertyBlock으로 날개 색을 바꾼다 (머티리얼 복사 없음).
// =============================================================================
using UnityEngine;

public class LightEatersPose : MonsterPose
{
    [SerializeField, Tooltip("작은 생물 하나하나")] private Transform[] critters;
    [SerializeField, Tooltip("떼가 떠 있는 높이 (땅에서)")] private float flyHeight = 1.3f;

    [Header("무리 크기")]
    [SerializeField, Tooltip("떠돌 때 무리가 퍼지는 반지름 (미터). 작을수록 좁은 길에서 비켜 가기 쉽다")]
    private float wanderSpread = 0.5f;
    [SerializeField, Tooltip("몰려갈 때 반지름 (촘촘하게)")]
    private float swarmSpread = 0.3f;
    [SerializeField, Tooltip("흩어질 때 반지름")]
    private float scatterSpread = 0.95f;
    [SerializeField, Tooltip("위아래로 오르내리는 폭 (미터)")]
    private float bobHeight = 0.22f;

    [Header("빛을 먹은 뒤 빛남")]
    [SerializeField, Tooltip("날개 (먹은 빛으로 빛나는 곳). 만들기 도구가 채운다")]
    private Renderer[] glowRenderers;
    [SerializeField, Tooltip("빛나는 시간 (초). MonsterRules의 빛먹이 glowSeconds와 같게 둔다")]
    private float glowSeconds = 25f;
    [SerializeField, Tooltip("평소 날개 빛 (아주 약하게)")]
    private Color restEmission = new Color(0.227f, 0.204f, 0.149f);
    [SerializeField, Tooltip("가장 밝을 때 날개 빛 (먹은 랜턴 불빛 색, 눈부시지 않게)")]
    private Color fedEmission = new Color(0.95f, 0.66f, 0.3f);
    [SerializeField, Tooltip("빛날 때 켜는 작은 불빛 (그림자 없음). 비워 두면 날개만 빛난다")]
    private Light glowLight;
    [SerializeField, Tooltip("가장 밝을 때 불빛 세기")]
    private float glowLightIntensity = 0.6f;

    /// <summary>나방 하나의 모양 (랜턴 유리에 달라붙는 모습을 만들 때 복사한다, LanternSmotherView). 없으면 null.</summary>
    public Transform CritterTemplate => critters != null && critters.Length > 0 ? critters[0] : null;

    private static readonly int EmissionColorId = Shader.PropertyToID("_EmissionColor");

    private float spread = 0.5f;
    private Vector3[] restScale;
    private MaterialPropertyBlock glowBlock;
    private float shownGlow = -1f; // 마지막으로 칠한 빛남 (같으면 다시 칠하지 않는다)

    private void Awake()
    {
        restScale = new Vector3[critters.Length];
        for (int i = 0; i < critters.Length; i++)
        {
            restScale[i] = critters[i].localScale;
        }
        spread = wanderSpread;
        glowBlock = new MaterialPropertyBlock();
        if (glowLight != null)
        {
            glowLight.shadows = LightShadows.None; // 점 조명은 그림자 없이 (CLAUDE.md 11번)
        }
        ApplyGlow(0f);
    }

    public override void Animate(MonsterState state, float stateTime, float moveSpeed, float time)
    {
        float targetSpread = state == MonsterState.Act ? swarmSpread
            : (state == MonsterState.Flee ? scatterSpread : wanderSpread);
        spread = Approach(spread, targetSpread, 3f);

        for (int i = 0; i < critters.Length; i++)
        {
            // 생물마다 다른 궤도: 번호로 빠르기·기울기·높이를 다르게 해서 떼처럼 보이게
            float seed = i * 1.618f;
            float angle = time * (1.2f + (i % 4) * 0.35f) + seed * 2.1f;
            float radius = spread * (0.55f + 0.45f * Mathf.Sin(seed * 3.3f + time * 0.4f));
            float height = flyHeight + Mathf.Sin(angle * 1.7f + seed) * bobHeight;
            critters[i].localPosition = new Vector3(Mathf.Cos(angle) * radius, height, Mathf.Sin(angle) * radius);
            critters[i].localRotation = Quaternion.Euler(0f, -angle * Mathf.Rad2Deg, 0f);
            // 날갯짓: 납작하게 접혔다 펴졌다 (y 대신 x 폭을 바꿔 날개 모양처럼)
            float flap = 0.6f + 0.4f * Mathf.Abs(Mathf.Sin(time * 18f + seed));
            critters[i].localScale = new Vector3(restScale[i].x * flap, restScale[i].y, restScale[i].z);
        }

        // 배불러 쉬는 동안(Tired)만 빛난다. 다른 상태로 바뀌면 바로 평소 빛으로.
        float glow = state == MonsterState.Tired ? MonsterRuleMath.LightEatersGlow(stateTime, glowSeconds) : 0f;
        if (Mathf.Abs(glow - shownGlow) > 0.01f)
        {
            ApplyGlow(glow);
        }
    }

    private void ApplyGlow(float glow)
    {
        shownGlow = glow;
        if (glowRenderers != null)
        {
            glowBlock.SetColor(EmissionColorId, Color.Lerp(restEmission, fedEmission, glow));
            for (int i = 0; i < glowRenderers.Length; i++)
            {
                if (glowRenderers[i] != null)
                {
                    glowRenderers[i].SetPropertyBlock(glowBlock);
                }
            }
        }
        if (glowLight != null)
        {
            glowLight.intensity = glowLightIntensity * glow;
            glowLight.enabled = glow > 0.01f; // 빛나지 않을 때는 꺼서 비용을 없앤다
        }
    }
}
