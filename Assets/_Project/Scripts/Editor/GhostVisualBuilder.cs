// =============================================================================
// GhostVisualBuilder.cs  (에디터 전용)
// 역할: 네트워크 대원의 "유령 모양"을 만든다. 대원 몸(Visual)을 그대로 복사해서
//       모든 조각을 하나의 반투명 푸른 머티리얼로 바꾸고, 움직임 스크립트와 충돌은 뺀다.
// 붙이는 곳: 어디에도 붙이지 않는다. NetworkSetupBuilder가 대원 프리팹을 만들 때 부른다.
//
// 왜 복사하나: 유령도 그 사람 실루엣(모자·가면·배낭)이어야 누구 유령인지 알 수 있다.
//   새 메시를 만들지 않고 같은 메시를 다시 쓰므로 용량이 늘지 않는다.
// 머티리얼은 코드로 만드는 결과물이라 git에 올리지 않는다 (Art/Materials/Effects는 .gitignore에 있다).
// =============================================================================
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

public static class GhostVisualBuilder
{
    private const string MaterialFolder = "Assets/_Project/Art/Materials/Effects";
    private const string MaterialPath = MaterialFolder + "/M_FX_CrewGhost.mat";

    // 유령 색: 옅은 푸른 회색, 많이 비친다. 눈이 피로하지 않게 밝기와 채도를 낮게, 빛(발광)은 넣지 않는다.
    private static readonly Color GhostColor = new Color(0.72f, 0.82f, 0.92f, 0.28f);

    /// <summary>visual을 복사해 parent 아래에 반투명 유령 모양으로 만든다. 처음에는 꺼 둔다.</summary>
    public static GameObject BuildFrom(GameObject visual, Transform parent)
    {
        Material material = CreateOrLoadGhostMaterial();

        GameObject ghost = Object.Instantiate(visual, parent);
        ghost.name = "GhostVisual";
        ghost.transform.localPosition = visual.transform.localPosition;
        ghost.transform.localRotation = visual.transform.localRotation;

        // 움직임·쓰러짐 스크립트와 충돌은 뺀다. 유령은 서 있는 자세로 둥실거리기만 한다 (CrewGhostForm).
        // 가면 고르기(CrewAppearance)만 남긴다: 그 사람과 같은 가면 모양을 켜야 해서다.
        MonoBehaviour[] scripts = ghost.GetComponentsInChildren<MonoBehaviour>(true);
        for (int i = 0; i < scripts.Length; i++)
        {
            if (!(scripts[i] is CrewAppearance))
            {
                Object.DestroyImmediate(scripts[i]);
            }
        }
        Collider[] colliders = ghost.GetComponentsInChildren<Collider>(true);
        for (int i = 0; i < colliders.Length; i++)
        {
            Object.DestroyImmediate(colliders[i]);
        }

        // 모든 조각을 같은 반투명 머티리얼로. 그림자는 만들지도 받지도 않는다 (유령은 그림자가 없다).
        Renderer[] renderers = ghost.GetComponentsInChildren<Renderer>(true);
        for (int i = 0; i < renderers.Length; i++)
        {
            Material[] slots = new Material[renderers[i].sharedMaterials.Length];
            for (int s = 0; s < slots.Length; s++)
            {
                slots[s] = material;
            }
            renderers[i].sharedMaterials = slots;
            renderers[i].shadowCastingMode = ShadowCastingMode.Off;
            renderers[i].receiveShadows = false;
        }

        // 가면 고르기는 옷 색 머티리얼도 바꾼다. 유령에서는 모두 반투명 머티리얼로 바꾸게 채워 둔다.
        CrewAppearance appearance = ghost.GetComponent<CrewAppearance>();
        if (appearance != null)
        {
            int lookCount = Mathf.Max(1, appearance.LookCount);
            Material[] byLook = new Material[lookCount];
            for (int i = 0; i < lookCount; i++)
            {
                byLook[i] = material;
            }
            EditorAssetUtility.SetReferenceArray(appearance, "coatByLook", byLook);
            EditorAssetUtility.SetReferenceArray(appearance, "markByLook", byLook);
            EditorAssetUtility.SetReferenceArray(appearance, "wrapByLook", byLook);
            EditorAssetUtility.SetReferenceArray(appearance, "patchByLook", byLook);
            EditorAssetUtility.SetReferenceArray(appearance, "bedrollByLook", byLook);
        }

        ghost.SetActive(false);
        return ghost;
    }

    // URP Lit 반투명 머티리얼. 이미 있으면 다시 쓴다.
    private static Material CreateOrLoadGhostMaterial()
    {
        EditorAssetUtility.EnsureFolder(MaterialFolder);
        Material material = AssetDatabase.LoadAssetAtPath<Material>(MaterialPath);
        if (material != null)
        {
            return material;
        }

        material = new Material(Shader.Find("Universal Render Pipeline/Lit"));
        material.SetColor("_BaseColor", GhostColor);
        material.SetFloat("_Smoothness", 0.1f);

        // 반투명(Transparent) + 알파 섞기. URP 셰이더는 아래 값과 키워드를 같이 맞춰야 제대로 반투명이 된다.
        material.SetFloat("_Surface", 1f); // 0 = 불투명, 1 = 반투명
        material.SetFloat("_Blend", 0f);   // 0 = Alpha
        material.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
        material.SetFloat("_DstBlend", (float)BlendMode.OneMinusSrcAlpha);
        // 깊이는 쓴다: 안 쓰면 몸 속 조각(팔 안쪽, 배낭 뒤)이 다 비쳐 보여 지저분하다.
        material.SetFloat("_ZWrite", 1f);
        material.SetOverrideTag("RenderType", "Transparent");
        material.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
        material.renderQueue = (int)RenderQueue.Transparent;

        AssetDatabase.CreateAsset(material, MaterialPath);
        return material;
    }
}
