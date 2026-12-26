// =============================================================================
// GameSettingsTests.cs  (자동 테스트, 에디터 전용)
// 역할: 설정 파일 규칙(SettingsRules, GraphicsPresets)이 약속대로 되는지 자동으로 확인한다.
// 실행: Unity 메뉴 Window(창) → General(일반) → Test Runner(테스트 실행기) → EditMode 탭 → Run All(모두 실행)
//
// 확인하는 것: 저장 → 불러오기가 값을 그대로 지킨다, 깨진 파일·옛 파일·이상한 값에도 게임이 안전하게 시작한다,
//              프리셋을 고르면 세부 항목이 바뀌고 세부 항목을 바꾸면 "사용자 지정"이 된다.
// NeedsUnityEngine 표시: 저장 파일(JsonUtility)을 쓰는 테스트라 Unity Test Runner에서만 돈다 (PR 자동 검사에서는 빠짐).
// =============================================================================
using NUnit.Framework;

public class GameSettingsTests
{
    // ---------------------------------------------------------------- 저장과 불러오기

    [Test, Category("NeedsUnityEngine")] // JsonUtility는 Unity 안에서만 돈다
    public void SaveThenLoad_KeepsValues()
    {
        GameSettingsData original = SettingsRules.CreateDefault();
        original.frameRateCap = 144;
        original.vSync = true;
        original.windowMode = WindowModeOption.Windowed;
        original.resolutionWidth = 1600;
        original.resolutionHeight = 900;
        original.masterVolume = 0.5f;
        original.microphoneDevice = "USB Mic";
        original.voiceMode = VoiceModeOption.PushToTalk;
        original.language = 2;
        original.keyBindingOverrides = "{\"bindings\":[]}";

        GameSettingsData loaded = SettingsRules.FromJson(SettingsRules.ToJson(original));

        Assert.AreEqual(144, loaded.frameRateCap);
        Assert.IsTrue(loaded.vSync);
        Assert.AreEqual(WindowModeOption.Windowed, loaded.windowMode);
        Assert.AreEqual(1600, loaded.resolutionWidth);
        Assert.AreEqual(900, loaded.resolutionHeight);
        Assert.AreEqual(0.5f, loaded.masterVolume);
        Assert.AreEqual("USB Mic", loaded.microphoneDevice);
        Assert.AreEqual(VoiceModeOption.PushToTalk, loaded.voiceMode);
        Assert.AreEqual(2, loaded.language);
        Assert.AreEqual("{\"bindings\":[]}", loaded.keyBindingOverrides);
        Assert.AreEqual(SettingsRules.CurrentVersion, loaded.version);
    }

    [Test, Category("NeedsUnityEngine")] // JsonUtility는 Unity 안에서만 돈다
    public void SavedFile_HasVersionNumber()
    {
        string json = SettingsRules.ToJson(SettingsRules.CreateDefault());
        StringAssert.Contains("\"version\": " + SettingsRules.CurrentVersion, json);
    }

    [Test, Category("NeedsUnityEngine")] // JsonUtility는 Unity 안에서만 돈다
    public void EmptyOrBrokenFile_StartsWithDefaults()
    {
        GameSettingsData defaults = SettingsRules.CreateDefault();

        Assert.AreEqual(defaults.frameRateCap, SettingsRules.FromJson(null).frameRateCap);
        Assert.AreEqual(defaults.frameRateCap, SettingsRules.FromJson("").frameRateCap);
        Assert.AreEqual(defaults.frameRateCap, SettingsRules.FromJson("이건 JSON이 아니다 {{{").frameRateCap);
    }

    [Test, Category("NeedsUnityEngine")] // JsonUtility는 Unity 안에서만 돈다
    public void OldFileWithoutNewFields_KeepsOldValuesAndFillsDefaults()
    {
        // 버전 칸도 없고 설정 두 개만 있는 아주 옛 파일
        GameSettingsData loaded = SettingsRules.FromJson("{\"cameraShake\": false, \"frameRateCap\": 30}");

        Assert.IsFalse(loaded.cameraShake, "파일에 있던 값은 지킨다");
        Assert.AreEqual(30, loaded.frameRateCap);
        Assert.AreEqual(1f, loaded.masterVolume, "파일에 없던 값은 기본값");
        Assert.AreEqual(SettingsRules.CurrentVersion, loaded.version, "불러오면 현재 버전이 된다");
    }

    // ---------------------------------------------------------------- 이상한 값 고치기

