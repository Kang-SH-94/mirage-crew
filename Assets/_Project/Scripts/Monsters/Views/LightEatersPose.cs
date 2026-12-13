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

    [Header("화로 불에 타 사라질 때 (사용자 요청 2026-12-13: 효과 개선)")]
    [SerializeField, Tooltip("불에 날아드는 동안 날개가 달아오르는 빛 (눈부시지 않게 보통 주황)")]
    private Color heatEmission = new Color(0.85f, 0.42f, 0.16f);
    [SerializeField, Tooltip("다 타고 남은 숯빛 날개")]
    private Color charEmission = new Color(0.1f, 0.06f, 0.05f);
    [SerializeField, Tooltip("한 마리가 오그라들어 사라지는 데 걸리는 시간 (초)")]
    private float shriveSeconds = 0.8f;
    [SerializeField, Tooltip("무리 전체가 차례로 타는 시간 (초). 마릿수에 나눠 시작이 엇갈린다. MonsterView의 burnSeconds보다 짧게")]
    private float burnSpreadSeconds = 0.7f;
    [SerializeField, Tooltip("타며 위로 떠오르는 높이 (미터)")]
    private float burnRise = 0.7f;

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
        if (state == MonsterState.Gone)
        {
            AnimateBurning(stateTime, time);
            return;
        }
        if (burnTinted && state != MonsterState.Return)
        {
            burnTinted = false;
            shownGlow = -1f; // 불에 달아오른 빛을 지우고 원래 빛남으로
        }
        if (state == MonsterState.Return)
        {
            // 불로 날아드는 동안 날개가 서서히 달아오른다 (가까워질수록 따뜻한 주황)
            burnTinted = true;
            ApplyEmission(Color.Lerp(restEmission, heatEmission, Mathf.Clamp01(stateTime / 2.5f) * 0.7f));
        }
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

    private bool burnTinted;

    // 불에 탈 때: 한 마리씩 차례로 (1) 주황으로 달아오르고 (2) 오그라들며 위로 떠올라 (3) 숯빛이 되어 사라진다.
    // 몸 전체를 한꺼번에 줄이지 않아서 "타 버린다"가 읽힌다. 번쩍임 없음 (색은 천천히 바뀜).
    private void AnimateBurning(float stateTime, float time)
    {
        burnTinted = true;
        int count = critters.Length;
        for (int i = 0; i < count; i++)
        {
            float delay = burnSpreadSeconds * i / Mathf.Max(1, count);
            float u = Mathf.Clamp01((stateTime - delay) / shriveSeconds);
            float shrink = 1f - Mathf.SmoothStep(0f, 1f, u * u);          // 처음엔 천천히, 끝에 빨리 오그라듦
            float flap = (0.6f + 0.4f * Mathf.Abs(Mathf.Sin(time * 18f * (1f - 0.6f * u) + i))) * shrink; // 날갯짓도 잦아든다
            Vector3 position = critters[i].localPosition;
            position.y = flyHeight + burnRise * u;
            critters[i].localPosition = position;
            critters[i].localScale = new Vector3(restScale[i].x * flap, restScale[i].y * shrink, restScale[i].z * shrink);
        }
        // 날개 색: 처음 절반은 주황으로 달아오르고, 나머지는 숯빛으로 식는다 (무리 전체 평균 진행)
        float overall = Mathf.Clamp01(stateTime / (burnSpreadSeconds + shriveSeconds));
        Color tint = overall < 0.5f
            ? Color.Lerp(Color.Lerp(restEmission, heatEmission, 0.7f), heatEmission, overall * 2f)
            : Color.Lerp(heatEmission, charEmission, (overall - 0.5f) * 2f);
        ApplyEmission(tint);
        if (glowLight != null)
        {
            glowLight.enabled = false;
        }
    }

    private void ApplyEmission(Color color)
    {
        if (glowRenderers == null)
        {
            return;
        }
        glowBlock.SetColor(EmissionColorId, color);
        for (int i = 0; i < glowRenderers.Length; i++)
        {
            if (glowRenderers[i] != null)
            {
                glowRenderers[i].SetPropertyBlock(glowBlock);
            }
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
