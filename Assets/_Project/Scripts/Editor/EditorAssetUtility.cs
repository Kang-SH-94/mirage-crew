// =============================================================================
// EditorAssetUtility.cs  (에디터 전용)
// 역할: 여러 "만들기 도구"(TestMapBuilder, MaskCrewCharacterBuilder 등)가 같이 쓰는 작은 도움 함수 모음.
//       폴더 만들기, 머티리얼 만들기/불러오기, 메시 저장, private 칸에 값 넣기.
// 붙이는 곳: 어디에도 붙이지 않는다. 다른 에디터 스크립트에서 EditorAssetUtility.함수이름(...)으로 부른다.
//
// "Editor" 폴더 안의 스크립트는 게임 빌드에 들어가지 않는다 (용량 0).
// =============================================================================
using UnityEditor;
using UnityEngine;

public static class EditorAssetUtility
{
    /// <summary>
    /// "Assets/A/B/C" 같은 폴더가 없으면 위에서부터 차례로 만든다.
    /// </summary>
    public static void EnsureFolder(string folderPath)
    {
        if (AssetDatabase.IsValidFolder(folderPath))
        {
            return;
        }
        int lastSlash = folderPath.LastIndexOf('/');
        string parent = folderPath.Substring(0, lastSlash);
        string child = folderPath.Substring(lastSlash + 1);
        EnsureFolder(parent);
        AssetDatabase.CreateFolder(parent, child);
    }

    /// <summary>
    /// URP Lit 머티리얼을 만든다. 같은 이름이 이미 있으면 그대로 돌려준다 (손으로 바꾼 색을 지키기 위해).
    /// smoothness: 0이면 완전 무광, 1이면 거울처럼 반짝. 점토·천 느낌은 0.1 안팎.
    /// baseMap: 무늬 텍스처 (없으면 null). 텍스처는 회색조라서 color가 위에 덧칠된다.
    /// </summary>
    public static Material CreateOrLoadLitMaterial(string folder, string name, Color color, float smoothness, Texture2D baseMap)
    {
        EnsureFolder(folder);
        string path = folder + "/" + name + ".mat";
        Material material = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (material != null)
        {
            return material;
        }

        material = new Material(Shader.Find("Universal Render Pipeline/Lit"));
        material.SetColor("_BaseColor", color);
        material.SetFloat("_Smoothness", smoothness);
        if (baseMap != null)
        {
            material.SetTexture("_BaseMap", baseMap);
        }
        // 같은 머티리얼을 쓰는 물체가 많을 때(풀, 돌) GPU가 한 번에 그릴 수 있게 켜 둔다.
        material.enableInstancing = true;
        AssetDatabase.CreateAsset(material, path);
        return material;
    }

    // 사진 질감(CC0)이 들어 있는 폴더. 질감 하나 = 폴더 하나 (albedo.jpg, normal.jpg, ao.jpg)
    public const string PhotoTextureFolder = "Assets/_Project/Art/Textures/Regions";

    /// <summary>
    /// 사진 질감을 입힌 URP Lit 머티리얼. 같은 이름이 이미 있으면 그대로 돌려준다.
    /// textureSet: Art/Textures/Regions 아래 폴더 이름 (예: "granite").
    /// tint: 사진 색 위에 곱해지는 색. 흰색이면 사진 색 그대로, 회색이면 어둡게, 푸른 회색이면 차갑게.
    /// tiling: 텍스처 반복 횟수. 땅은 UV가 4m에 1이라 1이면 4m마다 한 번 반복된다.
    /// normalStrength: 울퉁불퉁함의 세기 (1 = 사진 그대로).
    /// </summary>
    public static Material CreateOrLoadPhotoMaterial(string folder, string name, string textureSet, Color tint,
        float smoothness, float tiling, float normalStrength)
    {
        EnsureFolder(folder);
        string path = folder + "/" + name + ".mat";
        Material material = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (material != null)
        {
            return material;
        }

        string setFolder = PhotoTextureFolder + "/" + textureSet + "/";
        Texture2D albedo = AssetDatabase.LoadAssetAtPath<Texture2D>(setFolder + "albedo.jpg");
        Texture2D normal = AssetDatabase.LoadAssetAtPath<Texture2D>(setFolder + "normal.jpg");
        Texture2D occlusion = AssetDatabase.LoadAssetAtPath<Texture2D>(setFolder + "ao.jpg");
        if (albedo == null)
        {
            Debug.LogWarning("[EditorAssetUtility] 사진 질감을 찾지 못했습니다: " + setFolder + "albedo.jpg  (색만 칠합니다)");
        }

        material = new Material(Shader.Find("Universal Render Pipeline/Lit"));
        material.SetColor("_BaseColor", tint);
        material.SetFloat("_Smoothness", smoothness);
        if (albedo != null)
        {
            material.SetTexture("_BaseMap", albedo);
        }
        if (normal != null)
        {
            material.SetTexture("_BumpMap", normal);
            material.SetFloat("_BumpScale", normalStrength);
            material.EnableKeyword("_NORMALMAP"); // 노멀맵을 쓰겠다고 셰이더에 알려야 실제로 반영된다
        }
        if (occlusion != null)
        {
            material.SetTexture("_OcclusionMap", occlusion);
            material.SetFloat("_OcclusionStrength", 0.8f);
            material.EnableKeyword("_OCCLUSIONMAP");
        }
        // URP Lit은 색·노멀·그늘 텍스처가 반복 횟수(_BaseMap의 Tiling)를 같이 쓴다.
        material.SetTextureScale("_BaseMap", new Vector2(tiling, tiling));
        material.enableInstancing = true;
        AssetDatabase.CreateAsset(material, path);
        return material;
    }

