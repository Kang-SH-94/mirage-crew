// =============================================================================
// BagPreviewStageBuilder.cs  (에디터 전용)
// 역할: 가방 창 "내 대원 모습"을 찍는 작은 무대를 맵 밖(아래 4000m)에 만든다.
//       대원 모형(생김새 4종을 바꿔 낄 수 있는 네트워크 대원과 같은 모형), 전용 카메라, 조명 두 개.
// 사용법: BagWindowBuilder가 가방 창을 만들 때 부른다.
//
// 왜 맵 밖인가: 게임 카메라가 닿지 않는 곳이라 따로 숨길 필요가 없고(지형 아래, 카메라 거리 밖), 맵 검사(겹침·지역 점검)는
//   맵 묶음(World) 안만 보므로 이 무대를 건드리지 않는다.
// 모형은 움직임 스크립트와 충돌을 모두 뺀다 (가면 고르기 CrewAppearance만 남김). 서 있는 자세 그대로 돌림판 위에 있다.
// 성능: 카메라는 꺼 둔 채로 만든다. 가방 창이 열렸을 때만 BagCharacterPreview가 켠다. 그림자는 찍지 않는다.
// =============================================================================
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

public static class BagPreviewStageBuilder
{
    // 맵 밖 무대 자리. 어느 지역 바닥·동굴보다 훨씬 아래 (게임 카메라 거리 밖)
    private static readonly Vector3 StagePosition = new Vector3(0f, -4000f, 0f);

    // 대원 키 2.2m를 세로 그림 한 칸에 담는 카메라 자리 (발밑 그림자까지 보이게 조금 위에서 내려다본다)
    // 계산: 세로 시야 27도에서 거리 5.8m면 발바닥이 그림 아래 약 10%, 후드 꼭대기가 위 약 10% 자리에 온다 (위아래 여유가 같게).
    private static readonly Vector3 CameraOffset = new Vector3(0f, 1.2f, 5.8f);
    private static readonly Vector3 LookTarget = new Vector3(0f, 1.1f, 0f);
    private const float CameraFieldOfView = 27f;

    public struct Result
    {
        public Camera camera;
        public Transform turntable;
        public CrewAppearance appearance;
    }

    public static Result Build()
    {
        GameObject old = GameObject.Find("BagPreviewStage");
        if (old != null)
        {
            Object.DestroyImmediate(old); // 맵을 다시 만들 때 무대가 둘이 되지 않게
        }

        GameObject stage = new GameObject("BagPreviewStage");
        stage.transform.position = StagePosition;

        // 돌림판: 모형을 이 아래에 두고 돌린다. 발바닥이 무대 바닥(0)에 닿는다.
        GameObject turntable = new GameObject("Turntable");
        turntable.transform.SetParent(stage.transform, false);
        MaskCrewCharacterBuilder.BuildWithLooks(turntable.transform, MaskCrewCharacterBuilder.AllLooks(), 0f);
        GameObject model = turntable.transform.Find("Visual").gameObject;
        // 기대는 순서([RequireComponent])를 지켜 스크립트를 뺀다 (유령 모양 버그와 같은 이유: ComponentRemoval 참고)
        ComponentRemoval.RemoveScriptsExcept(model, script => script is CrewAppearance);
        Collider[] colliders = model.GetComponentsInChildren<Collider>(true);
        for (int i = 0; i < colliders.Length; i++)
        {
            Object.DestroyImmediate(colliders[i]);
        }
        // 배낭에 매단 랜턴 등에 불빛이 있으면 끈다 (미리보기 조명은 아래 두 개로만 맞춘다)
        Light[] modelLights = model.GetComponentsInChildren<Light>(true);
        for (int i = 0; i < modelLights.Length; i++)
        {
            modelLights[i].enabled = false;
        }
        Renderer[] renderers = model.GetComponentsInChildren<Renderer>(true);
        for (int i = 0; i < renderers.Length; i++)
        {
            renderers[i].shadowCastingMode = ShadowCastingMode.Off; // 미리보기는 그림자를 찍지 않는다 (가볍게)
        }

        // ---- 카메라: 배경을 투명하게 찍어서 가방 창의 그림 칸 위에 대원만 얹는다 ----
        GameObject cameraObject = new GameObject("BagPreviewCamera");
        cameraObject.transform.SetParent(stage.transform, false);
        cameraObject.transform.localPosition = CameraOffset;
        cameraObject.transform.LookAt(stage.transform.TransformPoint(LookTarget));
        Camera camera = cameraObject.AddComponent<Camera>();
        camera.clearFlags = CameraClearFlags.SolidColor;
        camera.backgroundColor = new Color(0f, 0f, 0f, 0f);
        camera.fieldOfView = CameraFieldOfView;
        camera.nearClipPlane = 0.3f;
        camera.farClipPlane = 15f; // 모형만 찍는다. 멀리 있는 맵은 어차피 닿지 않는다
        camera.allowHDR = false;
        camera.allowMSAA = false;
        camera.depth = -10f;
        camera.enabled = false; // 가방 창이 열릴 때만 켠다 (BagCharacterPreview)
        UniversalAdditionalCameraData cameraData = cameraObject.AddComponent<UniversalAdditionalCameraData>();
        cameraData.renderShadows = false;
        cameraData.renderPostProcessing = false; // 후처리를 켜면 투명 배경(알파)이 지워진다

        // ---- 조명: 해 질 녘 따뜻한 앞쪽 빛 + 푸른 옆 보조 빛. 그림자 없음, 범위는 무대 안만 ----
        // URP 점 조명은 거리 제곱으로 약해진다. 대원 몸 가운데까지 약 3.5m(제곱 12)라 세기를 15로 둬야 밝기 1쯤이 된다.
        // 어두운 지역(동굴·던전)은 해와 주변광이 꺼져 있어서, 미리보기 밝기는 이 두 조명이 거의 다 정한다.
        MakeLight(stage.transform, "KeyLight", new Vector3(1.6f, 2.8f, 2.6f), new Color(1f, 0.86f, 0.70f), 15f);
        MakeLight(stage.transform, "FillLight", new Vector3(-2.2f, 1.6f, 1.8f), new Color(0.70f, 0.76f, 0.92f), 4f);

        return new Result
        {
            camera = camera,
            turntable = turntable.transform,
            appearance = model.GetComponent<CrewAppearance>(),
        };
    }

    private static void MakeLight(Transform parent, string name, Vector3 localPosition, Color color, float intensity)
    {
        GameObject lightObject = new GameObject(name);
        lightObject.transform.SetParent(parent, false);
        lightObject.transform.localPosition = localPosition;
        Light light = lightObject.AddComponent<Light>();
        light.type = LightType.Point;
        light.color = color;
        light.intensity = intensity;
        light.range = 9f;
        light.shadows = LightShadows.None;
    }
}
