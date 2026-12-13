// =============================================================================
// FirstPersonBodyHider.cs
// 역할: 1인칭에서 내 눈 앞을 가릴 수 있는 내 캐릭터 조각을 화면에서 숨긴다. 숨긴 조각도 그림자는 계속 드리운다.
//       두 무리로 나눠 다룬다.
//         1) 늘 숨기는 조각 (hiddenParts): 머리·가면, 팔, 배낭, 목도리. 카메라가 머리 속에 있어서 보이면 화면을 가린다.
//            손은 카메라에 붙은 FirstPersonHands가 대신 보여 준다.
//         2) 몸통 (torsoRoot 아래 나머지: 몸통, 허리띠, 주머니, 어깨끈, 덧댄 천): 평소에는 보인다.
//            아래를 내려다보면 배·허리띠·다리·장화가 이어져 "내 몸"으로 보인다.
//            사다리, 올가미 매달림, 쓰러지는 중에만 숨긴다. 이때는 몸통이 카메라 앞으로 튀어나와 시야를 가리기 때문이다.
//            상자 열기·줍기 같은 행동 중에는 1인칭에서 몸을 숙이지 않게 한다 (CharacterActionPose.KeepUpright).
//            테스트 지적 (2026-12-12): 숙인 몸·배낭과 그 그림자가 상자 위로 드리워져 "1인칭인데 몸이 보인다".
//       테스트 지적 (2026-12-13, 두 번째): "아직 1인칭에서 배가 너무 튀어나와 보여. 완전 아래를 바라봐야 조금 보일 정도로".
//       그래서 1인칭에서는 몸통 진짜 조각을 그림자 전용으로 돌리고, 앞뒤 두께만 slimDepth배로 줄인 복사본을 보여 준다.
//       그림자는 진짜 몸 모양 그대로라 남이 보는 모습·땅 그림자는 바뀌지 않는다. 각도별로 배가 화면에 얼마나 들어오는지는
//       FirstPersonLookMath.BellyScreenFraction + FirstPersonLookMathTests가 지킨다 (앞~70도: 0, 끝까지 내려다볼 때: 15% 아래).
//       테스트 지적 (2026-12-12): "다시 살아난 뒤 내 모습을 보면 다리밖에 없다". 예전에는 윗몸을 통째로 숨겨서
//       아래를 보면 장화와 다리만 허공에 떠 보였다. 그래서 몸통은 평소에 보이게 바꿨다.
// 붙이는 곳: 내가 조종하는 플레이어 아래 "Visual" 오브젝트. (TestMapBuilder가 붙인다)
//            다른 사람 캐릭터(NetworkCrewAvatar 프리팹)에는 붙이지 않는다. 남에게는 전체 모습이 보여야 하니까.
//
// 성능: 조각 목록은 시작할 때 한 번만 모은다. 매 프레임은 bool 몇 개만 보고, 상태가 바뀐 프레임에만 렌더러를 바꾼다.
//       개발용 3인칭 보기(F1, PlayerCameraController)와 쓰러져 몸이 땅에 남을 때(CrewGhostForm) SetHidden을 부른다.
// =============================================================================
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

public class FirstPersonBodyHider : MonoBehaviour
{
    [SerializeField, Tooltip("1인칭에서 늘 숨길 조각들 (자식까지 모두). 예: Head, LeftArm, RightArm, Backpack, Scarf")]
    private Transform[] hiddenParts;

    [SerializeField, Tooltip("몸통 묶음 (UpperBody). 위 조각을 뺀 나머지(몸통·허리띠·주머니·끈)는 평소에 보이고, 몸을 숙일 때만 숨긴다")]
    private Transform torsoRoot;

    [SerializeField, Tooltip("1인칭에서 몸통을 앞뒤로 얇게 보여 줄지 (기능 스위치). 끄면 진짜 몸통을 그대로 보여 준다")]
    private bool useSlimFirstPersonTorso = true;

    [SerializeField, Range(0.3f, 1f), Tooltip("1인칭에서 보이는 몸통의 앞뒤 두께 배율. 작을수록 내려다볼 때 배가 덜 보인다. 바꾸면 FirstPersonLookMathTests의 SlimDepth도 같이 바꾼다")]
    private float slimDepth = 0.5f;

    // 늘 숨기는 조각과 원래 그림자 설정
    private Renderer[] alwaysRenderers;
    private ShadowCastingMode[] alwaysModes;
    // 몸을 숙일 때만 숨기는 몸통 조각과 원래 그림자 설정
    private Renderer[] torsoRenderers;
    private ShadowCastingMode[] torsoModes;

