// =============================================================================
// LanternRaise.cs
// 역할: 손에 든 랜턴. 오른쪽 마우스 버튼(게임패드 왼쪽 트리거)을 누르고 있는 동안 랜턴을 머리 위로 들어 올린다.
//       들어 올리면 불빛이 넓어지고 빛먹이 떼가 물러난다. 대신 걸음이 느려진다 (한 명이 비춰 주는 협력).
//       빛먹이에게 닿으면 불이 잠깐 꺼진다 (몇 초 뒤 저절로 다시 켜진다).
// 붙이는 곳: 플레이어 오브젝트 (몬스터 시스템 만들기 도구가 붙인다). 랜턴 모양은 카메라 자식 "HeldLantern".
//
// 멀티: "들어 올렸는지"는 숨길 정보가 아니라서 내 통로(MonsterNetworkChannel)가 모두에게 알린다.
//       방장 PC의 빛먹이 두뇌가 그 값을 보고 물러날지 정한다. 이 스크립트는 판단하지 않는다.
// 성능: 키 입력은 미리 만든 InputAction 하나를 읽는다. 매 프레임 할당 없음. 그림자 없는 점 조명 하나.
// 눈 보호 (CLAUDE.md 11번): 불빛 세기는 천천히 바뀌고, 깜빡임·일렁임은 넣지 않는다.
// =============================================================================
using System;
using UnityEngine;
using UnityEngine.InputSystem;

public class LanternRaise : MonoBehaviour
{
    [Header("연결 (만들기 도구가 채움)")]
    [SerializeField, Tooltip("화면 아래에 보이는 랜턴 모양 (카메라 자식)")]
    private Transform heldLantern;

    [SerializeField, Tooltip("랜턴 불빛 (Point Light, 그림자 없음)")]
    private Light lanternLight;

    [SerializeField, Tooltip("불꽃 모양 (불이 꺼지면 숨긴다)")]
    private Renderer flameRenderer;

    [SerializeField, Tooltip("동굴·던전에서 켜지는 지역 랜턴 불빛 (있으면). 불이 꺼질 때 같이 끈다")]
    private CrewLantern regionLantern;

    [SerializeField, Tooltip("1인칭 손 (있으면). 어두운 지역에서는 왼손에 든 랜턴이 보이므로, 이 랜턴 모양은 숨기고 왼손을 들어 올린다")]
    private FirstPersonHands hands;

    [SerializeField, Tooltip("느려지게 할 이동 스크립트")]
    private PlayerMovement movement;

    [SerializeField, Tooltip("쓰러졌을 때 들기를 막으려고 읽는 체력")]
    private PlayerHealth health;

    [Header("자세")]
    [SerializeField, Tooltip("평소 랜턴 자리 (카메라 기준: 오른쪽 아래)")]
    private Vector3 loweredOffset = new Vector3(0.3f, -0.38f, 0.55f);

    [SerializeField, Tooltip("들어 올린 랜턴 자리 (카메라 기준: 머리 위 앞)")]
    private Vector3 raisedOffset = new Vector3(0.12f, 0.16f, 0.62f);

    [SerializeField, Tooltip("올리고 내리는 빠르기")]
    private float raiseSharpness = 10f;

    [Header("불빛")]
    [SerializeField, Tooltip("평소 불빛 세기")]
    private float baseIntensity = 1.6f;

    [SerializeField, Tooltip("평소 불빛이 닿는 거리 (미터)")]
    private float baseRange = 7f;

    [SerializeField, Tooltip("들어 올렸을 때 불빛 세기")]
    private float raisedIntensity = 2.4f;

    [SerializeField, Tooltip("들어 올렸을 때 불빛이 닿는 거리 (미터)")]
    private float raisedRange = 11f;

    [SerializeField, Range(0.3f, 1f), Tooltip("들어 올린 동안 걷는 속도 배율. 0.65 = 65%")]
    private float raisedSpeedMultiplier = 0.65f;

    /// <summary>들어 올렸는지 바뀔 때 (true = 들어 올림). 내 통로가 듣고 다른 사람에게 알린다.</summary>
    public event Action<bool> RaisedChanged;

    /// <summary>불이 꺼지거나(false) 다시 켜질 때(true). 안내 글자가 듣는다.</summary>
    public event Action<bool> LitChanged;

    public bool IsRaised { get; private set; }
    public bool IsLit => Time.time >= snuffedUntil;

    private InputAction raiseAction;
    private Renderer[] viewModelRenderers;   // 랜턴 모양 + 쥔 손 (개발용 3인칭 보기에서 숨긴다)
    private bool viewModelHidden;
    private float raise01;          // 0 = 내림, 1 = 다 올림 (모양이 부드럽게 따라간다)
    private float snuffedUntil;
    private bool wasLit = true;