    /// <summary>
    /// 글자·문장(紋章)처럼 투명한 부분이 있는 텍스처용 머티리얼. 알파 잘라내기(Alpha Clip)를 쓴다.
    /// 반투명(Transparent)보다 알파 잘라내기가 훨씬 싸고, 그림자도 모양대로 생긴다.
    /// </summary>
    public static Material CreateOrLoadCutoutMaterial(string folder, string name, Texture2D baseMap)
    {
        EnsureFolder(folder);
        string path = folder + "/" + name + ".mat";
        Material material = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (material != null)
        {
            return material;
        }

        material = new Material(Shader.Find("Universal Render Pipeline/Lit"));
        material.SetColor("_BaseColor", Color.white);
        material.SetTexture("_BaseMap", baseMap);
        material.SetFloat("_Smoothness", 0.1f);
        material.SetFloat("_AlphaClip", 1f);
        material.SetFloat("_Cutoff", 0.5f);
        material.EnableKeyword("_ALPHATEST_ON");
        material.enableInstancing = true;
        AssetDatabase.CreateAsset(material, path);
        return material;
    }

    /// <summary>
    /// 코드로 만든 메시를 .asset 파일로 저장한다.
    /// 같은 이름이 이미 있으면 그 파일의 내용을 새 모양으로 덮어쓴다.
    /// (파일 자체를 새로 만들면 그 파일을 쓰던 씬의 연결이 끊기므로, 내용만 바꿔 연결을 지킨다)
    /// </summary>
    public static Mesh SaveOrLoadMesh(string folder, Mesh mesh)
    {
        EnsureFolder(folder);
        string path = folder + "/" + mesh.name + ".asset";
        Mesh existing = AssetDatabase.LoadAssetAtPath<Mesh>(path);
        if (existing != null)
        {
            EditorUtility.CopySerialized(mesh, existing);
            Object.DestroyImmediate(mesh);
            return existing;
        }
        AssetDatabase.CreateAsset(mesh, path);
        return mesh;
    }

    /// <summary>
    /// private [SerializeField] 칸은 코드 밖에서 직접 넣을 수 없어서,
    /// Inspector가 쓰는 방식(SerializedObject)으로 값을 넣는다. 칸 이름은 스크립트의 변수 이름과 같아야 한다.
    /// </summary>
    public static void SetReference(Object component, string fieldName, Object value)
    {
        SerializedObject serialized = new SerializedObject(component);
        SerializedProperty property = serialized.FindProperty(fieldName);
        if (property == null)
        {
            Debug.LogError("[EditorAssetUtility] " + component.GetType().Name + "에 " + fieldName + " 칸이 없습니다. 변수 이름이 바뀌었는지 확인하세요.");
            return;
        }
        property.objectReferenceValue = value;
        serialized.ApplyModifiedPropertiesWithoutUndo();
    }

    /// <summary>
    /// private [SerializeField] 배열 칸에 여러 개의 연결을 넣는다. (SetReference의 배열판)
    /// </summary>
    public static void SetReferenceArray<T>(Object component, string fieldName, T[] values) where T : Object
    {
        SerializedObject serialized = new SerializedObject(component);
        SerializedProperty property = serialized.FindProperty(fieldName);
        if (property == null || !property.isArray)
        {
            Debug.LogError("[EditorAssetUtility] " + component.GetType().Name + "에 " + fieldName + " 배열 칸이 없습니다. 변수 이름이 바뀌었는지 확인하세요.");
            return;
        }
        property.arraySize = values.Length;
        for (int i = 0; i < values.Length; i++)
        {
            property.GetArrayElementAtIndex(i).objectReferenceValue = values[i];
        }
        serialized.ApplyModifiedPropertiesWithoutUndo();
    }
}