    private bool isHidden;        // 1인칭 숨김이 켜져 있는지 (false = 3인칭 보기·땅에 남은 몸처럼 다 보임)
    private bool torsoHidden;     // 몸통을 지금 숨기고 있는지
    // 1인칭 전용 얇은 몸통 복사본 (그림자 없음). 없으면 null
    private Renderer[] slimRenderers;
    private Renderer[] slimSources; // 복사본마다 원본 (같은 순서). 대원 색이 나중에 바뀌면 따라간다

    // 몸을 숙이는지 알아보려고 읽는 상태 (시작할 때 한 번 찾는다. 없으면 null)
    private PlayerMovement movement;
    private PlayerHealth health;
    private CharacterActionPose actionPose;

    private void Start()
    {
        // 시작할 때 한 번만 모은다. 여기서의 List·배열 할당은 한 번뿐이라 괜찮다.
        List<Renderer> always = new List<Renderer>();
        for (int i = 0; i < hiddenParts.Length; i++)
        {
            if (hiddenParts[i] != null)
            {
                always.AddRange(hiddenParts[i].GetComponentsInChildren<Renderer>(true));
            }
        }
        List<Renderer> torso = new List<Renderer>();
        if (torsoRoot != null)
        {
            Renderer[] all = torsoRoot.GetComponentsInChildren<Renderer>(true);
            for (int i = 0; i < all.Length; i++)
            {
                if (!always.Contains(all[i]))
                {
                    torso.Add(all[i]);
                }
            }
        }
        alwaysRenderers = always.ToArray();
        torsoRenderers = torso.ToArray();
        alwaysModes = ReadModes(alwaysRenderers);
        torsoModes = ReadModes(torsoRenderers);
        if (useSlimFirstPersonTorso && torsoRoot != null)
        {
            slimRenderers = BuildSlimCopies(torsoRoot, torsoRenderers, slimDepth, out slimSources);
        }

        movement = GetComponentInParent<PlayerMovement>();
        health = GetComponentInParent<PlayerHealth>();
        // 행동 자세는 보상 시스템 만들기 도구가 Visual에 붙인다 (없을 수도 있다)
        actionPose = movement != null ? movement.GetComponentInChildren<CharacterActionPose>(true) : null;

        SetHidden(true);
    }

    private void LateUpdate()
    {
        if (!isHidden)
        {
            return; // 다 보이는 중 (3인칭 보기, 땅에 남은 몸)
        }
        // 행동 자세(상자 열기 등)는 1인칭에서 몸을 숙이지 않으므로(CharacterActionPose.KeepUpright) 몸통을 숨기지 않는다.
        bool bending = (movement != null && (movement.IsHeld || movement.IsClimbing))
                       || (health != null && health.IsDead);
        if (bending != torsoHidden)
        {
            torsoHidden = bending;
            ApplyTorso();
        }
        SyncSlimMaterials();
    }

    /// <summary>
    /// true: 1인칭처럼 숨기고 그림자만 남긴다. false: 원래대로 다 보인다 (개발용 3인칭 보기, 땅에 남은 몸).
    /// </summary>
    public void SetHidden(bool hide)
    {
        if (alwaysRenderers == null || hide == isHidden)
        {
            return;
        }
        isHidden = hide;
        Apply(alwaysRenderers, alwaysModes, hide);
        // 1인칭이면 행동할 때 몸을 숙이지 않는다 (숙인 몸·배낭과 그 그림자가 1인칭 화면에 "내 몸"처럼 보였다).
        // 개발용 3인칭 보기(F1)에서는 원래대로 숙인다.
        if (actionPose != null)
        {
            actionPose.KeepUpright = hide;
        }
        // 1인칭으로 돌아올 때 몸통은 일단 보이게 두고, 숙이는 중이면 다음 LateUpdate가 다시 숨긴다.
        torsoHidden = false;
        ApplyTorso();
    }

    // 몸통 상태를 지금 값(isHidden, torsoHidden)에 맞춘다.
    //   1인칭 + 얇은 복사본 있음: 진짜 몸통은 그림자만, 얇은 복사본이 보인다 (숙일 때는 복사본도 끈다)
    //   1인칭 + 복사본 없음(스위치 끔): 예전처럼 진짜 몸통을 보이다가 숙일 때만 숨긴다
    //   3인칭 보기·땅에 남은 몸: 진짜 몸통이 다 보이고 복사본은 끈다
    private void ApplyTorso()
    {
        bool hasSlim = slimRenderers != null && slimRenderers.Length > 0;
        bool hideReal = isHidden && (hasSlim || torsoHidden);
        Apply(torsoRenderers, torsoModes, hideReal);
        if (hasSlim)
        {
            bool showSlim = isHidden && !torsoHidden;
            for (int r = 0; r < slimRenderers.Length; r++)
            {
                slimRenderers[r].enabled = showSlim;
            }
        }
    }

