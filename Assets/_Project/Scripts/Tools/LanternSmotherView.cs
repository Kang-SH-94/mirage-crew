// =============================================================================
// LanternSmotherView.cs
// 역할: 빛먹이 무리가 내 랜턴을 덮을 때, 나방들이 날아와 1인칭 랜턴 유리에 달라붙어 불꽃을 가리는 모습을 보여 준다.
//       불이 꺼진 뒤 잠시 붙어 있다가 사방으로 흩어져 날아간다.
// 붙이는 곳: 플레이어 오브젝트. LanternRaise가 시작할 때 스스로 붙인다 (씬 만들기 도구는 그대로).
//
// 왜 필요한가 (2026-12-13 테스트 지적: "몬스터가 내 랜턴을 물었다고? 문다고 꺼진다니 좀 이상한데"):
//   예전에는 떼가 닿는 순간 불이 툭 꺼지고 "물렸다"가 같이 떠서, 물어서 꺼진 것처럼 읽혔다.
//   이제는 나방이 유리를 덮는 동안(약 0.9초) 불이 버티다 꺼지고, 몸은 물지 않는다 (LightEatersBrain).
//
// 나방 모양: 씬의 빛먹이 무리(LightEatersPose)의 나방 하나를 처음 덮일 때 한 번 복사해 둔다 (몬스터와 같은 모양·재질).
// 성능: 덮이는 몇 초 동안만 Update가 돈다 (나머지 시간 enabled = false). 나방 7마리 위치 계산뿐, 할당 없음.
// 눈 보호: 날갯짓은 작게, 번쩍임 없음. 화면 앞을 가리지 않게 유리 둘레에만 붙는다.
// =============================================================================
using UnityEngine;

public class LanternSmotherView : MonoBehaviour
{
    private const int MothCount = 7;

    // 나방 크기 배율 (떼 속 나방 대비). 1인칭 랜턴은 눈 바로 앞이라 원래 크기면 화면을 너무 가린다
    private const float MothScale = 0.55f;
    // 날아오는 거리 (유리 반지름의 몇 배 밖에서 출발하는지)
    private const float ApproachDistance = 4f;
    // 불이 꺼진 뒤 붙어 있는 시간 (초), 흩어지는 시간 (초)
    private const float LingerSeconds = 0.8f;
    private const float LeaveSeconds = 0.6f;

    private LanternRaise lantern;
    private Transform cameraTransform;
    private Transform[] moths;
    private Vector3[] clingDirections; // 카메라 쪽을 기준으로 한 유리 위 방향 (x 오른쪽, y 위, z 카메라 쪽)
    private Vector3 mothLocalScale;
    private bool triedToBuild;
    private float startTime;
    private float smotherSeconds;

    public void Bind(LanternRaise owner)
    {
        lantern = owner;
        lantern.SmotherStarted += OnSmotherStarted;
    }

    private void Start()
    {
        enabled = false; // 덮이는 동안에만 돈다 (CLAUDE.md 2번: 끄기는 Awake가 아니라 Start 맨 앞에서)
        cameraTransform = Camera.main != null ? Camera.main.transform : null;
    }

    private void OnDestroy()
    {
        if (lantern != null)
        {
            lantern.SmotherStarted -= OnSmotherStarted;
        }
    }

    private void OnSmotherStarted(float smotherDuration, float snuffDuration)
    {
        if (!EnsureMoths())
        {
            return; // 씬에 빛먹이 모양이 없다 (그럴 일은 없지만, 없으면 불만 꺼진다)
        }
        smotherSeconds = Mathf.Max(0.1f, smotherDuration);
        startTime = Time.time;
        SetMothsVisible(true);
        enabled = true;
    }