    [Test, Category("NeedsUnityEngine")] // JsonUtility는 Unity 안에서만 돈다
    public void OutOfRangeValues_AreFixed()
    {
        GameSettingsData loaded = SettingsRules.FromJson(
            "{\"frameRateCap\": 75, \"masterVolume\": 5, \"fieldOfView\": 10, \"windowMode\": 9, " +
            "\"language\": 17, \"renderScale\": 0.1, \"microphoneVolume\": -3, \"resolutionWidth\": 1920, \"resolutionHeight\": 0}");

        Assert.AreEqual(60, loaded.frameRateCap, "허용된 값 중 가장 가까운 것");
        Assert.AreEqual(1f, loaded.masterVolume);
        Assert.AreEqual(SettingsRules.MinFieldOfView, loaded.fieldOfView);
        Assert.AreEqual(WindowModeOption.Borderless, loaded.windowMode);
        Assert.AreEqual(SettingsRules.AutoLanguage, loaded.language);
        Assert.AreEqual(SettingsRules.MinRenderScale, loaded.renderScale);
        Assert.AreEqual(0f, loaded.microphoneVolume);
        Assert.AreEqual(0, loaded.resolutionWidth, "한쪽만 있는 해상도는 모니터 기본으로");
        Assert.AreEqual(0, loaded.resolutionHeight);
    }

    [TestCase(10, 30)]
    [TestCase(30, 30)]
    [TestCase(100, 120)]
    [TestCase(150, 144)]
    [TestCase(240, 165)]
    public void FrameRateCap_SnapsToAllowedValue(int input, int expected)
    {
        Assert.AreEqual(expected, SettingsRules.NearestFrameRateCap(input));
    }

    [Test, Category("NeedsUnityEngine")] // JsonUtility는 Unity 안에서만 돈다
    public void NullDeviceNames_BecomeEmpty()
    {
        GameSettingsData loaded = SettingsRules.FromJson("{\"microphoneDevice\": null, \"outputDevice\": null}");
        Assert.AreEqual("", loaded.microphoneDevice);
        Assert.AreEqual("", loaded.outputDevice);
    }

    // ---------------------------------------------------------------- 그래픽 프리셋

    [Test]
    public void Defaults_AreMediumPreset()
    {
        GameSettingsData data = SettingsRules.CreateDefault();
        Assert.AreEqual(GraphicsPreset.Medium, GraphicsPresets.Detect(data));
    }

    [TestCase(GraphicsPreset.Low)]
    [TestCase(GraphicsPreset.Medium)]
    [TestCase(GraphicsPreset.High)]
    public void ApplyPreset_IsDetectedBack(GraphicsPreset preset)
    {
        GameSettingsData data = SettingsRules.CreateDefault();
        GraphicsPresets.Apply(data, preset);
        Assert.AreEqual(preset, data.graphicsPreset);
        Assert.AreEqual(preset, GraphicsPresets.Detect(data));
    }

    [Test]
    public void ChangingOneItem_MakesCustom()
    {
        GameSettingsData data = SettingsRules.CreateDefault();
        GraphicsPresets.Apply(data, GraphicsPreset.High);
        data.ambientOcclusion = false;
        Assert.AreEqual(GraphicsPreset.Custom, GraphicsPresets.Detect(data));
    }

    [Test]
    public void RenderScale_DoesNotBreakPreset()
    {
        GameSettingsData data = SettingsRules.CreateDefault();
        GraphicsPresets.Apply(data, GraphicsPreset.Low);
        data.renderScale = 0.7f;
        Assert.AreEqual(GraphicsPreset.Low, GraphicsPresets.Detect(data), "렌더 배율은 프리셋과 따로 움직인다");
    }

    [Test]
    public void EachPreset_IsAtLeastAsGoodAsTheOneBelow()
    {
        GameSettingsData low = SettingsRules.CreateDefault();
        GraphicsPresets.Apply(low, GraphicsPreset.Low);
        GameSettingsData medium = SettingsRules.CreateDefault();
        GraphicsPresets.Apply(medium, GraphicsPreset.Medium);
        GameSettingsData high = SettingsRules.CreateDefault();
        GraphicsPresets.Apply(high, GraphicsPreset.High);

        Assert.GreaterOrEqual((int)medium.shadowQuality, (int)low.shadowQuality);
        Assert.GreaterOrEqual((int)high.shadowQuality, (int)medium.shadowQuality);
        Assert.GreaterOrEqual((int)medium.antiAliasing, (int)low.antiAliasing);
        Assert.Greater((int)high.viewDistance, (int)medium.viewDistance, "높음은 더 멀리 보인다");
        Assert.IsTrue(low.ambientOcclusion, "최소 사양(GTX 1660 Super급)에서는 낮음도 AO를 켠다");
    }

    [Test]
    public void Clone_IsIndependentCopy()
    {
        GameSettingsData original = SettingsRules.CreateDefault();
        GameSettingsData copy = original.Clone();
        copy.masterVolume = 0.1f;
        Assert.AreEqual(1f, original.masterVolume, "사본을 고쳐도 원본은 그대로");
    }
}