    // 대원 생김새(CrewAppearance.ApplyLook)는 시작 뒤에 옷 머티리얼을 갈아 끼울 수 있다. 복사본도 같은 옷을 입게 맞춘다.
    // sharedMaterial 읽기·비교는 메모리를 새로 잡지 않아 매 프레임 해도 괜찮다 (조각 10개 안팎).
    private void SyncSlimMaterials()
    {
        if (slimRenderers == null)
        {
            return;
        }
        for (int r = 0; r < slimRenderers.Length; r++)
        {
            if (slimRenderers[r].sharedMaterial != slimSources[r].sharedMaterial)
            {
                slimRenderers[r].sharedMaterials = slimSources[r].sharedMaterials;
            }
        }
    }

    // 몸통 조각마다 모양(메시·재질)만 복사해, 앞뒤(z)만 depth배로 줄인 묶음 아래에 같은 자리로 둔다.
    // 묶음이 torsoRoot의 자식이라 숨쉬기·몸 기울임을 그대로 따라간다. 시작할 때 한 번만 만든다 (내 대원에만 있다).
    private static Renderer[] BuildSlimCopies(Transform torsoRoot, Renderer[] sources, float depth, out Renderer[] usedSources)
    {
        List<Renderer> used = new List<Renderer>();
        Transform slimRoot = new GameObject("FirstPersonSlimTorso").transform;
        slimRoot.SetParent(torsoRoot, false);
        slimRoot.localScale = new Vector3(1f, 1f, depth);
        List<Renderer> copies = new List<Renderer>();
        Vector3 rootScale = torsoRoot.lossyScale;
        for (int i = 0; i < sources.Length; i++)
        {
            MeshRenderer source = sources[i] as MeshRenderer;
            MeshFilter filter = source != null ? source.GetComponent<MeshFilter>() : null;
            if (filter == null || filter.sharedMesh == null)
            {
                continue; // 메시 필터가 없는 렌더러는 복사하지 않는다 (진짜가 그대로 쓰인다)
            }
            Transform from = source.transform;
            GameObject copy = new GameObject(from.name + "_FirstPerson");
            copy.layer = source.gameObject.layer;
            copy.transform.SetParent(slimRoot, false);
            // torsoRoot 기준의 자리·방향·크기를 그대로 옮긴다 (묶음의 z 배율만 더해진다)
            copy.transform.localPosition = torsoRoot.InverseTransformPoint(from.position);
            copy.transform.localRotation = Quaternion.Inverse(torsoRoot.rotation) * from.rotation;
            Vector3 lossy = from.lossyScale;
            copy.transform.localScale = new Vector3(lossy.x / rootScale.x, lossy.y / rootScale.y, lossy.z / rootScale.z);
            copy.AddComponent<MeshFilter>().sharedMesh = filter.sharedMesh;
            MeshRenderer renderer = copy.AddComponent<MeshRenderer>();
            renderer.sharedMaterials = source.sharedMaterials;
            renderer.shadowCastingMode = ShadowCastingMode.Off; // 그림자는 진짜 몸통이 그린다
            copies.Add(renderer);
            used.Add(source);
        }
        usedSources = used.ToArray();
        return copies.ToArray();
    }

    private static ShadowCastingMode[] ReadModes(Renderer[] renderers)
    {
        ShadowCastingMode[] modes = new ShadowCastingMode[renderers.Length];
        for (int r = 0; r < renderers.Length; r++)
        {
            modes[r] = renderers[r].shadowCastingMode;
        }
        return modes;
    }

    private static void Apply(Renderer[] renderers, ShadowCastingMode[] modes, bool hide)
    {
        for (int r = 0; r < renderers.Length; r++)
        {
            Renderer renderer = renderers[r];
            if (modes[r] == ShadowCastingMode.Off)
            {
                // 원래 그림자도 안 그리던 작은 조각(끈, 무늬)은 아예 끈다. 그리는 비용이 0이 된다.
                renderer.enabled = !hide;
            }
            else
            {
                // ShadowsOnly: 화면에는 안 보이고 그림자만 그린다.
                renderer.shadowCastingMode = hide ? ShadowCastingMode.ShadowsOnly : modes[r];
            }
        }
    }
}
