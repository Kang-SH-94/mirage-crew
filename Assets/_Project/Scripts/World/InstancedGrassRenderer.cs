// =============================================================================
// InstancedGrassRenderer.cs
// 역할: 풀 수천 포기를 GameObject 없이 "GPU 인스턴싱"으로 한꺼번에 그린다.
// 붙이는 곳: 맵의 빈 오브젝트 하나 (테스트 맵에서는 "Grass"). 맵 만들기 도구가 풀 위치를 미리 채워 넣는다.
//
// 왜 이렇게 하나:
//   풀 한 포기마다 GameObject를 만들면 수천 개의 Transform/Renderer가 생겨 매우 느려진다.
//   대신 "같은 풀 메시를 이 위치들에 그려라"를 GPU에 한 번에 부탁하면 그리기 호출이 몇 번으로 줄어든다.
//   또 맵을 구역(덩어리)으로 나눠, 카메라에 안 보이거나 멀리 있는 구역은 아예 그리지 않는다.
//
// 풀은 그림자를 만들지 않는다 (그림자까지 그리면 비용이 두 배가 되는데 눈에 띄는 차이는 작다).
// =============================================================================
using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

// ExecuteAlways: 플레이하지 않을 때도 Scene 창에 풀이 보이게 한다 (맵을 꾸밀 때 편하게).
[ExecuteAlways]
public class InstancedGrassRenderer : MonoBehaviour
{
    // 구역 하나에 들어 있는 풀들. 위치·회전·크기를 행렬(Matrix4x4) 하나로 담는다.
    [Serializable]
    public class GrassChunk
    {
        public Bounds bounds;
        public Matrix4x4[] matrices;
    }

    [SerializeField, Tooltip("풀 한 포기 모양 (메시)")]
    private Mesh grassMesh;

    [SerializeField, Tooltip("풀 머티리얼. Enable GPU Instancing(GPU 인스턴싱)이 켜져 있어야 한다")]
    private Material grassMaterial;

    [SerializeField, Tooltip("이 거리(미터)보다 먼 구역의 풀은 그리지 않는다. 낮추면 빨라지고, 높이면 멀리까지 풀이 보인다")]
    private float drawDistance = 60f;

    [SerializeField, Tooltip("맵 만들기 도구가 채워 넣는 풀 구역 목록. 손으로 고칠 필요 없음")]
    private List<GrassChunk> chunks = new List<GrassChunk>();

    // 매 프레임 새로 만들지 않도록 미리 만들어 두는 값들 (가비지 방지)
    private readonly Plane[] frustumPlanes = new Plane[6];
    private RenderParams renderParams;
    private Camera mainCamera;

    /// <summary>맵 만들기 도구가 풀 정보를 넣을 때 쓴다 (에디터 전용으로 불린다).</summary>
    public void SetGrass(Mesh mesh, Material material, List<GrassChunk> newChunks)
    {
        grassMesh = mesh;
        grassMaterial = material;
        chunks = newChunks;
        RefreshRenderParams();
    }

    /// <summary>
    /// 풀 전체를 offset만큼 옮긴다 (맵 만들기 도구 전용). 풀 위치는 부모 오브젝트가 아니라 "세계 좌표 행렬"에 들어 있어서,
    /// 지역을 통째로 옮기는 넓은 원정 맵 빌더가 지역을 옮긴 뒤 이것도 같이 불러 줘야 풀이 땅과 같이 따라온다.
    /// </summary>
    public void TranslateAll(Vector3 offset)
    {
        for (int i = 0; i < chunks.Count; i++)
        {
            GrassChunk chunk = chunks[i];
            chunk.bounds.center += offset;
            for (int k = 0; k < chunk.matrices.Length; k++)
            {
                Matrix4x4 matrix = chunk.matrices[k];
                matrix.m03 += offset.x; // 행렬의 네 번째 열 = 위치
                matrix.m13 += offset.y;
                matrix.m23 += offset.z;
                chunk.matrices[k] = matrix;
            }
        }
    }

    /// <summary>지금 그리는 풀 머티리얼 (지역 분위기 바꾸기가 읽는다).</summary>
    public Material GrassMaterial => grassMaterial;

    /// <summary>풀 색(머티리얼)만 바꾼다. 지역 분위기 바꾸기(RegionLookSwitcher, F6)에서 부른다.</summary>
    public void SetMaterial(Material material)
    {
        grassMaterial = material;
        RefreshRenderParams();
    }

    private void OnEnable()
    {
        mainCamera = Camera.main;
        RefreshRenderParams();
    }

    // 그리기 설정을 머티리얼에 맞춰 다시 만든다. 머티리얼이 바뀔 때만 부르면 된다.
    private void RefreshRenderParams()
    {
        if (grassMaterial == null)
        {
            return;
        }
        renderParams = new RenderParams(grassMaterial)
        {
            shadowCastingMode = ShadowCastingMode.Off,
            receiveShadows = true,
            layer = gameObject.layer,
        };
    }

    private void Update()
    {
        if (grassMesh == null || grassMaterial == null || chunks == null || renderParams.material == null)
        {
            return;
        }

        // 카메라가 이 스크립트보다 늦게 켜지는 경우를 대비해, 없으면 한 번 더 찾는다.
        if (mainCamera == null && Application.isPlaying)
        {
            mainCamera = Camera.main;
        }

        // 플레이 중에만 카메라 기준으로 구역을 걸러낸다. 편집 중에는 Scene 창 카메라가 따로라서 전부 그린다.
        bool cull = Application.isPlaying && mainCamera != null;
        Vector3 cameraPosition = Vector3.zero;
        float maxDistanceSqr = drawDistance * drawDistance;
        if (cull)
        {
            // Plane 배열을 미리 만들어 두고 채워 넣는 방식이라 매 프레임 메모리를 새로 쓰지 않는다.
            GeometryUtility.CalculateFrustumPlanes(mainCamera, frustumPlanes);
            cameraPosition = mainCamera.transform.position;
        }

        for (int i = 0; i < chunks.Count; i++)
        {
            GrassChunk chunk = chunks[i];
            if (chunk.matrices == null || chunk.matrices.Length == 0)
            {
                continue;
            }
            if (cull)
            {
                if (chunk.bounds.SqrDistance(cameraPosition) > maxDistanceSqr)
                {
                    continue; // 너무 멀다
                }
                if (!GeometryUtility.TestPlanesAABB(frustumPlanes, chunk.bounds))
                {
                    continue; // 카메라 화면 밖
                }
            }
            Graphics.RenderMeshInstanced(renderParams, grassMesh, 0, chunk.matrices);
        }
    }
}
