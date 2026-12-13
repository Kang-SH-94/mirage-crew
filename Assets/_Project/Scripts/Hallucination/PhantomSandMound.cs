// =============================================================================
// PhantomSandMound.cs
// 역할: 가짜 보물(신기루)이 무너진 자리에 잠깐 남는 낮은 모래 더미 하나.
//       자라나며 생기고 → 잠깐 머물고 → 땅속으로 천천히 스며들어 사라진다.
// 붙이는 곳: 직접 붙이지 않는다. HallucinationView가 시작할 때 코드로 몇 개 만들어 풀(pool)로 돌려 쓴다.
//
// 왜 모래 더미를 남기나 (2026-12 사용자가 고른 시안 crew-v13-face-dissolve.png):
//   보물이 그냥 줄어들어 사라지면 "어디로 갔지?"만 남는다. 위에서부터 무너져 모래 더미가 되면
//   "이건 처음부터 모래(신기루)였다"가 한눈에 읽힌다. 모래가 만진 사람 쪽으로 빨려 오지 않고
//   땅으로 무너져 내리게 했다 (빨아들이는 모양은 "입으로 빨아들이는 것 같다"는 지적을 받았다).
//
// 이 더미는 환각에 걸린 사람 화면에만 있다 (LocalHallucinationView 아래). 다른 사람에게는 보물도 더미도 없다.
//
// 성능: 메시는 처음 한 번만 만들어 모든 더미가 같이 쓴다. 게임 중에는 새로 만들지 않는다.
//       쉬고 있을 때는 오브젝트를 꺼 둬서 Update가 불리지 않는다. 그림자는 만들지 않는다 (낮고 작아서 티가 안 난다).
// =============================================================================
using UnityEngine;
using UnityEngine.Rendering;

public class PhantomSandMound : MonoBehaviour
{
    // 모든 더미가 같이 쓰는 반구 모양 메시 (반지름 1, 높이 1). 쓸 때 크기를 곱한다.
    private static Mesh sharedMesh;

    private float growDuration;
    private float lingerDuration;
    private float sinkDuration;
    private float elapsed;
    private Vector3 fullScale;
    private Vector3 basePosition;
    private Vector3 sinkDirection;

    /// <summary>더미 하나를 코드로 만든다 (HallucinationView.Awake에서만 부른다).</summary>
    public static PhantomSandMound Create(Transform parent, Material material)
    {
        GameObject go = new GameObject("SandMound");
        go.transform.SetParent(parent, false);
        go.AddComponent<MeshFilter>().sharedMesh = GetSharedMesh();
        MeshRenderer meshRenderer = go.AddComponent<MeshRenderer>();
        meshRenderer.sharedMaterial = material;
        meshRenderer.shadowCastingMode = ShadowCastingMode.Off;
        PhantomSandMound mound = go.AddComponent<PhantomSandMound>();
        go.SetActive(false);
        return mound;
    }

    public bool IsInUse => gameObject.activeSelf;

    /// <summary>
    /// groundPoint(땅 위 한 점)에 더미를 만든다. groundNormal: 그 자리 땅의 기울기 (비탈이면 더미도 비탈을 따라 눕는다).
    /// radius·height: 다 자랐을 때 크기 (미터). delay 뒤부터 grow초 동안 자라고, linger초 머문 뒤 sink초 동안 스며든다.
    /// </summary>
    public void Play(Vector3 groundPoint, Vector3 groundNormal, float yawDegrees, float radius, float height,
                     float delay, float grow, float linger, float sink)
    {
        // 바닥을 2cm 땅속에 묻어서 가장자리가 땅에 스며든 것처럼 보이게 한다 (떠 보이지 않게).
        basePosition = groundPoint - groundNormal * 0.02f;
        sinkDirection = -groundNormal;
        Quaternion tilt = Quaternion.FromToRotation(Vector3.up, groundNormal);
        transform.SetPositionAndRotation(basePosition, tilt * Quaternion.Euler(0f, yawDegrees, 0f));
        fullScale = new Vector3(radius, height, radius);
        growDuration = Mathf.Max(0.05f, grow);
        lingerDuration = Mathf.Max(0f, linger);
        sinkDuration = Mathf.Max(0.05f, sink);
        // elapsed를 음수로 시작하면 delay초 동안은 "아직 안 생긴" 상태로 기다린다.
        elapsed = -Mathf.Max(0f, delay);
        transform.localScale = Vector3.zero;
        gameObject.SetActive(true);
    }

    public void Stop()
    {
        gameObject.SetActive(false);
    }

    private void Update()
    {
        elapsed += Time.deltaTime;
        if (elapsed < 0f)
        {
            return;
        }

        if (elapsed < growDuration)
        {
            // 자라기: 무너진 모래가 쌓이는 모양. 폭은 빨리 퍼지고 높이는 따라 쌓인다.
            float t = elapsed / growDuration;
            float width = Mathf.Lerp(0.55f, 1f, Mathf.SmoothStep(0f, 1f, Mathf.Min(1f, t * 1.4f)));
            float rise = Mathf.SmoothStep(0f, 1f, t);
            transform.localScale = new Vector3(fullScale.x * width, fullScale.y * rise, fullScale.z * width);
            return;
        }

        float afterGrow = elapsed - growDuration;
        if (afterGrow < lingerDuration)
        {
            transform.localScale = fullScale;
            return;
        }

        float sinkT = (afterGrow - lingerDuration) / sinkDuration;
        if (sinkT >= 1f)
        {
            Stop();
            return;
        }
        // 스며들기: 납작해지며 땅속으로 조금 내려간다. 번쩍임이나 투명해짐 없이 모양으로만 사라진다.
        float eased = Mathf.SmoothStep(0f, 1f, sinkT);
        transform.localScale = new Vector3(fullScale.x * (1f - 0.25f * eased), fullScale.y * (1f - eased), fullScale.z * (1f - 0.25f * eased));
        transform.position = basePosition + sinkDirection * (0.03f * eased);
    }

