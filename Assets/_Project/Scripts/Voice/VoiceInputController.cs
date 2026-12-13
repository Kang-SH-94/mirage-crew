// =============================================================================
// VoiceInputController.cs
// 역할: 음성 관련 키를 듣는다.
//   - 누르고 말하기 키 (기본 V): 누르고 있는 동안 IsTalkKeyHeld = true
//   - 마이크 볼륨 키 (기본 [ 와 ]): 플레이 중에 마이크 크기를 5%씩 바로 바꾸고 저장한다.
// 붙이는 곳: 씬에 붙일 필요 없다. GameSettingsApplier가 게임 시작 때 같은 오브젝트에 붙인다.
//
// 키는 입력 설정(InputSystem_Actions)의 "Voice" 묶음에 있어서 옵션 메뉴의 "조작" 탭에서 바꿀 수 있다.
// Voice 묶음은 메뉴가 열려도 꺼지지 않는다 (메뉴를 보면서도 말할 수 있게).
// =============================================================================
using UnityEngine;
using UnityEngine.InputSystem;

public class VoiceInputController : MonoBehaviour
{
    [SerializeField, Range(0.01f, 0.5f), Tooltip("마이크 볼륨 키를 한 번 누를 때 바뀌는 양 (0.05 = 5%)")]
    private float microphoneVolumeStep = 0.05f;

    private InputActionMap voiceMap;
    private InputAction pushToTalkAction;
    private InputAction volumeDownAction;
    private InputAction volumeUpAction;

    private void Awake()
    {
        if (InputSystem.actions == null)
        {
            enabled = false;
            return;
        }
        // 입력 묶음과 키는 처음 한 번만 찾아 둔다 (매 프레임 찾으면 느리다).
        voiceMap = InputSystem.actions.FindActionMap("Voice");
        if (voiceMap == null)
        {
            Debug.LogWarning("[VoiceInputController] 입력 설정에 Voice 묶음이 없어 음성 키를 쓰지 않습니다.");
            enabled = false;
            return;
        }
        pushToTalkAction = voiceMap.FindAction("PushToTalk", true);
        volumeDownAction = voiceMap.FindAction("MicVolumeDown", true);
        volumeUpAction = voiceMap.FindAction("MicVolumeUp", true);
    }

    private void OnEnable()
    {
        voiceMap?.Enable(); // ?. : voiceMap이 null이 아닐 때만 부른다
    }

    private void Update()
    {
        // 결과는 VoiceChatState에 적어 둔다. 음성 도구와 화면은 그쪽만 보면 된다.
        VoiceChatState.IsTalkKeyHeld = pushToTalkAction.IsPressed();

        // 메뉴가 열려 있으면 볼륨 키는 무시한다. 메뉴 안의 "아직 적용 안 한 값"과 엇갈리지 않게.
        if (GameplayInputGate.IsMenuOpen)
        {
            return;
        }
        if (volumeUpAction.WasPressedThisFrame())
        {
            NudgeMicrophoneVolume(microphoneVolumeStep);
        }
        else if (volumeDownAction.WasPressedThisFrame())
        {
            NudgeMicrophoneVolume(-microphoneVolumeStep);
        }
    }

    // 키를 누를 때만 불린다 (매 프레임 아님). 그래서 설정 사본을 만들고 저장해도 괜찮다.
    private void NudgeMicrophoneVolume(float delta)
    {
        GameSettingsData changed = GameSettingsStore.Current.Clone();
        // 0.05 단위로 반올림해서 0.7500001 같은 값이 쌓이지 않게 한다.
        float volume = Mathf.Round((changed.microphoneVolume + delta) * 20f) / 20f;
        changed.microphoneVolume = Mathf.Clamp(volume, 0f, SettingsRules.MaxMicrophoneVolume);
        GameSettingsStore.Apply(changed);
        VoiceChatState.NotifyMicrophoneVolumeNudged(changed.microphoneVolume);
    }
}
