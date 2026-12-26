// =============================================================================
// RemoteLanternView.cs
// 역할: 다른 사람 대원(네트워크 대원)의 랜턴을 그 사람의 상태대로 보여 준다.
//       랜턴을 손에 들었으면(장비) 배낭 고리의 랜턴을 왼손으로 옮기고, 어두운 지역이면 작은 불빛을 켠다.
//       넣어 두었으면(맨손, 기본) 랜턴을 배낭 고리에 다시 걸고 불빛을 끈다. 쓰러지면 랜턴은 꺼진 채 배낭에 남는다.
//       랜턴을 들어 올리면(오른쪽 클릭, 빛먹이 쫓기) 그 대원의 왼팔도 머리 위로 든다.
//       (사용자 결정 2026-12-12: 랜턴은 장비, 기본 맨손. 예전에는 남에게 랜턴이 늘 배낭에 달려 보였다)
// 붙이는 곳: 네트워크 대원 프리팹의 "Visual" 오브젝트 (NetworkSetupBuilder가 붙이고 칸을 채운다).
//            내 대원의 Visual은 꺼져 있어서 이 스크립트도 돌지 않는다 (내 화면은 1인칭 랜턴 LanternRaise가 맡는다).
//
// 심리전: 랜턴을 넣고 어둠 속을 걸으면 남에게 불빛이 안 보인다. 몰래 움직일지, 밝혀 줄지 고르는 순간이 생긴다.
// 성능: 매 프레임 bool 두세 개만 비교하고, 바뀐 프레임에만 랜턴을 옮기고 불빛을 켠다.
//       불빛은 그림자 없는 점 조명 하나 (CLAUDE.md 1번). 깜빡임 없음 (CLAUDE.md 11번).
// =============================================================================
using UnityEngine;

// 팔다리 움직임(0)과 행동 자세(50)가 팔을 놓은 뒤에, 랜턴을 들어 올린 팔을 덮어쓴다.
[DefaultExecutionOrder(60)]
public class RemoteLanternView : MonoBehaviour
{
    [Header("연결 (만들기 도구가 채움)")]
    [SerializeField, Tooltip("배낭의 랜턴 고리 (Backpack/LanternHook). 랜턴 모양이 이 아래에 있다")]
    private Transform lanternHook;

    [SerializeField, Tooltip("랜턴을 들 팔 (LeftArm). 손에 들면 고리를 이 팔 아래로 옮긴다")]
    private Transform holdingArm;

    [SerializeField, Tooltip("손에 든 랜턴의 불빛 (그림자 없는 Point Light, 처음엔 꺼 둠)")]
    private Light lanternLight;

    [Header("자리")]
    [SerializeField, Tooltip("팔 기준 손잡이 자리 (미터). 장갑(약 -0.66) 바로 아래에서 랜턴이 늘어진다")]
    private Vector3 handHookPosition = new Vector3(0f, -0.72f, 0.04f);

    [SerializeField, Tooltip("랜턴을 들어 올릴 때(오른쪽 클릭) 팔을 앞·위로 드는 각도 (도). 150이면 머리 위 앞")]
    private float raisedArmAngle = 150f;

    [SerializeField, Tooltip("팔을 들고 내리는 빠르기 (초당 0→1)")]
    private float raiseSpeed = 4f;

    private MonsterNetworkChannel channel;
    private float raise01;   // 0 = 내림, 1 = 다 들어 올림
    private NetworkCrewAvatar avatar;

    // 배낭 고리의 원래 자리 (다시 걸 때 되돌린다)
    private Transform packParent;
    private Vector3 packLocalPosition;
    private Quaternion packLocalRotation;

    private bool shownHeld;
    private bool shownLit;

    private void Start()
    {
        // 시작할 때 한 번만 찾는다 (매 프레임 찾지 않는다)
        channel = GetComponentInParent<MonsterNetworkChannel>();
        avatar = GetComponentInParent<NetworkCrewAvatar>();
        if (lanternHook == null || holdingArm == null)
        {
            enabled = false;
            return;
        }
        packParent = lanternHook.parent;
        packLocalPosition = lanternHook.localPosition;
        packLocalRotation = lanternHook.localRotation;
        if (lanternLight != null)
        {
            lanternLight.enabled = false;
        }
    }

    private void Update()
    {
        bool downed = avatar != null && avatar.IsDowned;
        bool held = channel != null && channel.IsSpawned && channel.IsLanternHeld && !downed;
        if (held != shownHeld)
        {
            shownHeld = held;
            MoveLantern(held);
        }
        // 불빛은 손에 들었고 지금 지역이 어두울 때만 (밝은 곳에서는 켜도 안 보이고 비용만 든다)
        bool lit = held && RegionLookSwitcher.LanternNeeded;
        if (lit != shownLit && lanternLight != null)
        {
            shownLit = lit;
            lanternLight.enabled = lit;
        }
    }

    // 남이 랜턴을 들어 올리면(빛먹이 쫓기) 그 대원의 왼팔도 머리 위로 든다. 뒤에서 봐도 "비춰 주는 중"이 보이게.
    private void LateUpdate()
    {
        bool raised = shownHeld && channel != null && channel.IsSpawned && channel.IsLanternRaised;
        raise01 = Mathf.MoveTowards(raise01, raised ? 1f : 0f, raiseSpeed * Time.deltaTime);
        if (raise01 <= 0f)
        {
            return; // 들지 않았으면 팔은 걷기 동작 그대로 (비용 0)
        }
        float w = Mathf.SmoothStep(0f, 1f, raise01);
        holdingArm.localRotation = Quaternion.Slerp(holdingArm.localRotation, Quaternion.Euler(-raisedArmAngle, 0f, -10f), w);
    }

    // 손에 들면 고리를 팔 끝으로, 넣으면 배낭으로. 흔들림(CharacterSecondaryMotion)은 고리의 부모를 기준으로 계산해서
    // 부모가 바뀌어도 그대로 늘 땅 쪽으로 늘어지며 흔들린다.
    private void MoveLantern(bool held)
    {
        if (held)
        {
            lanternHook.SetParent(holdingArm, false);
            lanternHook.localPosition = handHookPosition;
            lanternHook.localRotation = Quaternion.identity;
        }
        else
        {
            lanternHook.SetParent(packParent, false);
            lanternHook.localPosition = packLocalPosition;
            lanternHook.localRotation = packLocalRotation;
        }
    }
}
