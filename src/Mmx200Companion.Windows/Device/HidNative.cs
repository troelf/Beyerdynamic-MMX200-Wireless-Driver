using System.ComponentModel;
using System.Runtime.InteropServices;
using Microsoft.Win32.SafeHandles;

namespace Mmx200Companion.Windows.Device;

/// <summary>
/// The Windows calls for finding HID collections and reading their input reports. Only reading
/// calls are declared, on purpose: a stray write could make the dongle unusable.
/// </summary>
internal static class HidNative
{
    private const uint GENERIC_READ = 0x80000000;
    private const uint FILE_SHARE_READ = 0x1;
    private const uint FILE_SHARE_WRITE = 0x2;
    private const uint OPEN_EXISTING = 3;
    private const uint FILE_FLAG_OVERLAPPED = 0x40000000;

    private const uint DIGCF_PRESENT = 0x2;
    private const uint DIGCF_DEVICEINTERFACE = 0x10;

    private const int ERROR_NO_MORE_ITEMS = 259;
    private const int ERROR_IO_PENDING = 997;
    private const int HIDP_STATUS_SUCCESS = 0x00110000;
    private const nint INVALID_HANDLE_VALUE = -1;

    // SP_DEVICE_INTERFACE_DETAIL_DATA_W is a DWORD size followed by the path. The size to report
    // is that of the declared structure, which is 8 on x64, the only platform the app is built for.
    private const int DetailDataSize = 8;
    private const int DetailDataPathOffset = 4;

    /// <summary>Lists the paths of all HID collections that are currently present.</summary>
    /// <exception cref="Win32Exception">Windows could not list the devices.</exception>
    public static List<string> GetHidDevicePaths()
    {
        HidD_GetHidGuid(out var hidGuid);
        var devices = SetupDiGetClassDevs(
            in hidGuid, null, 0, DIGCF_PRESENT | DIGCF_DEVICEINTERFACE);
        if (devices == INVALID_HANDLE_VALUE)
            throw new Win32Exception();

        try
        {
            var paths = new List<string>();
            var item = new SP_DEVICE_INTERFACE_DATA
            {
                Size = Marshal.SizeOf<SP_DEVICE_INTERFACE_DATA>(),
            };

            for (var index = 0u; SetupDiEnumDeviceInterfaces(devices, 0, in hidGuid, index, ref item); index++)
            {
                if (GetDevicePath(devices, item) is { } path)
                    paths.Add(path);
            }

            // Any other error means the list is incomplete and says nothing about what is missing.
            var error = Marshal.GetLastPInvokeError();
            return error == ERROR_NO_MORE_ITEMS ? paths : throw new Win32Exception(error);
        }
        finally
        {
            SetupDiDestroyDeviceInfoList(devices);
        }
    }

    /// <summary>Opens a collection for overlapped reading, shared with other programs.</summary>
    /// <exception cref="Win32Exception">Windows does not allow it, or the device is gone.</exception>
    public static SafeFileHandle OpenForReading(string devicePath)
    {
        var device = CreateFile(
            devicePath,
            GENERIC_READ,
            FILE_SHARE_READ | FILE_SHARE_WRITE,
            0,
            OPEN_EXISTING,
            FILE_FLAG_OVERLAPPED,
            0);

        return device.IsInvalid ? throw new Win32Exception() : device;
    }

    /// <summary>Reads the usage page and report lengths. This does not talk to the device.</summary>
    /// <exception cref="Win32Exception">Windows did not return the capabilities.</exception>
    public static HIDP_CAPS GetCaps(SafeFileHandle device)
    {
        if (!HidD_GetPreparsedData(device, out var preparsedData))
            throw new Win32Exception();

        try
        {
            var status = HidP_GetCaps(preparsedData, out var caps);
            return status == HIDP_STATUS_SUCCESS
                ? caps
                : throw new Win32Exception(status, $"HidP_GetCaps returned 0x{status:X8}.");
        }
        finally
        {
            HidD_FreePreparsedData(preparsedData);
        }
    }

    /// <summary>
    /// Starts reading one report. The buffer and the NativeOverlapped structure must stay in place
    /// until its event is signaled and <see cref="EndRead"/> has been called.
    /// </summary>
    /// <exception cref="Win32Exception">The read could not be started; nothing is pending.</exception>
    public static void BeginRead(SafeFileHandle device, nint buffer, int length, nint overlapped)
    {
        // The event is signaled as well when the read completes at once.
        if (ReadFile(device, buffer, length, 0, overlapped))
            return;

        var error = Marshal.GetLastPInvokeError();
        if (error != ERROR_IO_PENDING)
            throw new Win32Exception(error);
    }