    private void Awake()
    {
        // 프로젝트 입력 설정에 "랜턴 들기"가 없어서 여기서 만든다. 키 바꾸기 기능에 넣는 일은 LATER.md에 적었다.
        raiseAction = new InputAction("LanternRaise", InputActionType.Button);
        raiseAction.AddBinding("<Mouse>/rightButton");
        raiseAction.AddBinding("<Gamepad>/leftTrigger");
    }

    private void OnEnable()
    {
        raiseAction.Enable();
    }

    private void OnDisable()
    {
        raiseAction.Disable();
        SetRaised(false);
    }

    /// <summary>
    /// 화면 앞 랜턴 모양(쥔 손 포함)을 숨기거나 다시 보인다. 개발용 3인칭 보기(F1)가 부른다.
    /// 오브젝트를 끄지 않고 그림만 끈다: 불빛(Point Light)은 그대로 비춰서 3인칭에서도 밝기가 같게 보인다.
    /// </summary>
    public void SetViewModelHidden(bool hidden)
    {
        if (heldLantern == null || hidden == viewModelHidden)
        {
            return;
        }
        viewModelHidden = hidden;
        if (viewModelRenderers == null)
        {
            viewModelRenderers = heldLantern.GetComponentsInChildren<Renderer>(true);
        }
        for (int i = 0; i < viewModelRenderers.Length; i++)
        {
            Renderer part = viewModelRenderers[i];
            // 불꽃은 불이 꺼졌을 때 따로 숨기므로, 다시 보일 때는 지금 불 상태를 따른다
            part.enabled = !hidden && (part != flameRenderer || IsLit);
        }
    }

    private void OnDestroy()
    {
        raiseAction.Dispose(); // 코드로 만든 입력은 직접 정리해야 한다
    }

    private void Update()
    {
        // 메뉴가 열려 있거나, 쓰러졌거나, 마우스가 잠기지 않았거나(창 밖 클릭), 불이 꺼졌으면 들 수 없다.
        bool canRaise = !GameplayInputGate.IsMenuOpen
                        && (health == null || !health.IsDead)
                        && Cursor.lockState == CursorLockMode.Locked
                        && IsLit;
        SetRaised(canRaise && raiseAction.IsPressed());

        float blend = 1f - Mathf.Exp(-raiseSharpness * Time.deltaTime);
        raise01 = Mathf.Lerp(raise01, IsRaised ? 1f : 0f, blend);
        // 어두운 지역에서는 1인칭 왼손이 랜턴을 든다. 랜턴이 두 개로 보이지 않게 이 모양은 숨기고 왼손을 올린다.
        bool handsHoldLantern = hands != null && RegionLookSwitcher.LanternNeeded;
        if (hands != null)
        {
            hands.SetLanternRaise(raise01);
        }
        if (heldLantern != null)
        {
            if (heldLantern.gameObject.activeSelf == handsHoldLantern)
            {
                heldLantern.gameObject.SetActive(!handsHoldLantern);
            }
            heldLantern.localPosition = Vector3.Lerp(loweredOffset, raisedOffset, raise01);
        }

        bool lit = IsLit;
        if (lit != wasLit)
        {
            wasLit = lit;
            if (flameRenderer != null)
            {
                flameRenderer.enabled = lit && !viewModelHidden;
            }
            if (regionLantern != null)
            {
                regionLantern.SetSnuffed(!lit);
            }
            LitChanged?.Invoke(lit);
        }
        if (lanternLight != null)
        {
            float targetIntensity = lit ? Mathf.Lerp(baseIntensity, raisedIntensity, raise01) : 0f;
            // 세기는 천천히 바뀐다 (번쩍 켜지거나 꺼지지 않게)
            lanternLight.intensity = Mathf.MoveTowards(lanternLight.intensity, targetIntensity, 6f * Time.deltaTime);
            lanternLight.range = Mathf.Lerp(baseRange, raisedRange, raise01);
            lanternLight.enabled = lanternLight.intensity > 0.01f;
        }
    }

    private void SetRaised(bool raised)
    {
        if (raised == IsRaised)
        {
            return;
        }
        IsRaised = raised;
        if (movement != null)
        {
            movement.SetToolSpeedMultiplier(raised ? raisedSpeedMultiplier : 1f);
        }
        RaisedChanged?.Invoke(raised);
    }

    /// <summary>빛먹이에게 닿아 불이 seconds초 동안 꺼진다. 서버가 정해서 보내 준 결과를 보여 주기만 한다.</summary>
    public void Snuff(float seconds)
    {
        snuffedUntil = Mathf.Max(snuffedUntil, Time.time + seconds);
    }
}
