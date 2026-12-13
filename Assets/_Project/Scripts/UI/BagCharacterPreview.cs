// =============================================================================
// BagCharacterPreview.cs
// 역할: 가방 창 왼쪽의 "내 대원 모습". 맵 밖 먼 곳에 세워 둔 대원 모형을 전용 카메라로 찍어 그림(RawImage)에 보여 주고,
//       마우스로 끌면 모형을 좌우로 돌린다.
// 붙이는 곳: 가방 창의 캐릭터 그림(RawImage) 오브젝트 (가방 창 만들기 도구 BagWindowBuilder가 붙이고 연결한다).
//
// 왜 모형을 따로 두나: 1인칭에서는 내 머리·가면·배낭을 "그림자만" 그리게 바꿔 둬서(FirstPersonBodyHider)
//   진짜 내 몸을 찍으면 몸통과 다리만 보인다. 그래서 같은 생김새의 모형을 맵 밖(아래 수천 m)에 따로 세운다.
// 성능: 카메라는 가방 창이 열려 있을 때만 켠다. 그림(RenderTexture)은 처음 열 때 한 번 만들고 계속 다시 쓴다 (매번 만들면 메모리가 샌다).
// 멀티: 모형 생김새는 남들이 보는 내 모습과 같아야 해서, 네트워크 대원과 같은 규칙(접속 번호)으로 고른다 (NetworkCrewAvatar).
// =============================================================================
using Unity.Netcode;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

[RequireComponent(typeof(RawImage))]
public class BagCharacterPreview : MonoBehaviour, IDragHandler
{
    [Header("기능 스위치")]
    [SerializeField, Tooltip("끄면 캐릭터 미리보기 카메라를 켜지 않는다 (문제가 생기면 패치로 끌 수 있게)")]
    private bool previewEnabled = true;

    [Header("연결 (가방 창 만들기 도구가 채움)")]
    [SerializeField, Tooltip("모형만 찍는 전용 카메라 (맵 밖에 있다)")]
    private Camera previewCamera;

    [SerializeField, Tooltip("돌릴 모형의 뿌리 (발 밑 가운데가 기준)")]
    private Transform turntable;

    [SerializeField, Tooltip("모형의 생김새 바꾸기 (가면 모양·옷 색)")]
    private CrewAppearance appearance;

    [Header("조절")]
    [SerializeField, Tooltip("찍는 그림 가로 픽셀. 칸 크기의 1.6배쯤이면 큰 화면에서도 또렷하다")]
    private int textureWidth = 464;

    [SerializeField, Tooltip("찍는 그림 세로 픽셀")]
    private int textureHeight = 576;

    [SerializeField, Tooltip("마우스를 1픽셀 끌 때 도는 각도 (도)")]
    private float degreesPerPixel = 0.4f;

    [SerializeField, Tooltip("창을 열 때 모형이 보는 방향 (도). 0이면 정면, 조금 틀면 입체감이 난다")]
    private float startYaw = -18f;

    private RawImage targetImage;
    private RenderTexture renderTexture;

    private void Awake()
    {
        targetImage = GetComponent<RawImage>();
        if (previewCamera != null)
        {
            previewCamera.enabled = false; // 창이 열릴 때만 찍는다
        }
    }

    /// <summary>가방 창을 열고 닫을 때 부른다. 열려 있는 동안만 카메라가 돈다.</summary>
    public void SetShown(bool shown)
    {
        if (previewCamera == null || turntable == null)
        {
            return;
        }
        bool active = shown && previewEnabled;
        targetImage.enabled = active;
        if (!active)
        {
            previewCamera.enabled = false;
            return;
        }
        if (renderTexture == null)
        {
            // 배경을 투명하게 찍어서(알파 있는 형식) 가방 창 그림자 위에 대원만 얹는다
            renderTexture = new RenderTexture(textureWidth, textureHeight, 24, RenderTextureFormat.ARGB32);
            renderTexture.name = "BagCharacterPreview";
            previewCamera.targetTexture = renderTexture;
            targetImage.texture = renderTexture;
        }
        if (appearance != null)
        {
            appearance.ApplyLook(GetMyLookIndex());
        }
        turntable.localRotation = Quaternion.Euler(0f, startYaw, 0f);
        previewCamera.enabled = true;
    }

    public void OnDrag(PointerEventData eventData)
    {
        if (turntable != null)
        {
            // 오른쪽으로 끌면 모형이 오른쪽으로 돈다 (손으로 돌림판을 미는 느낌)
            turntable.Rotate(0f, -eventData.delta.x * degreesPerPixel, 0f, Space.Self);
        }
    }

    // 남들이 보는 내 모습과 같은 번호: 접속 중이면 내 접속 번호, 혼자 하기면 0번(혼자 하기 대원과 같은 녹슨 주황)
    private static int GetMyLookIndex()
    {
        NetworkManager network = NetworkManager.Singleton;
        if (network != null && network.IsListening)
        {
            return (int)(network.LocalClientId % 1000);
        }
        return 0;
    }

    private void OnDestroy()
    {
        if (renderTexture != null)
        {
            if (previewCamera != null)
            {
                previewCamera.targetTexture = null;
            }
            renderTexture.Release();
            Destroy(renderTexture);
        }
    }
}