    // ---------------------------------------------------------------- 메시 만들기 (처음 한 번)

    private const int Rings = 8;     // 꼭대기부터 가장자리까지 고리 수
    private const int Segments = 24; // 둘레를 나누는 수

    private static Mesh GetSharedMesh()
    {
        if (sharedMesh != null)
        {
            return sharedMesh;
        }

        // 윗면: 꼭대기 점 1개 + 고리마다 Segments개. 아랫면: 따로 점을 둬서(법선이 아래) 닫는다.
        // 아랫면을 빼지 않는 이유: 비탈에 눕히면 아랫면 가장자리가 보일 수 있다 (CLAUDE.md 11번 "메시는 모두 닫힌 모양").
        int topCount = 1 + Rings * Segments;
        int bottomCount = 1 + Segments;
        Vector3[] vertices = new Vector3[topCount + bottomCount];
        Vector2[] uvs = new Vector2[vertices.Length];
        int[] triangles = new int[(Segments * 3) + ((Rings - 1) * Segments * 6) + (Segments * 3)];

        vertices[0] = new Vector3(0f, 1f, 0f);
        uvs[0] = new Vector2(0.5f, 0.5f);
        for (int ring = 0; ring < Rings; ring++)
        {
            float r = (ring + 1f) / Rings; // 0에 가까우면 꼭대기, 1이면 가장자리
            for (int s = 0; s < Segments; s++)
            {
                float angle = s * Mathf.PI * 2f / Segments;
                // 모래 더미는 완전한 원이 아니다: 둘레를 조금 울퉁불퉁하게 (같은 값이 나오는 sin 섞기라 매번 같은 모양)
                float lumpy = 1f + 0.07f * Mathf.Sin(angle * 3f + 0.6f) + 0.04f * Mathf.Sin(angle * 5f + 2.1f);
                float rr = r * lumpy;
                // 모래가 쌓인 옆모습: 꼭대기는 둥글고 가장자리는 길게 퍼진다 ((1 - r²)^1.6)
                float y = Mathf.Pow(Mathf.Max(0f, 1f - r * r), 1.6f);
                Vector3 p = new Vector3(Mathf.Cos(angle) * rr, y, Mathf.Sin(angle) * rr);
                int index = 1 + ring * Segments + s;
                vertices[index] = p;
                uvs[index] = new Vector2(p.x * 0.5f + 0.5f, p.z * 0.5f + 0.5f);
            }
        }

        int bottomCenter = topCount;
        vertices[bottomCenter] = Vector3.zero;
        uvs[bottomCenter] = new Vector2(0.5f, 0.5f);
        for (int s = 0; s < Segments; s++)
        {
            Vector3 edge = vertices[1 + (Rings - 1) * Segments + s];
            vertices[bottomCenter + 1 + s] = new Vector3(edge.x, 0f, edge.z);
            uvs[bottomCenter + 1 + s] = uvs[1 + (Rings - 1) * Segments + s];
        }

        int t = 0;
        // 꼭대기 부채꼴 (위에서 봤을 때 시계 방향 = 유니티에서 앞면)
        for (int s = 0; s < Segments; s++)
        {
            int next = (s + 1) % Segments;
            triangles[t++] = 0;
            triangles[t++] = 1 + next;
            triangles[t++] = 1 + s;
        }
        // 고리 사이 사각형
        for (int ring = 0; ring < Rings - 1; ring++)
        {
            int inner = 1 + ring * Segments;
            int outer = inner + Segments;
            for (int s = 0; s < Segments; s++)
            {
                int next = (s + 1) % Segments;
                triangles[t++] = inner + s;
                triangles[t++] = inner + next;
                triangles[t++] = outer + s;
                triangles[t++] = inner + next;
                triangles[t++] = outer + next;
                triangles[t++] = outer + s;
            }
        }
        // 아랫면 (아래에서 봤을 때 앞면이 되게 반대 순서)
        for (int s = 0; s < Segments; s++)
        {
            int next = (s + 1) % Segments;
            triangles[t++] = bottomCenter;
            triangles[t++] = bottomCenter + 1 + s;
            triangles[t++] = bottomCenter + 1 + next;
        }

        sharedMesh = new Mesh { name = "PhantomSandMound" };
        sharedMesh.vertices = vertices;
        sharedMesh.uv = uvs;
        sharedMesh.triangles = triangles;
        sharedMesh.RecalculateNormals(); // 윗면과 아랫면은 점을 따로 둬서 법선이 섞이지 않는다 (0 법선 방지)
        sharedMesh.RecalculateBounds();
        return sharedMesh;
    }
}
