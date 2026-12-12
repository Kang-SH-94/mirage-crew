// =============================================================================
// MirageWaterField.cs
// 역할: 소금 사막의 "신기루 물"을 움직인다. 멀리서는 하늘이 비친 물웅덩이로 보이다가, 다가가면 스르르 사라진다.
//       진짜 짠물 웅덩이도 멀리서는 똑같이 보인다 (같은 머티리얼). 진짜는 가까이 가도 남아 있다.
// 붙이는 곳: 신기루 물 판들의 부모 오브젝트. WideSaltFlatsRegionBuilder가 만든다.
//
// 심리전 (CLAUDE.md 0번): 멀리 보이는 물이 진짜인지는 직접 가 봐야 안다. 먼저 가 본 사람이 "저기 물 있어(보물 있어)"라고
// 말해도 믿을지 확인할지 골라야 한다. 모두가 같은 신기루를 보므로 숨겨진 정보는 아니고, "확인 비용(걸어가기)"을 만든다.
//
// 성능 (CLAUDE.md 1번): 판 수십 개를 매 프레임 거리만 재서 투명도를 바꾼다. 새 메모리를 만들지 않도록
// MaterialPropertyBlock 하나를 미리 만들어 돌려 쓴다. 카메라는 바뀔 때만 다시 찾는다.
// =============================================================================
using UnityEngine;

public class MirageWaterField : MonoBehaviour
{
    [Tooltip("신기루 물 판 (MeshRenderer). 빌더가 채운다.")]
    [SerializeField] private Renderer[] patches = new Renderer[0];

    [Tooltip("판마다 가장자리까지 반지름 (미터). patches와 같은 순서.")]
    [SerializeField] private float[] patchRadii = new float[0];

    [Tooltip("판 가장자리까지 이 거리(미터)보다 가까우면 완전히 사라진다.")]
    [SerializeField] private float vanishDistance = 22f;

    [Tooltip("판 가장자리까지 이 거리(미터)보다 멀면 진짜 물처럼 또렷하다.")]
    [SerializeField] private float fullDistance = 60f;

    [Tooltip("가장 또렷할 때 투명도 (0~1). 진짜 웅덩이 머티리얼 투명도와 같게 둔다.")]
    [Range(0f, 1f)]
    [SerializeField] private float maxAlpha = 0.85f;

    private static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");
    private MaterialPropertyBlock block;
    private Color baseColor = Color.white;
    private Transform viewer;

    public void Configure(Renderer[] renderers, float[] radii, float alpha)
    {
        patches = renderers;
        patchRadii = radii;
        maxAlpha = alpha;
    }

    private void Awake()
    {
        block = new MaterialPropertyBlock();
        if (patches.Length > 0 && patches[0] != null)
        {
            baseColor = patches[0].sharedMaterial.GetColor(BaseColorId);
        }
    }

    private void Update()
    {
        if (viewer == null)
        {
            // Camera.main은 태그로 찾는 비용이 있어서 카메라가 없을 때만 다시 찾는다
            Camera camera = Camera.main;
            if (camera == null)
            {
                return;
            }
            viewer = camera.transform;
        }

        Vector3 eye = viewer.position;
        for (int i = 0; i < patches.Length; i++)
        {
            Renderer patch = patches[i];
            if (patch == null)
            {
                continue;
            }
            Vector3 center = patch.transform.position;
            float dx = eye.x - center.x, dz = eye.z - center.z;
            float toEdge = Mathf.Sqrt(dx * dx + dz * dz) - patchRadii[i];
            float visible = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(vanishDistance, fullDistance, toEdge));
            // 다 사라졌으면 아예 그리지 않는다 (투명 판을 그리는 비용을 아낀다)
            patch.enabled = visible > 0.01f;
            if (!patch.enabled)
            {
                continue;
            }
            Color color = baseColor;
            color.a = maxAlpha * visible;
            block.SetColor(BaseColorId, color);
            patch.SetPropertyBlock(block);
        }
    }
}