    private void Update()
    {
        Transform model = lantern != null ? lantern.HeldLanternModel : null;
        Renderer glass = lantern != null ? lantern.GlassRenderer : null;
        float t = Time.time - startTime;
        float total = smotherSeconds + LingerSeconds + LeaveSeconds;
        if (model == null || glass == null || t >= total || lantern.IsViewModelHidden)
        {
            SetMothsVisible(false);
            enabled = false;
            return;
        }

        // 유리 가운데와 반지름 (랜턴 모양 기준). 랜턴은 흔들리므로 매 프레임 다시 잰다 (bounds 읽기는 가볍다)
        Bounds bounds = glass.bounds;
        Vector3 center = model.InverseTransformPoint(bounds.center);
        float scale = Mathf.Max(0.0001f, model.lossyScale.x);
        float radius = Mathf.Max(bounds.extents.x, bounds.extents.z) / scale * 0.95f;

        // 카메라 쪽 방향을 기준으로 붙는다 (보는 사람 쪽 유리를 덮어야 불꽃이 가려진다)
        Vector3 toCamera = cameraTransform != null
            ? model.InverseTransformDirection(-cameraTransform.forward)
            : Vector3.back;
        Quaternion facing = Quaternion.LookRotation(toCamera, Vector3.up);

        for (int i = 0; i < moths.Length; i++)
        {
            Vector3 direction = facing * clingDirections[i];
            Vector3 cling = center + direction * radius;
            float seed = i * 1.37f;
            Vector3 position;
            float flutter;
            if (t < smotherSeconds)
            {
                // 날아오기: 하나씩 조금씩 늦게 출발해 유리에 내려앉는다 (처음 빠르고 끝에 느리게)
                float arrive = Mathf.Clamp01((t - i * 0.06f) / (smotherSeconds - (MothCount - 1) * 0.06f));
                float eased = 1f - (1f - arrive) * (1f - arrive);
                Vector3 from = center + direction * radius * ApproachDistance + Vector3.up * radius * (1f + (i % 3));
                position = Vector3.Lerp(from, cling, eased);
                flutter = 1f;
            }
            else if (t < smotherSeconds + LingerSeconds)
            {
                // 붙어서 기어다니기: 유리 위를 아주 조금 움직인다
                float crawl = (t - smotherSeconds) * 2.2f + seed;
                position = cling + new Vector3(Mathf.Sin(crawl), Mathf.Cos(crawl * 1.3f), 0f) * radius * 0.06f;
                flutter = 0.35f;
            }
            else
            {
                // 흩어지기: 바깥으로 날아가며 작아진다
                float leave = (t - smotherSeconds - LingerSeconds) / LeaveSeconds;
                position = cling + (direction + Vector3.up * 0.5f) * radius * ApproachDistance * leave;
                flutter = 1f;
            }

            Transform moth = moths[i];
            // 배를 유리에 대고(위 = 유리 바깥 방향) 머리는 위쪽을 향한다. 날갯짓은 작게 몸을 흔드는 것으로 표현한다
            Vector3 up = direction;
            Vector3 forward = Vector3.ProjectOnPlane(Vector3.up, up);
            if (forward.sqrMagnitude < 0.0001f)
            {
                forward = Vector3.forward;
            }
            float wobble = Mathf.Sin(Time.time * 38f + seed) * 18f * flutter;
            moth.localPosition = position;
            moth.localRotation = Quaternion.LookRotation(forward, up) * Quaternion.Euler(0f, 0f, wobble);
            float shrink = t > smotherSeconds + LingerSeconds
                ? 1f - (t - smotherSeconds - LingerSeconds) / LeaveSeconds
                : 1f;
            moth.localScale = mothLocalScale * Mathf.Max(0.05f, shrink);
        }
    }

    // 처음 덮일 때 한 번: 씬의 빛먹이 나방을 복사해 랜턴 모양 아래에 둔다.
    private bool EnsureMoths()
    {
        if (moths != null)
        {
            return true;
        }
        if (triedToBuild || lantern == null || lantern.HeldLanternModel == null)
        {
            return false;
        }
        triedToBuild = true;
        LightEatersPose swarm = FindAnyObjectByType<LightEatersPose>(FindObjectsInactive.Include);
        Transform template = swarm != null ? swarm.CritterTemplate : null;
        if (template == null)
        {
            return false;
        }

        Transform model = lantern.HeldLanternModel;
        int layer = model.gameObject.layer;
        float parentScale = Mathf.Max(0.0001f, model.lossyScale.x);
        mothLocalScale = template.lossyScale / parentScale * MothScale;
        moths = new Transform[MothCount];
        clingDirections = new Vector3[MothCount];
        for (int i = 0; i < MothCount; i++)
        {
            Transform moth = Instantiate(template, model, false);
            moth.name = "SmotherMoth_" + (i + 1);
            SetLayer(moth, layer);
            moths[i] = moth;
            // 카메라 쪽 반구에 고르게 (황금각 나선). z가 클수록 카메라 쪽
            float k = (i + 0.5f) / MothCount;
            float angle = i * 2.39996f;
            float spread = Mathf.Sqrt(k) * 0.85f;
            clingDirections[i] = new Vector3(Mathf.Cos(angle) * spread, Mathf.Sin(angle) * spread * 0.9f, 1f).normalized;
        }
        SetMothsVisible(false);
        return true;
    }

    private void SetMothsVisible(bool visible)
    {
        if (moths == null)
        {
            return;
        }
        for (int i = 0; i < moths.Length; i++)
        {
            moths[i].gameObject.SetActive(visible);
        }
    }

    private static void SetLayer(Transform root, int layer)
    {
        root.gameObject.layer = layer;
        for (int i = 0; i < root.childCount; i++)
        {
            SetLayer(root.GetChild(i), layer);
        }
    }
}
