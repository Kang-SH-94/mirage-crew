// =============================================================================
// SystemAudioDevices.cs
// 역할: 컴퓨터(Windows)가 지금 "기본 장치"로 쓰고 있는 마이크와 스피커의 이름을 알려 준다.
//       옵션 메뉴 소리 탭이 "시스템 기본값" 대신 실제 장치 이름(예: CORSAIR VOID ...)을 보여 주려고 쓴다.
// 붙이는 곳: 어디에도 붙이지 않는다. static 클래스. 메뉴를 열 때만 부른다 (매 프레임 부르면 안 된다).
//
// 왜 Windows 기능을 직접 부르나:
//   Unity에는 "지금 기본 장치가 무엇인지" 알려 주는 기능이 없다. 그래서 Windows의 소리 장치 목록 기능
//   (MMDevice API, Windows 소리 설정 창이 쓰는 것과 같은 것)에 직접 물어본다.
//   Windows가 아니거나 물어보다 실패하면 빈 글자("")를 돌려주고, 메뉴는 "시스템 기본값"이라고 보여 준다.
//
// 스피커 고르기: Unity의 소리는 늘 Windows 기본 스피커로 나간다. 게임 안에서 다른 스피커로 보내는 기능은
//   Unity에 없어서, 스피커는 "지금 쓰는 장치 이름"을 보여 주기만 한다 (바꾸려면 Windows 소리 설정에서).
//
// 아래 [ComImport] 같은 부분은 "Windows 기능의 모양을 C#에 알려 주는 선언"이라 고칠 일이 거의 없다.
// 순서와 번호(Guid)가 Windows 쪽과 정확히 같아야 해서 손대지 않는다.
// =============================================================================
using System;
using System.Runtime.InteropServices;

public static class SystemAudioDevices
{
    /// <summary>Windows 기본 마이크 이름. 모르면 "".</summary>
    public static string GetDefaultMicrophoneName()
    {
        return GetDefaultEndpointName(CaptureFlow);
    }

    /// <summary>Windows 기본 스피커(출력) 이름. 모르면 "".</summary>
    public static string GetDefaultSpeakerName()
    {
        return GetDefaultEndpointName(RenderFlow);
    }

    private const int RenderFlow = 0;   // 소리 내보내기 (스피커, 헤드셋)
    private const int CaptureFlow = 1;  // 소리 받기 (마이크)
    private const int ConsoleRole = 0;  // "기본 장치" (Windows 설정의 기본값)

#if UNITY_STANDALONE_WIN || UNITY_EDITOR_WIN
    private const int StorageRead = 0;
    private const short VariantTypeUnicodeString = 31; // VT_LPWSTR

    // 장치 "친숙한 이름" 속성의 번호 (Windows가 정한 값)
    private static PropertyKey friendlyNameKey = new PropertyKey
    {
        formatId = new Guid("a45c254e-df1c-4efd-8020-67d146a850e0"),
        propertyId = 14,
    };

    private static string GetDefaultEndpointName(int dataFlow)
    {
        IMMDeviceEnumerator enumerator = null;
        IMMDevice device = null;
        IPropertyStore properties = null;
        try
        {
            enumerator = (IMMDeviceEnumerator)new MMDeviceEnumeratorComObject();
            if (enumerator.GetDefaultAudioEndpoint(dataFlow, ConsoleRole, out device) != 0 || device == null)
            {
                return ""; // 기본 장치가 없다 (예: 마이크가 하나도 안 꽂힘)
            }
            if (device.OpenPropertyStore(StorageRead, out properties) != 0 || properties == null)
            {
                return "";
            }

            PropVariant value;
            if (properties.GetValue(ref friendlyNameKey, out value) != 0)
            {
                return "";
            }
            string name = value.variantType == VariantTypeUnicodeString && value.pointerValue != IntPtr.Zero
                ? Marshal.PtrToStringUni(value.pointerValue)
                : "";
            PropVariantClear(ref value); // Windows가 만든 글자 메모리를 돌려준다
            return name ?? "";
        }
        catch (Exception)
        {
            // 오래된 Windows, 소리 서비스 꺼짐 등. 이름을 몰라도 게임은 문제없다.
            return "";
        }
        finally
        {
            // Windows 쪽 물건은 C#이 알아서 치우지 않아서 다 쓰면 직접 놓아준다.
            if (properties != null) Marshal.ReleaseComObject(properties);
            if (device != null) Marshal.ReleaseComObject(device);
            if (enumerator != null) Marshal.ReleaseComObject(enumerator);
        }
    }

    [DllImport("ole32.dll")]
    private static extern int PropVariantClear(ref PropVariant value);

    [ComImport, Guid("BCDE0395-E52F-467C-8E3D-C4579291692E")]
    private class MMDeviceEnumeratorComObject
    {
    }

    [ComImport, Guid("A95664D2-9614-4F35-A746-DE8DB63617E6"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    private interface IMMDeviceEnumerator
    {
        [PreserveSig] int EnumAudioEndpoints(int dataFlow, int stateMask, out IntPtr devices);
        [PreserveSig] int GetDefaultAudioEndpoint(int dataFlow, int role, out IMMDevice endpoint);
    }

    [ComImport, Guid("D666063F-1587-4E43-81F1-B948E807363F"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    private interface IMMDevice
    {
        [PreserveSig] int Activate(ref Guid interfaceId, int classContext, IntPtr activationParams, out IntPtr result);
        [PreserveSig] int OpenPropertyStore(int storageAccess, out IPropertyStore properties);
    }

    [ComImport, Guid("886d8eeb-8cf2-4446-8d02-cdba1dbdcf99"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    private interface IPropertyStore
    {
        [PreserveSig] int GetCount(out int count);
        [PreserveSig] int GetAt(int index, out PropertyKey key);
        [PreserveSig] int GetValue(ref PropertyKey key, out PropVariant value);
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct PropertyKey
    {
        public Guid formatId;
        public int propertyId;
    }

    // PROPVARIANT: 앞 2바이트가 값의 종류, 8바이트 뒤에 값(여기서는 글자 주소)이 있다.
    // 64비트에서 전체 크기가 24바이트라 마지막 칸(padding)으로 크기를 맞춘다.
    [StructLayout(LayoutKind.Explicit, Size = 24)]
    private struct PropVariant
    {
        [FieldOffset(0)] public short variantType;
        [FieldOffset(8)] public IntPtr pointerValue;
    }
#else
    private static string GetDefaultEndpointName(int dataFlow)
    {
        return ""; // Windows가 아닌 곳에서는 이름을 모른다 → 메뉴가 "시스템 기본값"으로 보여 준다
    }
#endif
}