    /// <summary>Returns the number of bytes read by a completed read.</summary>
    /// <exception cref="Win32Exception">The read failed, for example because the device is gone.</exception>
    public static int EndRead(SafeFileHandle device, nint overlapped) =>
        GetOverlappedResult(device, overlapped, out var count, wait: false)
            ? count
            : throw new Win32Exception();

    /// <summary>Cancels a pending read and waits until Windows no longer uses its memory.</summary>
    public static void CancelRead(SafeFileHandle device, nint overlapped)
    {
        CancelIoEx(device, overlapped);
        GetOverlappedResult(device, overlapped, out _, wait: true);
    }

    private static string? GetDevicePath(nint devices, in SP_DEVICE_INTERFACE_DATA item)
    {
        // The first call only asks for the size and always fails.
        SetupDiGetDeviceInterfaceDetail(devices, in item, 0, 0, out var size, 0);
        if (size <= DetailDataPathOffset)
            return null;

        var detail = Marshal.AllocHGlobal(size);
        try
        {
            Marshal.WriteInt32(detail, DetailDataSize);
            return SetupDiGetDeviceInterfaceDetail(devices, in item, detail, size, out _, 0)
                ? Marshal.PtrToStringUni(detail + DetailDataPathOffset)
                : null;
        }
        finally
        {
            Marshal.FreeHGlobal(detail);
        }
    }

    [DllImport("hid.dll")]
    private static extern void HidD_GetHidGuid(out Guid hidGuid);

    [DllImport("hid.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.U1)]
    private static extern bool HidD_GetPreparsedData(SafeFileHandle device, out nint preparsedData);

    [DllImport("hid.dll")]
    [return: MarshalAs(UnmanagedType.U1)]
    private static extern bool HidD_FreePreparsedData(nint preparsedData);

    [DllImport("hid.dll")]
    private static extern int HidP_GetCaps(nint preparsedData, out HIDP_CAPS caps);

    [DllImport("setupapi.dll", EntryPoint = "SetupDiGetClassDevsW", CharSet = CharSet.Unicode, SetLastError = true)]
    private static extern nint SetupDiGetClassDevs(in Guid classGuid, string? enumerator, nint parentWindow, uint flags);

    [DllImport("setupapi.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool SetupDiEnumDeviceInterfaces(
        nint devices, nint deviceInfo, in Guid interfaceGuid, uint index, ref SP_DEVICE_INTERFACE_DATA item);

    [DllImport("setupapi.dll", EntryPoint = "SetupDiGetDeviceInterfaceDetailW", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool SetupDiGetDeviceInterfaceDetail(
        nint devices, in SP_DEVICE_INTERFACE_DATA item, nint detail, int detailSize, out int requiredSize, nint deviceInfo);

    [DllImport("setupapi.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool SetupDiDestroyDeviceInfoList(nint devices);

    [DllImport("kernel32.dll", EntryPoint = "CreateFileW", CharSet = CharSet.Unicode, SetLastError = true)]
    private static extern SafeFileHandle CreateFile(
        string path, uint access, uint shareMode, nint security, uint creation, uint flags, nint template);

    [DllImport("kernel32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool ReadFile(SafeFileHandle device, nint buffer, int length, nint count, nint overlapped);

    [DllImport("kernel32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool GetOverlappedResult(
        SafeFileHandle device, nint overlapped, out int count, [MarshalAs(UnmanagedType.Bool)] bool wait);

    [DllImport("kernel32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool CancelIoEx(SafeFileHandle device, nint overlapped);

    /// <summary>The leading fields of HIDP_CAPS; the full structure has 32 of these 16-bit fields.</summary>
    [StructLayout(LayoutKind.Sequential, Size = 64)]
    public struct HIDP_CAPS
    {
        public ushort Usage;
        public ushort UsagePage;
        public ushort InputReportByteLength;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct SP_DEVICE_INTERFACE_DATA
    {
        public int Size;
        public Guid InterfaceClassGuid;
        public uint Flags;
        public nint Reserved;
    }
}
