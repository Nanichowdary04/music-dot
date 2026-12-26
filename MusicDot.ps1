# Music Dot: a tiny dot at the top of the screen. It opens into the player on the home screen, or when clicked, and shrinks back when you work in a window.

# ---- Change these to taste ----
$DotSize = 18
$PlayerWidth = 248
$PlayerHeight = 106
$LyricsHeight = 34      # extra height when the song has lyrics
$ClockSize = 12
$ClockFont = 'Bahnschrift'
$TopGap = 6
$InsideColor = 0.28    # colour inside the box: 0 is black, higher is brighter but harder to read
$BorderColors = '#FF5FA2', '#A66BFF', '#4D8DFF', '#3FE0D0'   # used until the cover loads
$CloseAfter = 1.5   # seconds after the mouse leaves the open player
$PeekSeconds = 3     # how long a new song name, battery alert or earbuds name stays
$LowBattery = 20    # percent
# -------------------------------

$mutex = New-Object Threading.Mutex($false, 'Local\MusicDot')
try { if (-not $mutex.WaitOne(0)) { exit } } catch [Threading.AbandonedMutexException] { }

Add-Type -AssemblyName PresentationFramework, System.Runtime.WindowsRuntime, System.Net.Http
$code = @"
using System; using System.Collections.Generic; using System.Runtime.InteropServices; using Microsoft.Win32;
namespace MusicDot {
public class Native {
[DllImport("user32.dll")] public static extern int GetWindowLong(IntPtr h, int i);
[DllImport("user32.dll")] public static extern int SetWindowLong(IntPtr h, int i, int v);
[DllImport("user32.dll")] public static extern IntPtr GetForegroundWindow();
[DllImport("user32.dll")] public static extern bool SetForegroundWindow(IntPtr h);
[DllImport("shell32.dll")] public static extern int SHQueryUserNotificationState(out int state);
[DllImport("kernel32.dll")] static extern IntPtr GetCurrentProcess();
[DllImport("kernel32.dll")] static extern bool SetProcessWorkingSetSize(IntPtr proc, IntPtr min, IntPtr max);
public static void TrimMemory() { GC.Collect(); GC.WaitForPendingFinalizers(); GC.Collect(); SetProcessWorkingSetSize(GetCurrentProcess(), new IntPtr(-1), new IntPtr(-1)); }
delegate bool Each(IntPtr h, IntPtr l);
[DllImport("user32.dll")] static extern bool EnumWindows(Each each, IntPtr l);
[DllImport("user32.dll")] static extern bool IsWindowVisible(IntPtr h);
[DllImport("user32.dll")] static extern bool IsIconic(IntPtr h);
[DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern int GetWindowTextLengthW(IntPtr h);
[DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern int GetClassNameW(IntPtr h, System.Text.StringBuilder name, int length);
[DllImport("dwmapi.dll")] static extern int DwmGetWindowAttribute(IntPtr h, int what, out int value, int size);
static string Class(IntPtr h) { System.Text.StringBuilder s = new System.Text.StringBuilder(99); GetClassNameW(h, s, 99); return s.ToString(); }
// The desktop was clicked, or no app window is open on it. Start and the taskbar do not count as windows.
public static bool OnDesktop() {
    string front = Class(GetForegroundWindow());
    if (front == "Progman" || front == "WorkerW") return true;
    bool none = true;
    EnumWindows(delegate(IntPtr h, IntPtr l) {
        int cloaked;   // set for store apps that are asleep and windows on another virtual desktop
        if (!IsWindowVisible(h) || IsIconic(h) || GetWindowTextLengthW(h) == 0) return true;
        if ((GetWindowLong(h, -20) & 0x080000A0) != 0) return true;   // tool windows, click-through sheets, windows that never take focus
        if (DwmGetWindowAttribute(h, 14, out cloaked, 4) == 0 && cloaked != 0) return true;
        string c = Class(h);
        none = c == "Progman" || c == "WorkerW" || c == "Shell_TrayWnd" || c == "Windows.UI.Core.CoreWindow";
        return none;
    }, IntPtr.Zero);
    return none;
}
[DllImport("icu.dll", CharSet = CharSet.Unicode, CallingConvention = CallingConvention.Cdecl)]
static extern IntPtr utrans_openU(string id, int idLength, int dir, IntPtr rules, int rulesLength, IntPtr parseError, ref int status);
[DllImport("icu.dll", CharSet = CharSet.Unicode, CallingConvention = CallingConvention.Cdecl)]
static extern void utrans_transUChars(IntPtr t, [In, Out] char[] text, ref int length, int capacity, int start, ref int limit, ref int status);
static IntPtr latin;
public static string ToLatin(string s) {
    try {
        int status = 0, length = s.Length, limit = s.Length;
        if (latin == IntPtr.Zero) latin = utrans_openU("Any-Latin", -1, 0, IntPtr.Zero, -1, IntPtr.Zero, ref status);
        if (status > 0) return s;
        char[] buffer = new char[s.Length * 8 + 16];
        s.CopyTo(0, buffer, 0, s.Length);
        utrans_transUChars(latin, buffer, ref length, buffer.Length, 0, ref limit, ref status);
        return status > 0 ? s : new string(buffer, 0, length);
    } catch { return s; }
}
}
public static class Buds {
    [StructLayout(LayoutKind.Sequential)] struct Search { public int Size, Authenticated, Remembered, Unknown, Connected, Inquiry; public byte Timeout; public IntPtr Radio; }
    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)] struct Device {
        public int Size; public ulong Address; public uint Class; public int Connected, Remembered, Authenticated;
        [MarshalAs(UnmanagedType.ByValArray, SizeConst = 16)] public short[] Times;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 248)] public string Name;
    }
    [StructLayout(LayoutKind.Sequential)] struct Key { public Guid Set; public int Id; }
    [DllImport("BluetoothApis.dll")] static extern IntPtr BluetoothFindFirstDevice(ref Search s, ref Device d);
    [DllImport("BluetoothApis.dll")] static extern bool BluetoothFindNextDevice(IntPtr h, ref Device d);
    [DllImport("BluetoothApis.dll")] static extern bool BluetoothFindDeviceClose(IntPtr h);
    [DllImport("cfgmgr32.dll", CharSet = CharSet.Unicode)] static extern int CM_Get_Device_ID_List_SizeW(out int length, string filter, int flags);
    [DllImport("cfgmgr32.dll", CharSet = CharSet.Unicode)] static extern int CM_Get_Device_ID_ListW(string filter, [Out] char[] list, int length, int flags);
    [DllImport("cfgmgr32.dll", CharSet = CharSet.Unicode)] static extern int CM_Locate_DevNodeW(out int node, string id, int flags);
    [DllImport("cfgmgr32.dll")] static extern int CM_Get_DevNode_PropertyW(int node, ref Key key, out int type, out byte value, ref int size, int flags);

    // Connected earbuds, headphones and speakers, each as "address|name".
    public static string[] Connected() {
        List<string> found = new List<string>();
        Search s = new Search { Size = Marshal.SizeOf(typeof(Search)), Connected = 1 };
        Device d = new Device { Size = Marshal.SizeOf(typeof(Device)) };
        IntPtr h = BluetoothFindFirstDevice(ref s, ref d);
        if (h == IntPtr.Zero) return found.ToArray();
        do { if (d.Connected != 0 && (d.Class >> 8 & 31) == 4) found.Add(d.Address.ToString("X12") + "|" + d.Name); } while (BluetoothFindNextDevice(h, ref d));
        BluetoothFindDeviceClose(h);
        return found.ToArray();
    }
    // Plugged-in headphones, from the jack or USB, each as "{id}|name". Windows cannot tell the brand on a jack.
    public static string[] Wired() {
        List<string> found = new List<string>();
        using (RegistryKey all = Registry.LocalMachine.OpenSubKey(@"SOFTWARE\Microsoft\Windows\CurrentVersion\MMDevices\Audio\Render")) {
            if (all == null) return found.ToArray();
            foreach (string id in all.GetSubKeyNames()) using (RegistryKey k = all.OpenSubKey(id)) using (RegistryKey p = all.OpenSubKey(id + @"\Properties")) {
                if (k == null || p == null || (Convert.ToInt64(k.GetValue("DeviceState", 0)) & 15) != 1) continue;   // 1 is plugged in
                int shape = Convert.ToInt32(p.GetValue("{1da5d803-d492-4edd-8c23-e0c0ffee7f0e},0", 0));                // 3 headphones, 5 headset
                string bus = p.GetValue("{a45c254e-df1c-4efd-8020-67d146a850e0},24", "").ToString();
                if ((shape == 3 || shape == 5) && !bus.StartsWith("BTH")) found.Add(id + "|Wired headphones");
            }
        }
        return found.ToArray();
    }
    // The last battery level the device reported, or -1.
    public static int Battery(string address) {
        int length;
        if (CM_Get_Device_ID_List_SizeW(out length, "BTHENUM", 1) != 0) return -1;
        char[] list = new char[length];
        if (CM_Get_Device_ID_ListW("BTHENUM", list, length, 1) != 0) return -1;
        Key key = new Key { Set = new Guid("104EA319-6EE2-4701-BD47-8DDBF425BBE5"), Id = 2 };
        foreach (string id in new string(list).Split('\0')) {
            int node, type, size = 1; byte value;
            if (id.IndexOf(address, StringComparison.OrdinalIgnoreCase) >= 0 && CM_Locate_DevNodeW(out node, id, 1) == 0
                && CM_Get_DevNode_PropertyW(node, ref key, out type, out value, ref size, 0) == 0 && type == 3 && value <= 100) return value;
        }
        return -1;
    }
}
[ComImport, Guid("BCDE0395-E52F-467C-8E3D-C4579291692E")] class MMDeviceEnumeratorCom { }
[Guid("A95664D2-9614-4F35-A746-DE8DB63617E6"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
interface IMMDeviceEnumerator {
    int EnumAudioEndpoints(int dataFlow, int stateMask, out IntPtr devices);
    int GetDefaultAudioEndpoint(int dataFlow, int role, out IMMDevice device);
}
[Guid("D666063F-1587-4E43-81F1-B948E807363F"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
interface IMMDevice {
    int Activate(ref Guid iid, uint clsCtx, IntPtr activationParams, [MarshalAs(UnmanagedType.IUnknown)] out object iface);
}
[Guid("C02216F6-8C67-4B5B-9D00-D008E73E0064"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
interface IAudioMeterInformation {
    int GetPeakValue(out float peak);
    int GetMeteringChannelCount(out uint count);
    int GetChannelsPeakValues(uint count, [Out, MarshalAs(UnmanagedType.LPArray)] float[] values);
}
[Guid("5CDF2C82-841E-4546-9722-0CF74078229A"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
interface IAudioEndpointVolume {
    int RegisterControlChangeNotify(IntPtr notify);
    int UnregisterControlChangeNotify(IntPtr notify);
    int GetChannelCount(out uint count);
    int SetMasterVolumeLevel(float db, ref Guid ctx);
    int SetMasterVolumeLevelScalar(float level, ref Guid ctx);
    int GetMasterVolumeLevel(out float db);
    int GetMasterVolumeLevelScalar(out float level);
    int SetChannelVolumeLevel(uint ch, float db, ref Guid ctx);
    int SetChannelVolumeLevelScalar(uint ch, float level, ref Guid ctx);
    int GetChannelVolumeLevel(uint ch, out float db);
    int GetChannelVolumeLevelScalar(uint ch, out float level);
    int SetMute([MarshalAs(UnmanagedType.Bool)] bool mute, ref Guid ctx);
    int GetMute([MarshalAs(UnmanagedType.Bool)] out bool mute);
}
public static class AudioMeter {
    static IAudioMeterInformation _meter;
    static IAudioEndpointVolume _vol;
    static float[] _ch = new float[2];
    static double[] _levels = new double[] { 0.25, 0.25, 0.25, 0.25, 0.25, 0.25, 0.25, 0.25 };
    static double _phase;
    public static double LastEnergy;
    // All bar smoothing runs in compiled C# (zero PowerShell loop overhead).
    public static double[] StepBars(int limit) {
        float peak = 0, l = 0, r = 0;
        try {
            if (_meter == null) Ensure();
            if (_meter != null) {
                if (_meter.GetPeakValue(out peak) != 0) { _meter = null; peak = 0; }
                else {
                    uint count = 0;
                    if (_meter.GetMeteringChannelCount(out count) == 0 && count >= 2) {
                        if (_ch.Length != count) _ch = new float[count];
                        if (_meter.GetChannelsPeakValues(count, _ch) == 0) { l = _ch[0]; r = _ch[1]; }
                        else { l = r = peak; }
                    } else { l = r = peak; }
                }
            }
        } catch { _meter = null; }
        // Smooth frame-rate-independent phase & attack/decay so 30 fps open and 20 fps dot match pace.
        _phase = (Environment.TickCount & 0x7FFFFFFF) * 0.0042;
        double energy = Math.Min(1.0, Math.Pow(Math.Max(0.0, peak), 0.62) * 1.45);
        LastEnergy = energy;
        int n = Math.Min(limit, _levels.Length);
        for (int i = 0; i < n; i++) {
            double ch = (i & 1) == 0 ? l : r;
            double ce = Math.Min(1.0, Math.Pow(Math.Max(0.0, ch), 0.62) * 1.45);
            double spread = 0.62 + 0.38 * Math.Sin(_phase + i * 1.35);
            double target = peak > 0.002f
                ? Math.Max(0.20, Math.Min(1.0, ce * spread + 0.10))
                : 0.22 + 0.22 * Math.Abs(Math.Sin(_phase * 0.5 + i * 0.9));
            double prev = _levels[i];
            _levels[i] = target > prev ? prev + (target - prev) * 0.45 : prev + (target - prev) * 0.16;
        }
        return _levels;
    }
    static void Ensure() {
        try {
            var en = (IMMDeviceEnumerator)new MMDeviceEnumeratorCom();
            IMMDevice dev;
            if (en.GetDefaultAudioEndpoint(0, 1, out dev) != 0 || dev == null) { _meter = null; _vol = null; return; }
            object mObj; Guid mId = typeof(IAudioMeterInformation).GUID;
            _meter = dev.Activate(ref mId, 23, IntPtr.Zero, out mObj) == 0 ? (IAudioMeterInformation)mObj : null;
            object vObj; Guid vId = typeof(IAudioEndpointVolume).GUID;
            _vol = dev.Activate(ref vId, 23, IntPtr.Zero, out vObj) == 0 ? (IAudioEndpointVolume)vObj : null;
        } catch { _meter = null; _vol = null; }
    }
    public static float[] GetPeaks() {
        float peak = 0, l = 0, r = 0;
        try {
            if (_meter == null) Ensure();
            if (_meter != null) {
                if (_meter.GetPeakValue(out peak) != 0) { _meter = null; return new float[] { 0, 0, 0 }; }
                uint count = 0;
                if (_meter.GetMeteringChannelCount(out count) == 0 && count >= 2) {
                    if (_ch.Length != count) _ch = new float[count];
                    if (_meter.GetChannelsPeakValues(count, _ch) == 0) { l = _ch[0]; r = _ch[1]; }
                    else { l = r = peak; }
                } else { l = r = peak; }
            }
        } catch { _meter = null; }
        return new float[] { peak, l, r };
    }
    public static int GetVolumePercent() {
        try {
            if (_vol == null) Ensure();
            if (_vol == null) return -1;
            float lvl = 0;
            if (_vol.GetMasterVolumeLevelScalar(out lvl) != 0) { _vol = null; return -1; }
            return (int)Math.Round(lvl * 100);
        } catch { _vol = null; return -1; }
    }
    public static int GetMuted() {
        try {
            if (_vol == null) Ensure();
            if (_vol == null) return -1;
            bool m = false;
            if (_vol.GetMute(out m) != 0) { _vol = null; return -1; }
            return m ? 1 : 0;
        } catch { _vol = null; return -1; }
    }
}
public static class SysInfo {
    [StructLayout(LayoutKind.Sequential)] struct MEMORYSTATUSEX {
        public uint dwLength, dwMemoryLoad;
        public ulong ullTotalPhys, ullAvailPhys, ullTotalPageFile, ullAvailPageFile, ullTotalVirtual, ullAvailVirtual, ullAvailExtendedVirtual;
    }
    [StructLayout(LayoutKind.Sequential)] struct FILETIME { public uint Low, High; }
    [DllImport("kernel32.dll")] static extern bool GlobalMemoryStatusEx(ref MEMORYSTATUSEX m);
    [DllImport("kernel32.dll")] static extern bool GetSystemTimes(out FILETIME idle, out FILETIME kernel, out FILETIME user);
    [StructLayout(LayoutKind.Sequential)] struct SYSTEM_POWER_STATUS { public byte ACLineStatus, BatteryFlag, BatteryLifePercent, SystemStatusFlag; public int BatteryLifeTime, BatteryFullLifeTime; }
    [DllImport("kernel32.dll")] static extern bool GetSystemPowerStatus(out SYSTEM_POWER_STATUS s);
    public static int[] PowerStatus() {
        SYSTEM_POWER_STATUS s;
        if (!GetSystemPowerStatus(out s)) return new int[] { 1, 100 };
        int pct = s.BatteryLifePercent <= 100 ? (int)s.BatteryLifePercent : 100;
        return new int[] { s.ACLineStatus == 1 ? 1 : 0, pct };
    }
    [DllImport("user32.dll")] public static extern uint GetClipboardSequenceNumber();
    [DllImport("user32.dll")] static extern short GetKeyState(int key);
    static ulong ToU64(FILETIME ft) { return ((ulong)ft.High << 32) | ft.Low; }
    static ulong _prevIdle, _prevKernel, _prevUser;
    static int _lastCpu;
    public static bool CapsLock() { return (GetKeyState(0x14) & 1) != 0; }
    public static int[] CpuRam() {
        int ram = 0;
        try {
            MEMORYSTATUSEX ms = new MEMORYSTATUSEX { dwLength = (uint)Marshal.SizeOf(typeof(MEMORYSTATUSEX)) };
            if (GlobalMemoryStatusEx(ref ms)) ram = (int)ms.dwMemoryLoad;
        } catch { }
        try {
            FILETIME idle, kernel, user;
            if (GetSystemTimes(out idle, out kernel, out user)) {
                ulong i = ToU64(idle), k = ToU64(kernel), u = ToU64(user);
                ulong di = i - _prevIdle, dk = k - _prevKernel, du = u - _prevUser;
                ulong tot = dk + du;
                if (_prevKernel != 0 && tot > 0) _lastCpu = (int)Math.Max(0, Math.Min(100, (tot - di) * 100 / tot));
                _prevIdle = i; _prevKernel = k; _prevUser = u;
            }
        } catch { }
        return new int[] { _lastCpu, ram };
    }
}
}
"@
# Building this code is slow while the PC is starting up, so the result is kept next to this file until the file changes.
$dll = [IO.Path]::ChangeExtension($PSCommandPath, 'dll'); $changed = (Get-Item -LiteralPath $PSCommandPath).LastWriteTimeUtc
Add-Type -AssemblyName System
try {
    if ([IO.File]::GetLastWriteTimeUtc($dll) -ne $changed) { throw 'not built yet' }
    $null = [Reflection.Assembly]::Load([IO.File]::ReadAllBytes($dll))
}
catch {
    try {
        Remove-Item -LiteralPath $dll -Force -ErrorAction SilentlyContinue
        Add-Type -ReferencedAssemblies System -TypeDefinition $code -OutputAssembly $dll
        [IO.File]::SetLastWriteTimeUtc($dll, $changed)
        $null = [Reflection.Assembly]::Load([IO.File]::ReadAllBytes($dll))
    } catch {
        Add-Type -ReferencedAssemblies System -TypeDefinition $code   # works in memory if folder is read-only
    }
}

# 3D articulated characters (Thor, Scarlet Witch, Doctor Strange, Loki, Captain America, Black Panther, Iron Man, Spider-Man, Moon Knight, Batman) compiled & cached next to this script.
$h3dSrc = Join-Path $PSScriptRoot 'Heroes3D.cs'
$h3dDll = Join-Path $PSScriptRoot 'Heroes3D.dll'
if (Test-Path -LiteralPath $h3dSrc) {
    $h3dChanged = (Get-Item -LiteralPath $h3dSrc).LastWriteTimeUtc
    try {
        if ([IO.File]::GetLastWriteTimeUtc($h3dDll) -ne $h3dChanged) { throw 'not built yet' }
        $null = [Reflection.Assembly]::Load([IO.File]::ReadAllBytes($h3dDll))
    }
    catch {
        $h3dRefs = @(
            'System',
            [System.Windows.Controls.Viewport3D].Assembly.Location,
            [System.Windows.Media.Media3D.MeshGeometry3D].Assembly.Location,
            [System.Windows.DependencyObject].Assembly.Location,
            [System.Xaml.XamlReader].Assembly.Location
        ) | Select-Object -Unique
        try {
            Remove-Item -LiteralPath $h3dDll -Force -ErrorAction SilentlyContinue
            Add-Type -Path $h3dSrc -ReferencedAssemblies $h3dRefs -OutputAssembly $h3dDll
            [IO.File]::SetLastWriteTimeUtc($h3dDll, $h3dChanged)
            $null = [Reflection.Assembly]::Load([IO.File]::ReadAllBytes($h3dDll))
        } catch {
            Add-Type -Path $h3dSrc -ReferencedAssemblies $h3dRefs
        }
    }
}

$managerType = [Windows.Media.Control.GlobalSystemMediaTransportControlsSessionManager, Windows.Media.Control, ContentType = WindowsRuntime]
$propsType = [Windows.Media.Control.GlobalSystemMediaTransportControlsSessionMediaProperties, Windows.Media.Control, ContentType = WindowsRuntime]
$streamType = [Windows.Storage.Streams.IRandomAccessStreamWithContentType, Windows.Storage.Streams, ContentType = WindowsRuntime]
$thumbType = [Windows.Storage.Streams.IRandomAccessStreamReference, Windows.Storage.Streams, ContentType = WindowsRuntime]
$asTask = [WindowsRuntimeSystemExtensions].GetMethods() | Where-Object {
    $_.Name -eq 'AsTask' -and $_.GetParameters().Count -eq 1 -and $_.GetParameters()[0].ParameterType.Name -eq 'IAsyncOperation`1'
} | Select-Object -First 1
$asStream = [IO.WindowsRuntimeStreamExtensions].GetMethods() | Where-Object {
    $_.Name -eq 'AsStreamForRead' -and $_.GetParameters().Count -eq 1 -and $_.GetParameters()[0].ParameterType.Name -eq 'IInputStream'
} | Select-Object -First 1
function ConvertTo-Task($op, $type) { $asTask.MakeGenericMethod($type).Invoke($null, @($op)) }

# Right after signing in, Windows may not be ready to answer yet.
while (-not $manager) { try { $manager = (ConvertTo-Task ($managerType::RequestAsync()) $managerType).GetAwaiter().GetResult() } catch { Start-Sleep 1 } }

[xml]$xaml = @"
<Window xmlns="http://schemas.microsoft.com/winfx/2006/xaml/presentation"
        xmlns:x="http://schemas.microsoft.com/winfx/2006/xaml"
        Title="Music Dot" WindowStyle="None" AllowsTransparency="True" Background="Transparent"
        Topmost="True" ShowInTaskbar="False" ShowActivated="False" ResizeMode="NoResize"
        Width="$($PlayerWidth + 20)" Height="$($PlayerHeight + 260)" FontFamily="Segoe UI Variable Text, Segoe UI">
  <Window.Resources>
    <Style TargetType="Button">
      <Setter Property="Foreground" Value="White"/>
      <Setter Property="FontFamily" Value="Segoe Fluent Icons, Segoe MDL2 Assets"/>
      <Setter Property="FontSize" Value="14"/>
      <Setter Property="Width" Value="30"/>
      <Setter Property="Height" Value="30"/>
      <Setter Property="Focusable" Value="False"/>
      <Setter Property="Template">
        <Setter.Value>
          <ControlTemplate TargetType="Button">
            <Border x:Name="b" Background="Transparent" CornerRadius="15">
              <ContentPresenter HorizontalAlignment="Center" VerticalAlignment="Center"/>
            </Border>
            <ControlTemplate.Triggers>
              <Trigger Property="IsMouseOver" Value="True">
                <Setter TargetName="b" Property="Background" Value="#2AFFFFFF"/>
              </Trigger>
            </ControlTemplate.Triggers>
          </ControlTemplate>
        </Setter.Value>
      </Setter>
    </Style>
    <Style x:Key="Row" TargetType="Button">
      <Setter Property="Foreground" Value="White"/>
      <Setter Property="FontSize" Value="11"/>
      <Setter Property="Height" Value="26"/>
      <Setter Property="Cursor" Value="Hand"/>
      <Setter Property="FocusVisualStyle" Value="{x:Null}"/>
      <Setter Property="Template">
        <Setter.Value>
          <ControlTemplate TargetType="Button">
            <Border x:Name="b" Background="Transparent" CornerRadius="8" Padding="8,0">
              <ContentPresenter VerticalAlignment="Center"/>
            </Border>
            <ControlTemplate.Triggers>
              <Trigger Property="IsMouseOver" Value="True"><Setter TargetName="b" Property="Background" Value="#2AFFFFFF"/></Trigger>
              <Trigger Property="IsKeyboardFocused" Value="True"><Setter TargetName="b" Property="Background" Value="#2AFFFFFF"/></Trigger>
            </ControlTemplate.Triggers>
          </ControlTemplate>
        </Setter.Value>
      </Setter>
    </Style>
  </Window.Resources>
  <Border x:Name="Island" BorderThickness="1.5" CornerRadius="16"
          Width="$DotSize" Height="$DotSize" VerticalAlignment="Top" HorizontalAlignment="Center" ClipToBounds="True">
    <Border.ContextMenu>
      <ContextMenu>
        <MenuItem x:Name="CharacterMenu" Header="Character"/>
        <MenuItem x:Name="SleepMenu" Header="Sleep timer"/>
        <Separator/>
        <MenuItem x:Name="Quit" Header="Quit Music Dot"/>
      </ContextMenu>
    </Border.ContextMenu>
    <Grid>
      <Grid x:Name="Player" Width="$($PlayerWidth - 22)" VerticalAlignment="Top" Margin="0,5,0,0" Opacity="0" Visibility="Collapsed">
        <Grid.RowDefinitions><RowDefinition Height="Auto"/><RowDefinition Height="40"/><RowDefinition Height="42"/><RowDefinition Height="Auto"/><RowDefinition Height="Auto"/></Grid.RowDefinitions>
        <Grid.ColumnDefinitions>
          <ColumnDefinition Width="Auto"/><ColumnDefinition/><ColumnDefinition Width="Auto"/>
        </Grid.ColumnDefinitions>
        <TextBlock x:Name="Clock" Grid.ColumnSpan="3" Height="14" HorizontalAlignment="Center" Foreground="White" FontFamily="$ClockFont" FontSize="$ClockSize" Cursor="Hand" Background="Transparent" Padding="6,0"/>
        <Border x:Name="Art" Grid.Row="1" Width="36" Height="36" CornerRadius="8" Background="#222222"/>
        <StackPanel Grid.Row="1" Grid.Column="1" VerticalAlignment="Center" Margin="8,0,4,0">
          <TextBlock x:Name="Song" Text="Unknown song" Foreground="White" FontSize="13.5" FontWeight="SemiBold" TextTrimming="CharacterEllipsis"/>
          <TextBlock x:Name="Artist" Foreground="#D0D0D0" FontSize="10" Margin="0,1,0,0" TextTrimming="CharacterEllipsis"/>
        </StackPanel>
        <StackPanel Grid.Row="1" Grid.Column="2" VerticalAlignment="Center">
          <StackPanel Orientation="Horizontal" HorizontalAlignment="Center">
            <StackPanel x:Name="PlayerBars" Orientation="Horizontal" Height="10" Margin="0,0,4,0"/>
            <Button x:Name="Find" Content="&#xE721;" Width="20" Height="20" FontSize="10.5" Margin="2,0,0,0" AutomationProperties.Name="Search songs"/>
          </StackPanel>
          <StackPanel Orientation="Horizontal">
            <Button x:Name="Prev" Content="&#xE892;" Width="21" Height="21" FontSize="10.5" AutomationProperties.Name="Previous song"/>
            <Button x:Name="Play" Content="&#xE769;" Width="21" Height="21" FontSize="13" AutomationProperties.Name="Play or pause"/>
            <Button x:Name="Next" Content="&#xE893;" Width="21" Height="21" FontSize="10.5" AutomationProperties.Name="Next song"/>
          </StackPanel>
        </StackPanel>
        <DockPanel x:Name="Times" Grid.Row="2" Grid.ColumnSpan="3" Margin="1,0">
          <TextBlock x:Name="At" DockPanel.Dock="Left" Foreground="#D0D0D0" FontSize="8" VerticalAlignment="Bottom"/>
          <TextBlock x:Name="Length" DockPanel.Dock="Right" Foreground="#D0D0D0" FontSize="8" VerticalAlignment="Bottom"/>
          <ProgressBar x:Name="Progress" Margin="6,0,6,2" Maximum="1" Foreground="White" Cursor="Hand">
            <ProgressBar.Template>
              <ControlTemplate TargetType="ProgressBar">
                <Border x:Name="PART_Track" Background="Transparent">
                  <Grid>
                    <Rectangle Height="3" RadiusX="1.5" RadiusY="1.5" VerticalAlignment="Bottom" Fill="#38FFFFFF"/>
                    <Grid x:Name="PART_Indicator" HorizontalAlignment="Left">
                      <Rectangle Height="3" RadiusX="1.5" RadiusY="1.5" VerticalAlignment="Bottom" Fill="{TemplateBinding Foreground}"/>
                      <Canvas x:Name="Stage" Width="0" Height="3" HorizontalAlignment="Right" VerticalAlignment="Bottom" IsHitTestVisible="False"/>
                    </Grid>
                  </Grid>
                </Border>
              </ControlTemplate>
            </ProgressBar.Template>
          </ProgressBar>
        </DockPanel>
        <StackPanel x:Name="Lyrics" Grid.Row="3" Grid.ColumnSpan="3" Margin="0,2,0,4" Visibility="Collapsed">
          <TextBlock x:Name="Line" Foreground="White" FontSize="13" FontWeight="SemiBold" TextAlignment="Center" TextWrapping="Wrap"/>
          <TextBlock x:Name="NextLine" Foreground="#BEBEBE" FontSize="10.5" Margin="0,2,0,0" TextAlignment="Center" TextWrapping="Wrap"/>
        </StackPanel>
        <StackPanel x:Name="Search" Grid.Row="4" Grid.ColumnSpan="3" Margin="0,4,0,4" Visibility="Collapsed">
          <Border Background="#30FFFFFF" CornerRadius="10" Height="28" Margin="0,0,0,4">
            <Grid Margin="8,0">
              <TextBlock x:Name="Hint" Text="Search songs, then press Enter" Foreground="#BEBEBE" FontSize="11" VerticalAlignment="Center" Margin="2,0"/>
              <TextBox x:Name="Box" Background="Transparent" BorderThickness="0" Foreground="White" CaretBrush="White" FontSize="11" VerticalAlignment="Center" AutomationProperties.Name="Song to search for"/>
            </Grid>
          </Border>
          <TextBlock x:Name="Message" Foreground="#D0D0D0" FontSize="11" Margin="8,3" TextWrapping="Wrap" Visibility="Collapsed"/>
          <StackPanel x:Name="Results"/>
          <Button x:Name="Browser" Style="{StaticResource Row}" Content="Open search in browser" Foreground="#D0D0D0"/>
        </StackPanel>
      </Grid>
      <StackPanel x:Name="Peek" Orientation="Horizontal" HorizontalAlignment="Center" VerticalAlignment="Center" Margin="12,0" Visibility="Collapsed">
        <TextBlock x:Name="PeekIcon" Foreground="White" FontFamily="Segoe Fluent Icons, Segoe MDL2 Assets" FontSize="11" VerticalAlignment="Center" Margin="0,0,6,0"/>
        <TextBlock x:Name="PeekText" Foreground="White" FontSize="11" FontWeight="SemiBold" MaxWidth="$($PlayerWidth - 50)" TextTrimming="CharacterEllipsis" VerticalAlignment="Center"/>
      </StackPanel>
      <Button x:Name="Dot" Width="$($DotSize - 4)" Height="$($DotSize - 4)" Cursor="Hand" AutomationProperties.Name="Open music player">
        <StackPanel x:Name="DotBars" Orientation="Horizontal" Height="10"/>
      </Button>
    </Grid>
  </Border>
</Window>
"@
$win = [Windows.Markup.XamlReader]::Load((New-Object Xml.XmlNodeReader $xaml))
$ui = @{}
foreach ($n in 'Island', 'Player', 'Art', 'Song', 'Artist', 'Progress', 'Prev', 'Play', 'Next', 'Dot', 'Quit', 'CharacterMenu', 'SleepMenu', 'DotBars', 'PlayerBars', 'Clock', 'Times', 'At', 'Length', 'Lyrics', 'Line', 'NextLine', 'Find', 'Search', 'Hint', 'Box', 'Message', 'Results', 'Browser', 'Peek', 'PeekIcon', 'PeekText') { $ui[$n] = $win.FindName($n) }

# Music lines: gentle looping bars, not a reading of the actual sound.
$bars = foreach ($panel in $ui.DotBars, $ui.PlayerBars) {
    foreach ($i in 1..$(if ($panel -eq $ui.DotBars) { 3 } else { 5 })) {
        $bar = New-Object Windows.Shapes.Rectangle -Property @{
            Width = 1.5; Height = $panel.Height; RadiusX = 0.75; RadiusY = 0.75; Fill = 'White'; Margin = '0.6,0'
            RenderTransformOrigin = '0.5,0.5'; RenderTransform = New-Object Windows.Media.ScaleTransform(1, 0.35)
        }
        $null = $panel.Children.Add($bar)
        $bar
    }
}

$stops = New-Object Windows.Media.GradientStopCollection
$insideStops = New-Object Windows.Media.GradientStopCollection
for ($i = 0; $i -lt $BorderColors.Count; $i++) {
    $stops.Add((New-Object Windows.Media.GradientStop([Windows.Media.ColorConverter]::ConvertFromString($BorderColors[$i]), ($i / [Math]::Max(1, $BorderColors.Count - 1)))))
    $insideStops.Add((New-Object Windows.Media.GradientStop([Windows.Media.Colors]::Black, $stops[$i].Offset)))
}
$spin = New-Object Windows.Media.RotateTransform(0, 0.5, 0.5)
$ui.Island.BorderBrush = New-Object Windows.Media.LinearGradientBrush($stops, 45) -Property @{ RelativeTransform = $spin }
$ui.Island.Background = New-Object Windows.Media.LinearGradientBrush($insideStops, 20)

# Slides the song's colours along the progress bar.
$flow = New-Object Windows.Media.TranslateTransform

# The heroes: bodies with turning joints, drawn around their feet and facing right. Joints are named so Set-Motion can move them.
function Get-Shape($data, $dark, $light, $extra = 'Stroke="#0B0D14" StrokeThickness="0.7"') {
    "<Path Data='$data' StrokeLineJoin='Round' $extra><Path.Fill><LinearGradientBrush EndPoint='1,0.3'><GradientStop Color='$dark'/><GradientStop Color='$light' Offset='1'/></LinearGradientBrush></Path.Fill></Path>"
}
function Get-Limb($name, $x, $y, $bend, $upper, $lower) {
    "<Canvas Canvas.Left='$x' Canvas.Top='$y'><Canvas x:Name='$name'>$upper<Canvas Canvas.Top='$bend'><Canvas x:Name='${name}Bend'>$lower</Canvas></Canvas></Canvas></Canvas>"
}
function New-Hero($look) {
    $far = if ($look.FarShin) { $look.FarShin } else { $look.FarLeg }; $near = if ($look.Shin) { $look.Shin } else { $look.Leg }
    $wide = if ($look.Wide) { $look.Wide } else { 0.82 }
    $leg = { param($name, $x, $c, $boot, $shin = $c) Get-Limb $name $x 0 10 (Get-Shape 'M-3.5,-1 C-4,4 -2.9,8 -2.3,11 L2.3,11 C3.2,7 4,3 3.5,-1 Z' $c[0] $c[1]) (
            (Get-Shape 'M-2.3,-0.8 C-3.3,3 -2.1,6 -1.7,9 L1.8,9 C2.3,6 2.8,3 2.3,-0.8 Z' $shin[0] $shin[1]) + (Get-Shape 'M-2.5,3.6 L2.6,3.6 2.2,7.6 C3.4,8.2 5.6,8.8 5.6,10.8 L-2.2,10.8 Z' $boot[0] $boot[1])) }
    $arm = { param($name, $x, $c, $glove, $held) Get-Limb $name $x -13.4 7 (Get-Shape 'M-2.8,-1 C-3.2,2 -2.3,5 -1.9,8 L1.9,8 C2.5,5 3.1,2 2.8,-1 Q0,-3.8 -2.8,-1 Z' $c[0] $c[1]) (
            (Get-Shape 'M-2,-0.6 L-1.6,5 1.6,5 2,-0.6 Z' $c[0] $c[1]) + (Get-Shape 'M-2.3,2.4 L2.3,2.4 1.9,5.4 C3,7 2.4,9.2 0,9.2 C-2.4,9.2 -3,7 -1.9,5.4 Z' $glove[0] $glove[1]) + $held) }
    $lean = "<Canvas.RenderTransform><RotateTransform Angle='$($look.Lean)'/></Canvas.RenderTransform>"
    [Windows.Markup.XamlReader]::Parse("<Canvas xmlns='http://schemas.microsoft.com/winfx/2006/xaml/presentation' xmlns:x='http://schemas.microsoft.com/winfx/2006/xaml'>
      <Canvas.RenderTransform><ScaleTransform ScaleX='$wide' ScaleY='0.82'/></Canvas.RenderTransform>
      <Canvas Canvas.Top='-20.8'><Canvas x:Name='Body'>
        <Canvas>$lean$(& $arm 'ArmB' 3 $look.FarArm $look.FarGlove $look.FarHeld)$($look.Back)</Canvas>
        $(& $leg 'LegB' 1.2 $look.FarLeg $look.FarGlove $far)$(& $leg 'LegA' -0.8 $look.Leg $look.Glove $near)
        <Canvas>$lean$($look.Front)$(& $arm 'ArmA' -2.6 $look.Arm $look.Glove $look.Held)</Canvas>
      </Canvas></Canvas></Canvas>")
}
# An F1 car sliding as one solid shape (never scaled or skewed): spinning wheels, a rear end that kicks out, and smoke from the rear tyre.
function New-Car {
    $wheel = { param($name, $x, $r) "<Canvas Canvas.Left='$x' Canvas.Top='-$r'><Canvas x:Name='$name'>" +
        "<Path Data='M-$r,0 A$r,$r 0 1 1 $r,0 A$r,$r 0 1 1 -$r,0 Z' Fill='#15171D' Stroke='#8A90A0' StrokeThickness='0.8'/><Path Data='M-6.2,0 A6.2,6.2 0 1 1 6.2,0 A6.2,6.2 0 1 1 -6.2,0 Z' Stroke='#FF3B3B' StrokeThickness='1.1' StrokeDashArray='7 2'/>" +
        "<Path Data='M-4.6,0 A4.6,4.6 0 1 1 4.6,0 A4.6,4.6 0 1 1 -4.6,0 Z' Fill='#4A5060'/><Path Data='M0,-4.4 L0,4.4 M-4.2,-1.4 L4.2,1.4 M-2.6,3.6 L2.6,-3.6' Stroke='#D8DDE8' StrokeThickness='1'/></Canvas></Canvas>" }
    $puff = { param($i) $r = 8; "<Canvas x:Name='Puff$i' Opacity='0'><Ellipse Canvas.Left='-$r' Canvas.Top='-$r' Width='$(2 * $r)' Height='$(2 * $r)'><Ellipse.Fill><RadialGradientBrush><GradientStop Color='#F4F6FA'/><GradientStop Color='#C0D4D9E4' Offset='0.55'/><GradientStop Color='#00C8CEDA' Offset='1'/></RadialGradientBrush></Ellipse.Fill></Ellipse></Canvas>" }
    $car = [Windows.Markup.XamlReader]::Parse("<Canvas xmlns='http://schemas.microsoft.com/winfx/2006/xaml/presentation' xmlns:x='http://schemas.microsoft.com/winfx/2006/xaml'>
      <Canvas.RenderTransform><ScaleTransform ScaleX='0.7' ScaleY='0.7'/></Canvas.RenderTransform>
      $((0..5 | ForEach-Object { & $puff $_ }) -join '')
      <Canvas x:Name='Yaw'><Canvas x:Name='Swing'>
        $(Get-Shape 'M-48,-29 L-36,-29 -36,-24.5 -42,-23 -39,-12 -43,-12 -48,-22 Z' '#1A1D26' '#4A5164')
        $(Get-Shape 'M-44,-6 L-41,-14 C-34,-18 -24,-20 -15,-22 L-10,-28 -5,-28 -3,-20.5 9,-17.6 C22,-15.6 34,-10.6 45,-6.4 L45,-3.6 -22,-2.6 Z' '#A80F1C' '#FF4B4F')
        $(Get-Shape 'M-20,-14.6 L4,-13.6 C9,-12.6 11,-7 11,-3.4 L-22,-2.8 Z' '#7A0A14' '#D8202C')
        <Path Data='M-40,-13.4 C-28,-17.4 -16,-18.6 -6,-18.4 L9,-15.6 C22,-13.6 32,-10 42,-6.4' Stroke='White' StrokeThickness='1.3'/>
        <Path Data='M-8,-11.4 L-5.6,-12.6 -5.6,-5' Stroke='White' StrokeThickness='1.8'/>
        <Path Data='M-1.4,-20.8 A4,4.2 0 1 1 6.6,-20.8 L6.4,-18 -1,-19.4 Z' Fill='#FFD23F' Stroke='#0B0D14' StrokeThickness='0.7'/><Path Data='M2.4,-22.4 L6.6,-21.8 6.4,-19.8 2.6,-20.4 Z' Fill='#16305E'/>
        <Path Data='M-4,-20.6 C-1,-27.6 9,-26.4 13,-16.6' Stroke='#2A2E3A' StrokeThickness='1.6'/><Path Data='M-4,-21.2 C-1,-28.2 9,-27 13,-17.2' Stroke='#8A90A0' StrokeThickness='0.5'/>
        $(Get-Shape 'M34,-5.4 L49,-4 49,-1 32,-1 Z' '#1A1D26' '#4A5164')$(Get-Shape 'M44,-8.4 L50,-6.4 50,-0.8 43,-0.8 Z' '#A80F1C' '#FF4B4F')
        $(& $wheel 'WheelB' -33 9.2)$(& $wheel 'WheelA' 25 8.4)
      </Canvas></Canvas>
      $((6..8 | ForEach-Object { & $puff $_ }) -join '')</Canvas>")
    $scale = [Windows.Media.ScaleTransform]; $spin = [Windows.Media.RotateTransform]; $shift = [Windows.Media.TranslateTransform]
    $yaw = New-Object Windows.Media.TranslateTransform; $car.FindName('Yaw').RenderTransform = $yaw
    $swing = New-Object Windows.Media.RotateTransform(0, 25, 0); $car.FindName('Swing').RenderTransform = $swing
    $moves = @(
        @{ Move = $yaw; Property = $shift::XProperty; Run = New-Run { param($a) 5 * [Math]::Sin($a) } 1900 }
        @{ Move = $swing; Property = $spin::AngleProperty; Run = New-Run { param($a) 1.6 - 1.6 * [Math]::Cos($a) } 1900 })
    foreach ($n in 'WheelA', 'WheelB') {
        $turn = New-Object Windows.Media.RotateTransform; $car.FindName($n).RenderTransform = $turn
        $moves += @{ Move = $turn; Property = $spin::AngleProperty; Run = New-Run { param($a) $a * 180 / [Math]::PI } $(if ($n -eq 'WheelB') { 380 } else { 620 }) }
    }
    # Each puff is born small at the rear tyre, then grows, rises and fades. They start one after another.
    $size = { param($a) 0.35 + 0.27 * $a }; $back = { param($a) -36 - 6.5 * $a }; $up = { param($a) -5 - 2.6 * $a }
    $fade = { param($a) 0.85 * [Math]::Min(1, $a * 2) * (1 - $a / (2 * [Math]::PI)) }
    foreach ($i in 0..8) {
        $part = $car.FindName("Puff$i"); $late = 2 * [Math]::PI * $i * 4 / 9
        $grow = New-Object Windows.Media.ScaleTransform; $place = New-Object Windows.Media.TranslateTransform
        $both = New-Object Windows.Media.TransformGroup; $both.Children.Add($grow); $both.Children.Add($place); $part.RenderTransform = $both
        $wider = New-Run $size 1100 $late
        $moves += @{ Move = $grow; Property = $scale::ScaleXProperty; Run = $wider }, @{ Move = $grow; Property = $scale::ScaleYProperty; Run = $wider },
        @{ Move = $place; Property = $shift::XProperty; Run = New-Run $back 1100 $late }, @{ Move = $place; Property = $shift::YProperty; Run = New-Run $up 1100 $late },
        @{ Move = $part; Property = [Windows.UIElement]::OpacityProperty; Run = New-Run $fade 1100 $late }
    }
    $car.Tag = $moves
    $car
}
# Kestrel: an armoured flyer, stretched out flat above the line, with jets in the boots.
function New-Flyer {
    $jet = { param($i, $y) "<Canvas Canvas.Left='-35' Canvas.Top='$y'><Canvas x:Name='Jet$i'>" + (Get-Shape 'M0,-3 C-9,-3.6 -15,-1 -22,0 C-15,1 -9,3.6 0,3 Z' '#003FC8FF' '#5FE0FF' '') + (Get-Shape 'M0,-1.5 L-10,0 0,1.5 Z' '#80FFFFFF' '#FFFFFF' '') + '</Canvas></Canvas>' }
    $fly = [Windows.Markup.XamlReader]::Parse("<Canvas xmlns='http://schemas.microsoft.com/winfx/2006/xaml/presentation' xmlns:x='http://schemas.microsoft.com/winfx/2006/xaml'>
      <Canvas.RenderTransform><ScaleTransform ScaleX='0.7' ScaleY='0.7'/></Canvas.RenderTransform>
      <Path x:Name='Flash0' Opacity='0' Data='M-62,-34 L-34,-34 M-54,-10 L-30,-10' Stroke='#A8ECFF' StrokeThickness='1.2'/><Path x:Name='Flash1' Opacity='0' Data='M-50,-39 L-26,-39 M-66,-15 L-44,-15' Stroke='#A8ECFF' StrokeThickness='1.2'/>
      <Canvas x:Name='Fly'>
        $(& $jet 0 -25)$(& $jet 1 -18.6)
        $(Get-Shape 'M8,-27 L-9,-43 -20,-44 -13,-36 -6,-26 Z' '#136A72' '#2FA8AC')$(Get-Shape 'M9,-28 L29,-29.6 29,-25.4 9,-23 Z' '#136A72' '#2FA8AC')$(Get-Shape 'M27,-30.6 C36,-31.4 36,-24.6 27,-24.6 Z' '#7A4A22' '#C98246')
        $(Get-Shape 'M-28,-27.6 L-8,-29 -8,-22 -28,-22.6 Z' '#136A72' '#2FA8AC')$(Get-Shape 'M-36,-28.4 L-26,-28.4 -26,-21.8 -36,-21.8 Z' '#7A4A22' '#C98246')
        $(Get-Shape 'M-28,-21.4 L-8,-24 -7,-15.6 -28,-16.4 Z' '#1A8C94' '#5CE8E0')$(Get-Shape 'M-36,-22 L-26,-22 -26,-15.4 -36,-15.4 Z' '#A8642E' '#F2B06C')
        $(Get-Shape 'M-11,-28.6 C-4,-32 8,-32.6 14,-28 L14,-18 C6,-13.6 -6,-14 -11,-16.6 Z' '#1A8C94' '#5CE8E0')$(Get-Shape 'M-3,-31 L2,-31.4 5,-14.8 -1,-14.4 Z' '#D8CDB4' '#FFF8E6')
        $(Get-Shape 'M12.6,-27 A8,8 0 1 1 28.6,-27 A8,8 0 1 1 12.6,-27 Z' '#D8CDB4' '#FFF8E6')$(Get-Shape 'M20,-31 L27.4,-31 C29.4,-28 29,-25 27,-23 L21,-24 Z' '#5A2F00' '#FFB02E')$(Get-Shape 'M19,-34.6 L8,-38.4 12.6,-31 Z' '#A8642E' '#F2B06C')
        $(Get-Shape 'M5,-24 C9,-26 14,-23.6 16,-22 L32,-21.6 32,-16.6 13,-15.4 C8,-15 4,-18 5,-24 Z' '#1A8C94' '#5CE8E0')$(Get-Shape 'M29,-23 L34,-22.8 C39.4,-22 39.4,-16.4 34,-15.6 L29,-15.4 Z' '#A8642E' '#F2B06C')
        $(Get-Shape 'M4,-21 L-10,-9 -23,-6 -15,-14 -5,-21 Z' '#146970' '#5BE0D6')
      </Canvas></Canvas>")
    $shift = New-Object Windows.Media.TranslateTransform; $tilt = New-Object Windows.Media.RotateTransform(0, 0, -22)
    $both = New-Object Windows.Media.TransformGroup; $both.Children.Add($tilt); $both.Children.Add($shift); $fly.FindName('Fly').RenderTransform = $both
    $moves = @(
        @{ Move = $shift; Property = [Windows.Media.TranslateTransform]::YProperty; Run = New-Run { param($a) 3 * [Math]::Sin($a) } 1500 }
        @{ Move = $tilt; Property = [Windows.Media.RotateTransform]::AngleProperty; Run = New-Run { param($a) 4 * [Math]::Cos($a) } 1500 })
    foreach ($i in 0, 1) {
        $long = New-Object Windows.Media.ScaleTransform(0.35, 1); $fly.FindName("Jet$i").RenderTransform = $long
        $moves += @{ Move = $long; Property = [Windows.Media.ScaleTransform]::ScaleXProperty; Run = New-Run { param($a) 0.9 + 0.2 * [Math]::Sin($a) + 0.15 * [Math]::Sin(3 * $a) } 420 (3 * $i) }
    }
    $fly.Tag = $moves + (Get-Flash $fly)
    $fly
}
# Parts named Flash0 to Flash5 are hidden, and light up one after another.
function Get-Flash($who) {
    foreach ($i in 0..5) {
        $part = $who.FindName("Flash$i")
        if ($part) { @{ Move = $part; Property = [Windows.UIElement]::OpacityProperty; Run = New-Run { param($a) [Math]::Pow((1 + [Math]::Cos($a)) / 2, 5) } 1100 (2.4 * $i % 6.28) } }
    }
}
# A repeating movement: its value at each point of a turn (0 to 2 pi), begun part way through.
function New-Run($value, $ms, $late = 0) {
    $run = New-Object Windows.Media.Animation.DoubleAnimationUsingKeyFrames -Property @{ Duration = [TimeSpan]::FromMilliseconds($ms); RepeatBehavior = [Windows.Media.Animation.RepeatBehavior]::Forever }
    [Windows.Media.Animation.Timeline]::SetDesiredFrameRate($run, 30)
    foreach ($i in 0..24) {
        $a = $i / 12 * [Math]::PI + $late
        if ($a -gt 2 * [Math]::PI + 0.001) { $a = $a % (2 * [Math]::PI) }
        $null = $run.KeyFrames.Add((New-Object Windows.Media.Animation.LinearDoubleKeyFrame((& $value $a), [Windows.Media.Animation.KeyTime][TimeSpan]::FromMilliseconds($ms * $i / 24))))
    }
    $run
}
$heroes3d = if ('MusicDot.Heroes3D' -as [type]) { @([MusicDot.Heroes3D]::BuildAll()) } else { @() }
$heroNames = @()
$heroes = @()
if ($heroes3d.Count -gt 0) {
    $heroes = foreach ($h3d in $heroes3d) {
        $el = $h3d.Element
        $el.Tag = @(foreach ($ja in $h3d.Animations) { @{ Move = $ja.Target; Property = $ja.Property; Run = $ja.Animation } })
        $heroNames += $h3d.Name
        $el
    }
}
else {
# 2D vector fallback heroes (only constructed when Heroes3D.dll is unavailable, saving ~40 MB of RAM).
$torso = 'M-4,1.5 C-4.4,-4 -6,-9 -5,-14 C-3,-17 3.4,-17 5.6,-13.8 C6.8,-9 4.6,-4 4,1.5 Z'
# They take turns in this order. Add another New-Hero here to get one more.
$heroes = @(
    (New-Car),
    (New-Hero @{   # Brontar: thunder smith with an axe and a hammer
        Wide = 0.92; Lean = 14; Leg = '#7A5638', '#C09468'; FarLeg = '#553A26', '#8A6444'; Arm = '#8A5638', '#D79468'; FarArm = '#5C3824', '#8A5638'
        Glove = '#8A4A1C', '#F0A050'; FarGlove = '#55300F', '#8A4A1C'
        FarHeld = (Get-Shape 'M-0.9,3 L0.9,3 0.9,25 -0.9,25 Z' '#4B2D18' '#8C5A34') + (Get-Shape 'M-1.4,15 C-5,15 -8,12.6 -9,11.6 C-10.6,16 -10.6,21 -9,25 C-7,23.6 -4,22.4 -1.4,22.4 L1.4,22.4 C4,22.4 7,23.6 9,25 C10.6,21 10.6,16 9,11.6 C8,12.6 5,15 1.4,15 Z' '#3F6E86' '#C9F2FF') +
        "<Path x:Name='Flash0' Opacity='0' Data='M9,18 L13,15 12,19 17,17 M-9,19 L-13,17 -12,21 -16,21' Stroke='#FFF27A' StrokeThickness='1.5'/>"
        Held = (Get-Shape 'M-1,4 L1,4 1,17 -1,17 Z' '#4B2D18' '#8C5A34') + (Get-Shape 'M-7,15 L7,15 8.4,18 7,24 -7,24 -8.4,18 Z' '#4A4F5C' '#AEB6C6') + "<Path Data='M1,16.4 L-2,19.8 1.4,19.8 -1,22.8' Stroke='#7DEBFF' StrokeThickness='1.3'/>" +
        "<Path x:Name='Flash1' Opacity='0' Data='M8,19 L12,16.6 11.4,20.6 16,20 M-8,20 L-12,22 -11,18 -15,18' Stroke='#FFF27A' StrokeThickness='1.5'/>"
        Back = "<Path x:Name='Flash2' Opacity='0' Data='M-10,-36 L-15,-26 -10.6,-26.6 -17,-14 -6.4,-29 -10.6,-28.6 -7,-36 Z' Fill='#FFF27A'/><Path x:Name='Flash3' Opacity='0' Data='M17,-36 L13,-27.6 16.6,-28 12.6,-18 21.6,-30.4 18,-30 20.6,-36 Z' Fill='#FFF27A'/>"
        Front = (Get-Shape $torso '#2C6E86' '#6CC0D8') + (Get-Shape 'M-4.4,-2.6 L4.6,-2.6 4.4,0.4 -4.3,0.4 Z' '#8A4A1C' '#F0A050') + (Get-Shape 'M-6,-15 C-4,-18 0,-17.4 0.6,-14 L-3,-10.6 -6,-11.6 Z' '#8A4A1C' '#F0A050') +
        (Get-Shape 'M-3,-17 C-4.6,-25 -1,-29.4 3.6,-29.4 C8.6,-29.4 9.4,-25 9,-20 L4,-15 Z' '#8A5638' '#E0A074') + (Get-Shape 'M-3.4,-21 C0,-19 4,-19.4 9.4,-19.6 C10.6,-14 8.6,-8 5.6,-4.6 C3.4,-7 -2.6,-12 -3.4,-21 Z' '#5C6472' '#D5DBE6') + "<Path Data='M3.4,-9.4 L8,-9 M4.4,-17.6 L7.8,-17.6' Stroke='#8A4A1C' StrokeThickness='1.2'/>" +
        "<Path Data='M-3.6,-24.4 L9.4,-24.4' Stroke='#3A2414' StrokeThickness='1.8'/><Path Data='M2,-24 A2.4,2.4 0 1 1 6.8,-24 A2.4,2.4 0 1 1 2,-24 Z' Fill='#7DEBFF' Stroke='#C97A34' StrokeThickness='1.2'/>"
    }),
    (New-Hero @{   # Wick: lantern mage who gives their own light away, and fades as it leaves
        Lean = 12; Leg = '#7A2F63', '#D068A8'; FarLeg = '#54203F', '#8E3F74'; Arm = '#A83E4E', '#F58A7E'; FarArm = '#6B2433', '#A83E4E'
        Glove = '#C9B28A', '#FFF3D6'; FarGlove = '#85734F', '#C9B28A'
        Back = "<Canvas x:Name='Cape'>" + (Get-Shape 'M3,-16 C-5,-17 -12,-12 -22,-11 C-19,-7 -21,-4 -18,0 C-12,-2 -7,-1 -2,-3 Z' '#6B2433' '#C9566A') + '</Canvas>'
        Held = "<Path Data='M0,8 L0,11' Stroke='#3A2414' StrokeThickness='1'/>" + (Get-Shape 'M-3.6,11 L3.6,11 4.4,19 -4.4,19 Z' '#C97A1C' '#FFF0A0') + "<Ellipse Canvas.Left='-7' Canvas.Top='8' Width='14' Height='14' Fill='#50FFD36B'/><Path Data='M-4.6,11 L4.6,11 M-5,19.4 L5,19.4' Stroke='#3A2414' StrokeThickness='1.6'/>"
        Front = (Get-Shape $torso '#A83E4E' '#F58A7E') + (Get-Shape 'M-4.4,-3 L4.4,-3 7,6 -7,6 Z' '#A83E4E' '#F58A7E') + "<Path Data='M1.6,-15 L1.6,5.4' Stroke='#FFF3D6' StrokeThickness='1.2'/><Ellipse Canvas.Left='-1.4' Canvas.Top='-12' Width='6' Height='6' Fill='#90FFE08A'/><Ellipse Canvas.Left='0' Canvas.Top='-10.6' Width='3.2' Height='3.2' Fill='White'/>" +
        (Get-Shape 'M-2.6,-15.4 C-4,-23 0,-26 4,-26 C8.4,-26 9.2,-23 8.8,-19.6 C8.4,-16.6 6.4,-14.8 4.4,-14.8 Z' '#9A6848' '#EDBE94') + "<Path Data='M4.4,-21.6 L4.4,-19.6 M7.8,-21.6 L7.8,-19.6' Stroke='#2E1322' StrokeThickness='1.4'/><Path Data='M4.6,-17.2 Q6.2,-16.2 7.8,-17.4' Stroke='#7A4630' StrokeThickness='0.8'/>" +
        (Get-Shape 'M-3,-24.6 C-3,-30 -5,-33 -10,-34.6 C-2,-37.6 6,-34 8,-24.6 Z' '#7A2F63' '#D068A8') + (Get-Shape 'M-9,-23.6 C-4,-26.4 9,-27 14,-24.6 C9,-22 -4,-21.4 -9,-23.6 Z' '#7A2F63' '#E07CBC')
    }),
    (New-Hero @{   # Selka: moon warrior with a full moon at their back and a moon staff
        Lean = 14; Leg = '#3348A8', '#7F98FF'; FarLeg = '#24347C', '#4A62C8'; Arm = '#3348A8', '#7F98FF'; FarArm = '#24347C', '#4A62C8'
        Glove = '#6F7FA8', '#DDE6FF'; FarGlove = '#414C6E', '#6F7FA8'
        Held = (Get-Shape 'M-0.9,-13 L0.9,-13 0.9,23 -0.9,23 Z' '#4E5A80' '#B8C4E8') + "<Ellipse Canvas.Left='-7' Canvas.Top='20' Width='14' Height='14' Fill='#50FFF3C4'/><Ellipse Canvas.Left='-4' Canvas.Top='23' Width='8' Height='8' Fill='#FFF6D2' Stroke='#4E5A80' StrokeThickness='0.8'/>"
        Back = "<Ellipse Canvas.Left='-24' Canvas.Top='-36' Width='32' Height='32' Fill='#30FFF3C4'/><Ellipse Canvas.Left='-20' Canvas.Top='-32' Width='24' Height='24' Fill='#FFF3C4'/><Ellipse Canvas.Left='-16' Canvas.Top='-27' Width='5' Height='5' Fill='#E3D49C'/><Ellipse Canvas.Left='-12' Canvas.Top='-17' Width='4' Height='4' Fill='#E3D49C'/>" +
        "<Path x:Name='Flash0' Opacity='0' Data='M-28,-30 L-28,-24 M-31,-27 L-25,-27' Stroke='White' StrokeThickness='1.2'/><Path x:Name='Flash1' Opacity='0' Data='M-25,-9 L-25,-4 M-27.5,-6.5 L-22.5,-6.5' Stroke='White' StrokeThickness='1.2'/><Path x:Name='Flash2' Opacity='0' Data='M16,-34 L16,-29 M13.5,-31.5 L18.5,-31.5' Stroke='White' StrokeThickness='1.2'/>"
        Front = (Get-Shape $torso '#3348A8' '#7F98FF') + (Get-Shape 'M-5,-14 L5.4,-14 3.6,-7 -2.6,-7 Z' '#6F7FA8' '#DDE6FF') + (Get-Shape 'M-4.4,-2.2 L4.5,-2.2 4.3,0.4 -4.3,0.4 Z' '#6F7FA8' '#DDE6FF') +
        (Get-Shape 'M-2,-15.4 C-4.4,-24 -2,-29 3.4,-29 C8.6,-29 9.4,-24 9,-20.4 C8.6,-16.6 6.6,-14.8 4.4,-14.8 Z' '#4A2C20' '#8E5A3E') + (Get-Shape 'M9.4,-26 C6,-28 2,-26 0.6,-21 C-0.4,-16 -3,-11 -7.4,-8 C-7,-13 -7.4,-26 -3,-30 C1,-33 8.4,-32 9.4,-26 Z' '#5F55B8' '#C3B8FF') +
        (Get-Shape 'M-3.6,-25.4 L9.6,-25.4 9.4,-23.4 -3.8,-23.4 Z' '#6F7FA8' '#DDE6FF') + "<Path Data='M4.2,-21.4 L6,-20.8 M7.6,-20.8 L9,-21.4' Stroke='#E8FBFF' StrokeThickness='1.5'/><Path Data='M5,-17.4 L7.8,-17.6' Stroke='#2C1810' StrokeThickness='0.8'/>"
    }),
    (New-Flyer))
$StepTime = 640
$turns = @{
    LegA = 5, { param($a) -12 - 42 * [Math]::Cos($a) }; LegABend = 3, { param($a) 12 + 98 * [Math]::Pow((1 + [Math]::Cos($a - 4.62)) / 2, 3) }
    ArmA = 8, { param($a) 8 + 45 * [Math]::Cos($a) }; ArmABend = -14, { param($a) -78 + 18 * [Math]::Cos($a) }
}
foreach ($n in 'Leg', 'LegBend', 'Arm', 'ArmBend') {
    # the far side does the same, half a step later
    $a = $turns[$n.Insert(3, 'A')]; $turns[$n.Insert(3, 'B')] = - $a[0], $a[1]
}
$turns.LegBBend[0] = 3; $turns.ArmBBend[0] = -14
$turns.Cape = -48, { param($a) 4 + 7 * [Math]::Sin(2 * $a) }
$turns.Body = 0, { param($a) -1.4 * (1 + [Math]::Cos(2 * $a)) }
$runs = @{}
foreach ($n in $turns.Keys) { $runs[$n] = New-Run $turns[$n][1] $StepTime $(if ($n -match '^(Leg|Arm)B') { [Math]::PI } else { 0 }) }
foreach ($hero in $heroes) {
    if ($hero.Tag) { continue }   # the car and the flyer bring their own movements
    $hero.Tag = @(foreach ($n in $turns.Keys) {
            $part = $hero.FindName($n)
            if (-not $part) { continue }
            $part.RenderTransform = if ($n -eq 'Body') { New-Object Windows.Media.TranslateTransform } elseif ($n -eq 'Cape') { New-Object Windows.Media.RotateTransform($turns[$n][0], 1, -16) } else { New-Object Windows.Media.RotateTransform $turns[$n][0] }
            @{ Move = $part.RenderTransform; Property = if ($n -eq 'Body') { [Windows.Media.TranslateTransform]::YProperty } else { [Windows.Media.RotateTransform]::AngleProperty }; Run = $runs[$n] }
        }) + @(Get-Flash $hero)
}
# Wick's lights drift off behind while the rest of them slowly fades, then the light comes back.
$wick = $heroes[2]
$wick.Tag += @{ Move = $wick; Property = [Windows.UIElement]::OpacityProperty; Run = New-Run { param($a) 0.85 + 0.15 * [Math]::Cos($a) } 5000 }
foreach ($i in 0..4) {
    $light = [Windows.Markup.XamlReader]::Parse("<Ellipse xmlns='http://schemas.microsoft.com/winfx/2006/xaml/presentation' Width='11' Height='11' Opacity='0'><Ellipse.Fill><RadialGradientBrush><GradientStop Color='White'/><GradientStop Color='#FFD96B' Offset='0.35'/><GradientStop Color='#00FFB347' Offset='1'/></RadialGradientBrush></Ellipse.Fill></Ellipse>")
    $null = $wick.Children.Add($light); $drift = New-Object Windows.Media.TranslateTransform; $light.RenderTransform = $drift; $late = 2 * [Math]::PI * $i / 5
    $wick.Tag += @{ Move = $drift; Property = [Windows.Media.TranslateTransform]::XProperty; Run = New-Run { param($a) -4 - 7.5 * $a } 2200 $late },
    @{ Move = $drift; Property = [Windows.Media.TranslateTransform]::YProperty; Run = New-Run { param($a) -36 - 2 * $a + 7 * [Math]::Sin($a * 1.5 + $i * 2) }.GetNewClosure() 2200 $late },
    @{ Move = $light; Property = [Windows.UIElement]::OpacityProperty; Run = New-Run { param($a) [Math]::Sin($a / 2) } 2200 $late }
}

# A light edge makes each figure stand out: a white, slightly fatter copy behind it that shares its movements.
function Set-Edge($from, $copy) {
    if ($from -is [Windows.Shapes.Shape]) {
        if ("$($from.Stroke)" -notin '#FF0B0D14', '#FF8A90A0') { $copy.Visibility = 'Collapsed'; return }
        $copy.Fill = $copy.Stroke = [Windows.Media.Brushes]::White; $copy.StrokeThickness += 2.2
    }
    $copy.RenderTransform = $from.RenderTransform
    if ($from -is [Windows.Controls.Panel]) { for ($i = 0; $i -lt $from.Children.Count; $i++) { Set-Edge $from.Children[$i] $copy.Children[$i] } }
}
foreach ($hero in $heroes) {
    $moves = $hero.Tag; $hero.Tag = $null
    $copy = [Windows.Markup.XamlReader]::Parse([Windows.Markup.XamlWriter]::Save($hero)); $hero.Tag = $moves
    Set-Edge $hero $copy
    $copy.RenderTransform = [Windows.Media.Transform]::Identity   # the figure around it already sets the size
    $hero.Children.Insert(0, $copy)
}
$heroNames = @('F1 Car', 'Brontar', 'Wick', 'Selka', 'Kestrel')
}   # end 2D fallback heroes

# Your own pictures: every PNG in the pictures folder takes a turn too. Names starting with fly- glide flat with jet flames, the rest bounce.
function New-Picture($file) {
    $image = New-Object Windows.Media.Imaging.BitmapImage
    $image.BeginInit(); $image.CacheOption = 'OnLoad'; $image.UriSource = [Uri]$file.FullName; $image.EndInit(); $image.Freeze()
    $flies = $file.Name -like 'fly-*'
    $high = if ($flies) { 26 } else { 45 }; $wide = $high * $image.PixelWidth / $image.PixelHeight
    if ($wide -gt 84) { $high *= 84 / $wide; $wide = 84 }
    $who = New-Object Windows.Controls.Canvas; $body = New-Object Windows.Controls.Canvas; $null = $who.Children.Add($body)
    $shift = New-Object Windows.Media.TranslateTransform; $tilt = New-Object Windows.Media.RotateTransform(0, 0, $(if ($flies) { - $high / 2 } else { 0 }))
    $both = New-Object Windows.Media.TransformGroup; $both.Children.Add($tilt); $both.Children.Add($shift); $body.RenderTransform = $both
    $lift = if ($flies) { { param($a) -4 + 2 * [Math]::Sin($a) } } else { { param($a) -3 * [Math]::Abs([Math]::Sin($a)) } }
    $lean = if ($flies) { 3 } else { 4 }
    $moves = @(
        @{ Move = $shift; Property = [Windows.Media.TranslateTransform]::YProperty; Run = New-Run $lift $(if ($flies) { 1500 } else { 1000 }) }
        @{ Move = $tilt; Property = [Windows.Media.RotateTransform]::AngleProperty; Run = New-Run { param($a) $lean * [Math]::Cos($a) }.GetNewClosure() $(if ($flies) { 1500 } else { 1000 }) })
    if ($flies) {
        foreach ($i in 0, 1) {
            $jet = [Windows.Markup.XamlReader]::Parse("<Path xmlns='http://schemas.microsoft.com/winfx/2006/xaml/presentation' Data='M2,-3 C-7,-3.6 -13,-1 -20,0 C-13,1 -7,3.6 2,3 Z'><Path.Fill><LinearGradientBrush EndPoint='1,0'><GradientStop Color='#003FC8FF'/><GradientStop Color='#5FE0FF' Offset='0.6'/><GradientStop Color='White' Offset='1'/></LinearGradientBrush></Path.Fill></Path>")
            [Windows.Controls.Canvas]::SetLeft($jet, - $wide / 2); [Windows.Controls.Canvas]::SetTop($jet, - $high * (0.7, 0.35)[$i])
            $long = New-Object Windows.Media.ScaleTransform(0.2, 0.7); $jet.RenderTransform = $long; $null = $body.Children.Add($jet)
            $moves += @{ Move = $long; Property = [Windows.Media.ScaleTransform]::ScaleXProperty; Run = New-Run { param($a) 0.63 + 0.14 * [Math]::Sin($a) + 0.1 * [Math]::Sin(3 * $a) } 420 (3 * $i) }
        }
    }
    $view = New-Object Windows.Controls.Image -Property @{ Source = $image; Width = $wide; Height = $high }
    [Windows.Media.RenderOptions]::SetBitmapScalingMode($view, 'HighQuality')
    [Windows.Controls.Canvas]::SetLeft($view, - $wide / 2); [Windows.Controls.Canvas]::SetTop($view, - $high); $null = $body.Children.Add($view)
    $who.Tag = $moves
    $who
}
$pictures = foreach ($file in Get-ChildItem "$PSScriptRoot\pictures" -Filter *.png -ErrorAction Ignore) {
    try {
        $pic = New-Picture $file
        $heroNames += [IO.Path]::GetFileNameWithoutExtension($file.Name)
        $pic
    }
    catch { Write-Warning "Skipped picture $($file.Name): $_" }   # a broken file must not stop the player
}
if ($pictures) { $heroes = @($heroes) + @($pictures) }   # 3D models lead; any PNGs dropped into pictures\ join after them

$null = $ui.Progress.ApplyTemplate()
$stage = $ui.Progress.Template.FindName('Stage', $ui.Progress)

# Per-character vector trails & seek-burst effects (all inside existing 42px lane — zero size increase!).
function New-HeroOverlay($name) {
    $trail = New-Object Windows.Controls.Canvas -Property @{ IsHitTestVisible = $false; Opacity = 0 }
    $burst = New-Object Windows.Controls.Canvas -Property @{ IsHitTestVisible = $false; Opacity = 0 }
    $moves = @()
    switch -Wildcard ($name) {
        'Iron*' {
            # Glowing cyan plasma contrail behind Iron Man's boots + Mach ring burst on seek!
            $t = [Windows.Markup.XamlReader]::Parse("<Path xmlns='http://schemas.microsoft.com/winfx/2006/xaml/presentation' Data='M-18,-15 L-96,-15 L-96,-11 L-18,-11 Z'><Path.Fill><LinearGradientBrush StartPoint='0,0' EndPoint='1,0'><GradientStop Color='#005CEBFF' Offset='0'/><GradientStop Color='#855CEBFF' Offset='0.75'/><GradientStop Color='#F0FFFFFF' Offset='1'/></LinearGradientBrush></Path.Fill></Path>")
            $t2 = [Windows.Markup.XamlReader]::Parse("<Path xmlns='http://schemas.microsoft.com/winfx/2006/xaml/presentation' Data='M-22,-19 L-66,-19 M-20,-7 L-58,-7' Stroke='#655CEBFF' StrokeThickness='1' StrokeEndLineCap='Round'/>")
            $null = $trail.Children.Add($t); $null = $trail.Children.Add($t2)
            $ring = [Windows.Markup.XamlReader]::Parse("<Ellipse xmlns='http://schemas.microsoft.com/winfx/2006/xaml/presentation' Width='16' Height='28' Stroke='#A8F4FF' StrokeThickness='2' Canvas.Left='-18' Canvas.Top='-27'/>")
            $null = $burst.Children.Add($ring)
        }
        'Spider*' {
            # Crisp faint silver web-thread trail behind Spider-Man + web-zip star flash on seek!
            $w = [Windows.Markup.XamlReader]::Parse("<Path xmlns='http://schemas.microsoft.com/winfx/2006/xaml/presentation' Data='M-8,-14 Q-42,-19 -88,-10' Stroke='#70E8F2FF' StrokeThickness='0.9' StrokeDashArray='3 2'/>")
            $null = $trail.Children.Add($w)
            $star = [Windows.Markup.XamlReader]::Parse("<Path xmlns='http://schemas.microsoft.com/winfx/2006/xaml/presentation' Data='M0,-28 L2,-16 L14,-16 L3,-12 L8,-1 L0,-10 L-8,-1 L-3,-12 L-14,-16 L-2,-16 Z' Fill='#F0F6FF'/>")
            $null = $burst.Children.Add($star)
        }
        'Moon*' {
            # Soft drifting silver moon-dust sparkles trailing behind Moon Knight's cape!
            foreach ($i in 0..4) {
                $dot = [Windows.Markup.XamlReader]::Parse("<Ellipse xmlns='http://schemas.microsoft.com/winfx/2006/xaml/presentation' Width='3.2' Height='3.2' Fill='#E8F0FF' Opacity='0'/>")
                $dt = New-Object Windows.Media.TranslateTransform
                $dot.RenderTransform = $dt
                $null = $trail.Children.Add($dot)
                $late = 2 * [Math]::PI * $i / 5
                $moves += @{ Move = $dt; Property = [Windows.Media.TranslateTransform]::XProperty; Run = New-Run { param($a) -14 - 8 * $a }.GetNewClosure() 1800 $late },
                          @{ Move = $dt; Property = [Windows.Media.TranslateTransform]::YProperty; Run = New-Run { param($a) -16 - 2 * $a + 4 * [Math]::Sin($a * 2 + $i) }.GetNewClosure() 1800 $late },
                          @{ Move = $dot; Property = [Windows.UIElement]::OpacityProperty; Run = New-Run { param($a) 0.78 * [Math]::Sin($a / 2) }.GetNewClosure() 1800 $late }
            }
            $cres = [Windows.Markup.XamlReader]::Parse("<Path xmlns='http://schemas.microsoft.com/winfx/2006/xaml/presentation' Data='M-6,-26 A13,13 0 1 0 -6,-2 A9,11 0 1 1 -6,-26 Z' Fill='#EEF6FF'/>")
            $null = $burst.Children.Add($cres)
        }
        'Bat*' {
            # Subtle dark-cyan sprint speed-lines behind Batman + bat-gold spark on seek!
            $sl = [Windows.Markup.XamlReader]::Parse("<Path xmlns='http://schemas.microsoft.com/winfx/2006/xaml/presentation' Data='M-14,-21 L-58,-21 M-18,-13 L-48,-13 M-12,-5 L-42,-5' Stroke='#6582B4FF' StrokeThickness='1' StrokeEndLineCap='Round'/>")
            $null = $trail.Children.Add($sl)
            $gold = [Windows.Markup.XamlReader]::Parse("<Path xmlns='http://schemas.microsoft.com/winfx/2006/xaml/presentation' Data='M0,-24 L6,-15 L14,-17 L5,-11 L0,-6 L-5,-11 L-14,-17 L-6,-15 Z' Fill='#FFE27A'/>")
            $null = $burst.Children.Add($gold)
        }
        'Thor*' {
            # Flickering electric-cyan lightning arcs behind Thor + thunderbolt burst on seek!
            $arc = [Windows.Markup.XamlReader]::Parse("<Path xmlns='http://schemas.microsoft.com/winfx/2006/xaml/presentation' Data='M-16,-19 L-28,-13 L-22,-11 L-40,-4 L-33,-12 L-48,-6 M-18,-9 L-30,-4 L-26,-1 L-46,-2' Stroke='#B064EEFF' StrokeThickness='1.1' StrokeLineJoin='Bevel' Opacity='0'/>")
            $null = $trail.Children.Add($arc)
            $moves += @{ Move = $arc; Property = [Windows.UIElement]::OpacityProperty; Run = New-Run { param($a) [Math]::Pow((1 + [Math]::Cos($a)) / 2, 3) } 640 0 }
            $bolt = [Windows.Markup.XamlReader]::Parse("<Path xmlns='http://schemas.microsoft.com/winfx/2006/xaml/presentation' Data='M3,-29 L-6,-14 L1,-14 L-5,-1 L10,-17 L2,-17 L9,-29 Z' Fill='#E8FCFF' Stroke='#4CE8FF' StrokeThickness='1'/>")
            $null = $burst.Children.Add($bolt)
        }
        'Captain*' {
            # Patriotic red/white/blue slipstream ribbons + vibranium star-ring burst on seek!
            $r = [Windows.Markup.XamlReader]::Parse("<Path xmlns='http://schemas.microsoft.com/winfx/2006/xaml/presentation' Data='M-14,-21 L-52,-21' Stroke='#88EF4444' StrokeThickness='1.2' StrokeEndLineCap='Round'/>")
            $w = [Windows.Markup.XamlReader]::Parse("<Path xmlns='http://schemas.microsoft.com/winfx/2006/xaml/presentation' Data='M-18,-15 L-58,-15' Stroke='#88F8FAFC' StrokeThickness='1.1' StrokeEndLineCap='Round'/>")
            $b = [Windows.Markup.XamlReader]::Parse("<Path xmlns='http://schemas.microsoft.com/winfx/2006/xaml/presentation' Data='M-12,-9 L-46,-9' Stroke='#883B82F6' StrokeThickness='1.2' StrokeEndLineCap='Round'/>")
            $null = $trail.Children.Add($r); $null = $trail.Children.Add($w); $null = $trail.Children.Add($b)
            $shield = [Windows.Markup.XamlReader]::Parse("<Grid xmlns='http://schemas.microsoft.com/winfx/2006/xaml/presentation' Width='22' Height='22' Canvas.Left='-11' Canvas.Top='-25'><Ellipse Stroke='#EF4444' StrokeThickness='2.6'/><Ellipse Margin='3' Stroke='#F8FAFC' StrokeThickness='2.2'/><Ellipse Margin='6' Fill='#1D4ED8'/><Path Data='M11,7 L12.2,10.2 L15.5,10.2 L12.8,12.1 L13.8,15.3 L11,13.4 L8.2,15.3 L9.2,12.1 L6.5,10.2 L9.8,10.2 Z' Fill='#FFFFFF'/></Grid>")
            $null = $burst.Children.Add($shield)
        }
        'Scarlet*' {
            # Drifting crimson Chaos Magic sparks + glowing ruby hexagon burst on seek!
            foreach ($i in 0..4) {
                $dot = [Windows.Markup.XamlReader]::Parse("<Ellipse xmlns='http://schemas.microsoft.com/winfx/2006/xaml/presentation' Width='3.6' Height='3.6' Fill='#FF4772' Opacity='0'/>")
                $dt = New-Object Windows.Media.TranslateTransform
                $dot.RenderTransform = $dt
                $null = $trail.Children.Add($dot)
                $late = 2 * [Math]::PI * $i / 5
                $moves += @{ Move = $dt; Property = [Windows.Media.TranslateTransform]::XProperty; Run = New-Run { param($a) -12 - 9 * $a }.GetNewClosure() 1500 $late },
                          @{ Move = $dt; Property = [Windows.Media.TranslateTransform]::YProperty; Run = New-Run { param($a) -18 + 5 * [Math]::Sin($a * 2 + $i) }.GetNewClosure() 1500 $late },
                          @{ Move = $dot; Property = [Windows.UIElement]::OpacityProperty; Run = New-Run { param($a) 0.85 * [Math]::Sin($a / 2) }.GetNewClosure() 1500 $late }
            }
            $hex = [Windows.Markup.XamlReader]::Parse("<Polygon xmlns='http://schemas.microsoft.com/winfx/2006/xaml/presentation' Points='0,-27 11,-20 11,-8 0,-1 -11,-8 -11,-20' Stroke='#FF3366' StrokeThickness='2' Fill='#40FF1E56'/>")
            $null = $burst.Children.Add($hex)
        }
        'Doctor*' {
            # Drifting golden Eldritch embers + spinning mandala burst on seek!
            foreach ($i in 0..4) {
                $dot = [Windows.Markup.XamlReader]::Parse("<Ellipse xmlns='http://schemas.microsoft.com/winfx/2006/xaml/presentation' Width='3' Height='3' Fill='#FFD060' Opacity='0'/>")
                $dt = New-Object Windows.Media.TranslateTransform
                $dot.RenderTransform = $dt
                $null = $trail.Children.Add($dot)
                $late = 2 * [Math]::PI * $i / 5
                $moves += @{ Move = $dt; Property = [Windows.Media.TranslateTransform]::XProperty; Run = New-Run { param($a) -14 - 8 * $a }.GetNewClosure() 1700 $late },
                          @{ Move = $dt; Property = [Windows.Media.TranslateTransform]::YProperty; Run = New-Run { param($a) -16 - 2 * $a + 4 * [Math]::Cos($a * 2 + $i) }.GetNewClosure() 1700 $late },
                          @{ Move = $dot; Property = [Windows.UIElement]::OpacityProperty; Run = New-Run { param($a) 0.85 * [Math]::Sin($a / 2) }.GetNewClosure() 1700 $late }
            }
            $mandala = [Windows.Markup.XamlReader]::Parse("<Grid xmlns='http://schemas.microsoft.com/winfx/2006/xaml/presentation' Width='24' Height='24' Canvas.Left='-12' Canvas.Top='-26'><Ellipse Stroke='#FBBF24' StrokeThickness='1.8'/><Rectangle Margin='4' Stroke='#FDE68A' StrokeThickness='1.2'/><Rectangle Margin='4' Stroke='#F59E0B' StrokeThickness='1.2' RenderTransformOrigin='0.5,0.5'><Rectangle.RenderTransform><RotateTransform Angle='45'/></Rectangle.RenderTransform></Rectangle></Grid>")
            $null = $burst.Children.Add($mandala)
        }
        'Black*' {
            # Violet kinetic energy sparks + purple vibranium shockwave burst on seek!
            foreach ($i in 0..3) {
                $dot = [Windows.Markup.XamlReader]::Parse("<Ellipse xmlns='http://schemas.microsoft.com/winfx/2006/xaml/presentation' Width='3.2' Height='3.2' Fill='#C084FC' Opacity='0'/>")
                $dt = New-Object Windows.Media.TranslateTransform
                $dot.RenderTransform = $dt
                $null = $trail.Children.Add($dot)
                $late = 2 * [Math]::PI * $i / 4
                $moves += @{ Move = $dt; Property = [Windows.Media.TranslateTransform]::XProperty; Run = New-Run { param($a) -10 - 10 * $a }.GetNewClosure() 1100 $late },
                          @{ Move = $dt; Property = [Windows.Media.TranslateTransform]::YProperty; Run = New-Run { param($a) -14 + 4 * [Math]::Sin($a * 2 + $i) }.GetNewClosure() 1100 $late },
                          @{ Move = $dot; Property = [Windows.UIElement]::OpacityProperty; Run = New-Run { param($a) 0.82 * [Math]::Sin($a / 2) }.GetNewClosure() 1100 $late }
            }
            $wave = [Windows.Markup.XamlReader]::Parse("<Ellipse xmlns='http://schemas.microsoft.com/winfx/2006/xaml/presentation' Width='22' Height='22' Stroke='#C084FC' StrokeThickness='2.4' Fill='#309333EA' Canvas.Left='-11' Canvas.Top='-25'/>")
            $null = $burst.Children.Add($wave)
        }
        'Loki*' {
            # Drifting emerald-gold mischief sparks + glowing green-gold rune diamond burst on seek!
            foreach ($i in 0..4) {
                $col = if ($i % 2 -eq 0) { '#38FF8A' } else { '#F4CE52' }
                $dot = [Windows.Markup.XamlReader]::Parse("<Ellipse xmlns='http://schemas.microsoft.com/winfx/2006/xaml/presentation' Width='3.2' Height='3.2' Fill='$col' Opacity='0'/>")
                $dt = New-Object Windows.Media.TranslateTransform
                $dot.RenderTransform = $dt
                $null = $trail.Children.Add($dot)
                $late = 2 * [Math]::PI * $i / 5
                $moves += @{ Move = $dt; Property = [Windows.Media.TranslateTransform]::XProperty; Run = New-Run { param($a) -12 - 9 * $a }.GetNewClosure() 1550 $late },
                          @{ Move = $dt; Property = [Windows.Media.TranslateTransform]::YProperty; Run = New-Run { param($a) -16 + 5 * [Math]::Sin($a * 2 + $i) }.GetNewClosure() 1550 $late },
                          @{ Move = $dot; Property = [Windows.UIElement]::OpacityProperty; Run = New-Run { param($a) 0.86 * [Math]::Sin($a / 2) }.GetNewClosure() 1550 $late }
            }
            $rune = [Windows.Markup.XamlReader]::Parse("<Polygon xmlns='http://schemas.microsoft.com/winfx/2006/xaml/presentation' Points='0,-28 11,-14 0,0 -11,-14' Stroke='#F4CE52' StrokeThickness='2' Fill='#4522E57A'/>")
            $null = $burst.Children.Add($rune)
        }
    }
    $bs = New-Object Windows.Media.ScaleTransform(0.5, 0.5, 0, -14)
    $burst.RenderTransform = $bs
    $burst.Tag = $bs
    @{ Trail = $trail; Burst = $burst; Moves = $moves }
}

$heroOverlays = @()
for ($hi = 0; $hi -lt $heroes.Count; $hi++) {
    $ov = New-HeroOverlay $heroNames[$hi]
    $wrap = New-Object Windows.Controls.Canvas -Property @{ IsHitTestVisible = $false }
    $null = $wrap.Children.Add($ov.Trail)
    $null = $wrap.Children.Add($ov.Burst)
    $null = $wrap.Children.Add($heroes[$hi])
    $wrap.Tag = @($heroes[$hi].Tag) + @($ov.Moves)
    $heroOverlays += $ov
    $heroes[$hi] = $wrap
}

function Trigger-SeekBurst {
    $ov = $script:heroOverlays[$script:heroNow]
    if (-not $ov) { return }
    Start-Fade $ov.Burst ([Windows.UIElement]::OpacityProperty) 0 420 0.95
    $sc = $ov.Burst.Tag
    Start-Fade $sc ([Windows.Media.ScaleTransform]::ScaleXProperty) 1.65 420 0.55
    Start-Fade $sc ([Windows.Media.ScaleTransform]::ScaleYProperty) 1.45 420 0.55
}

# Song-mood & album-art color matching (exact title -> mood keywords + cover color -> live audio energy + cover color!).
$autoMood = $true
$autoCycle = $false
$cycleSeconds = 20
$heroDeckIdx = 0
$moodCursors = @{}
$nextHeroAt = [DateTime]::Now.AddSeconds($cycleSeconds)
$songMatchMode = 'auto'   # 'exact' | 'mood' | 'auto'
$songMoodPool = @()
$songCoverCols = @()
$songHeroLocked = $false
$songEnergyAvg = 0.0
$energySamples = 0
$energyTierNow = -1

# Signature hero RGB colors (used to match the 3D hero to the song's album-art palette!).
$heroPalette = @{
    'Thor'            = @(76, 224, 255)   # electric storm cyan
    'Scarlet Witch'   = @(245, 32, 108)   # crimson / ruby-magenta
    'Doctor Strange'  = @(246, 180, 42)   # golden amber
    'Loki'            = @(34, 212, 116)   # emerald green
    'Captain America' = @(42, 112, 238)   # royal blue
    'Black Panther'   = @(168, 82, 248)   # vibrant violet / purple
    'Iron Man'        = @(242, 118, 36)   # hot red-orange / arc gold
    'Spider-Man'      = @(235, 58, 58)    # classic bright red
    'Moon Knight'     = @(226, 232, 244)  # silver / moonlight white
    'Batman'          = @(52, 60, 76)     # dark charcoal / midnight slate
}

function ConvertTo-Hsv($r, $g, $b) {
    $rf = $r / 255.0; $gf = $g / 255.0; $bf = $b / 255.0
    $max = [Math]::Max($rf, [Math]::Max($gf, $bf))
    $min = [Math]::Min($rf, [Math]::Min($gf, $bf))
    $d = $max - $min
    $h = 0.0
    if ($d -gt 0.0001) {
        if ($max -eq $rf) { $h = 60.0 * ((($gf - $bf) / $d) % 6) }
        elseif ($max -eq $gf) { $h = 60.0 * ((($bf - $rf) / $d) + 2) }
        else { $h = 60.0 * ((($rf - $gf) / $d) + 4) }
        if ($h -lt 0) { $h += 360.0 }
    }
    $s = if ($max -gt 0.0001) { $d / $max } else { 0.0 }
    return @($h, $s, $max)
}

function Get-HeroEnergyPool([int]$tier) {
    switch ($tier) {
        3 { return @('Thor', 'Black Panther', 'Batman') }                     # Loud / Aggressive!
        2 { return @('Scarlet Witch', 'Captain America', 'Iron Man') }        # Punchy / Intense!
        1 { return @('Doctor Strange', 'Loki', 'Spider-Man') }                # Groovy / Mystic!
        default { return @('Moon Knight', 'Doctor Strange') }                 # Calm / Soft!
    }
}

function Pick-BestColorHero([object[]]$coverCols, [string[]]$poolNames, [int]$energyTier = -1) {
    $cands = @()
    if ($poolNames -and $poolNames.Count -gt 0) {
        foreach ($n in $poolNames) {
            for ($i = 0; $i -lt $heroNames.Count; $i++) { if ($heroNames[$i] -like "$n*" -and $cands -notcontains $i) { $cands += $i } }
        }
    }
    if ($cands.Count -eq 0) { $cands = 0..($heroNames.Count - 1) }
    if (-not $coverCols -or $coverCols.Count -eq 0) {
        $bKey = if ($poolNames -and $poolNames.Count -gt 0) { ($poolNames -join '|') } else { 'all' }
        return (Pick-HeroFromPool $bKey $poolNames)
    }
    $c0 = $coverCols[0]
    $chsv = ConvertTo-Hsv $c0.R $c0.G $c0.B
    $cHue = $chsv[0]; $cSat = $chsv[1]; $cVal = $chsv[2]
    $tierPool = if ($energyTier -ge 0) { Get-HeroEnergyPool $energyTier } else { @() }

    $bestIdx = $cands[0]; $bestScore = 1e9
    foreach ($idx in $cands) {
        $hn = $heroNames[$idx]
        $rgb = $script:heroPalette[$hn]
        if (-not $rgb) { continue }
        $hhsv = ConvertTo-Hsv $rgb[0] $rgb[1] $rgb[2]
        $score = 0.0
        if ($cSat -lt 0.22) {
            # Neutral / monochrome cover art: bright white/silver -> Moon Knight, dark charcoal -> Batman
            $score = [Math]::Abs($cVal - $hhsv[2]) * 120.0 + $hhsv[1] * 45.0
        } else {
            # Vivid cover art: favor circular hue match + mild saturation/value alignment
            $dh = [Math]::Abs($cHue - $hhsv[0])
            if ($dh -gt 180.0) { $dh = 360.0 - $dh }
            $score = $dh + [Math]::Abs($cSat - $hhsv[1]) * 38.0 + [Math]::Abs($cVal - $hhsv[2]) * 18.0
            if ($hhsv[1] -lt 0.20) { $score += 65.0 }  # keep vivid covers off monochrome heroes
        }
        # Give a bonus when the hero also fits the live audio energy tier (e.g. aggressive -> Thor/Panther/Batman!)
        if ($tierPool.Count -gt 0 -and ($tierPool -contains $hn)) { $score -= 28.0 }
        if ($score -lt $bestScore) { $bestScore = $score; $bestIdx = $idx }
    }
    if ($poolNames -and $poolNames.Count -gt 0 -and $bestScore -gt 95.0) { return $cands[0] }
    return $bestIdx
}

function Apply-SongColorHero([object[]]$coverCols) {
    $script:songCoverCols = @($coverCols)
    if ($script:songHeroLocked -or -not $script:autoMood -or -not $script:songKey -or $script:songKey -eq 'none') { return }
    if ($script:songMatchMode -eq 'exact') { $script:songHeroLocked = $true; return }
    $tier = if ($script:energySamples -ge 12) {
        if ($script:songEnergyAvg -ge 0.74) { 3 } elseif ($script:songEnergyAvg -ge 0.56) { 2 } elseif ($script:songEnergyAvg -ge 0.36) { 1 } else { 0 }
    } else { -1 }
    if ($script:songMatchMode -eq 'mood' -and $script:songMoodPool.Count -gt 0) {
        Set-Hero (Pick-BestColorHero $coverCols $script:songMoodPool $tier)
    } else {
        Set-Hero (Pick-BestColorHero $coverCols @() $tier)
    }
    # Lock the chosen hero for the entire song so it never flips back and forth while lyrics play!
    $script:songHeroLocked = $true
}

function Pick-HeroFromPool([string]$bucket, [string[]]$names) {
    $avail = @()
    if ($names -and $names.Count -gt 0) {
        foreach ($n in $names) {
            for ($i = 0; $i -lt $heroNames.Count; $i++) {
                if ($heroNames[$i] -like "$n*" -and $avail -notcontains $i) { $avail += $i }
            }
        }
    }
    if ($avail.Count -eq 0) { return 0 }
    if (-not $script:moodCursors.ContainsKey($bucket)) { $script:moodCursors[$bucket] = 0 }
    $cur = [int]$script:moodCursors[$bucket]
    $chosen = $avail[$cur % $avail.Count]
    $script:moodCursors[$bucket] = ($cur + 1) % $avail.Count
    return $chosen
}

function Get-MoodHero($key) {
    $k = "$key".ToLowerInvariant()
    $script:songMatchMode = 'exact'
    $script:songMoodPool = @()
    # 1. Exact character / theme matches always win immediately
    if ($k -match 'thor|mjolnir|stormbreaker|asgard|odin|valhalla|thunderstruck|immigrant song') { return (Pick-HeroFromPool 'ex-thor' @('Thor')) }
    if ($k -match 'wanda|scarlet witch|maximoff|westview|multiverse of madness|chaos magic') { return (Pick-HeroFromPool 'ex-wanda' @('Scarlet Witch')) }
    if ($k -match 'doctor strange|dr\.? strange|sorcerer|agamotto|kamar|dormammu|eye of time|sanctum') { return (Pick-HeroFromPool 'ex-strange' @('Doctor Strange')) }
    if ($k -match 'loki|glorious purpose|scepter|tesseract|jotunheim|\btva\b|god of mischief') { return (Pick-HeroFromPool 'ex-loki' @('Loki')) }
    if ($k -match 'captain america|steve rogers|star spangled|first avenger') { return (Pick-HeroFromPool 'ex-cap' @('Captain America')) }
    if ($k -match 'black panther|wakanda|vibranium|pray for me|all the stars|tchalla|killmonger') { return (Pick-HeroFromPool 'ex-panther' @('Black Panther')) }
    if ($k -match 'iron man|tony stark|jarvis|arc reactor|back in black|shoot to thrill') { return (Pick-HeroFromPool 'ex-iron' @('Iron Man')) }
    if ($k -match 'spider|spidey|sunflower|peter parker|miles morales|whats up danger') { return (Pick-HeroFromPool 'ex-spider' @('Spider-Man')) }
    if ($k -match 'moon knight|khonshu|marc spector|a man without love') { return (Pick-HeroFromPool 'ex-moon' @('Moon Knight')) }
    if ($k -match 'batman|gotham|bruce wayne|dark knight|something in the way|joker') { return (Pick-HeroFromPool 'ex-bat' @('Batman')) }

    # 2. Broad song-mood / genre matching (word-bounded so e.g. "Rocky-Shiv" never matches "rock"!)
    $script:songMatchMode = 'mood'
    if ($k -match '\b(aggressive|rage|angry|fury|beast|monster|thunder|storm|lightning|viking|battle|war|warrior|mass|bgm|entry|rudra|tandav|shiva|mahadev|rakshasa|demon|hell|metal|rock|heavy|phonk|drill|gangster|savage|hunt|kill|qatal|katal|badmash|shoorveer|sher|baadshah|blood|revenge|aarambh|aari|kuthu|dhurandhar|banger|strike|slayer|wrath|danger|workout|gym|attack|fight|smash|drop|beast mode)\b') {
        $script:songMoodPool = @('Thor', 'Black Panther', 'Batman')
        return (Pick-HeroFromPool 'aggressive' $script:songMoodPool)
    }
    if ($k -match '\b(witch|curse|hex|chaos|crimson|ruby|wicked|toxic|venom|poison|haunt|obsession|madness|devil|psycho|dark|shadow|evil|villain|mischief|illusion|tricks|slick|swag|attitude|mafia|don|bad guy|badman|cunning|trap|fa9la)\b') {
        $script:songMoodPool = @('Scarlet Witch', 'Loki')
        return (Pick-HeroFromPool 'dark-magic' $script:songMoodPool)
    }
    if ($k -match '\b(hero|anthem|glory|honor|brave|march|soldier|freedom|victory|champion|legend|rise|unstoppable|invincible|courage|epic|pride|salute|shield|rocket|turbo|boost|electric|laser|neon|techno|edm|cyber|future|iron|steel|titanium|power|fire|burn|hype)\b') {
        $script:songMoodPool = @('Captain America', 'Iron Man')
        return (Pick-HeroFromPool 'heroic' $script:songMoodPool)
    }
    if ($k -match '\b(strange|mystic|cosmos|cosmic|galaxy|universe|space|planet|astral|time|portal|wizard|magic|spell|orbit|aurora|zen|meditation|instrumental|orchestra|interstellar|echo|ethereal|spirit|miracle|mystery|nebula|horizon|voyage|odyssey|synth)\b') {
        $script:songMoodPool = @('Doctor Strange', 'Moon Knight')
        return (Pick-HeroFromPool 'mystic' $script:songMoodPool)
    }
    if ($k -match '\b(happy|party|dance|nach|disco|dj|club|groove|funk|pop|summer|sunny|smile|joy|jump|bounce|vibe|candy|sweet|celebrate|bhangra|garba|weekend|feel good|clap|shake|uptown|sugar|honey|fun)\b') {
        $script:songMoodPool = @('Spider-Man', 'Iron Man')
        return (Pick-HeroFromPool 'party' $script:songMoodPool)
    }
    if ($k -match '\b(sad|cry|tear|broken|alone|lonely|empty|hurt|pain|lost|miss|goodbye|farewell|yaad|dard|judai|bewafa|tanha|khamosh|lofi|lo-fi|chill|calm|soft|slow|sleep|rain|night|midnight|moon|soul|acoustic|ballad|melancholy|ishq|pyaar|dil|mohabbat|ranjheya|humnava|romantic|love|heart|whisper|dream)\b') {
        $script:songMoodPool = @('Moon Knight', 'Doctor Strange')
        return (Pick-HeroFromPool 'calm' $script:songMoodPool)
    }

    # 3. No keyword match yet -> let album-art color + live audio energy pick the best hero!
    $script:songMatchMode = 'auto'
    $script:songMoodPool = @()
    $idx = $script:heroDeckIdx % [Math]::Max(1, $heroes.Count)
    $script:heroDeckIdx = ($script:heroDeckIdx + 1) % [Math]::Max(1, $heroes.Count)
    return $idx
}

function Update-MoodByEnergy($energy) {
    if ($script:songHeroLocked -or -not $script:autoMood -or $script:songMatchMode -ne 'auto' -or -not $script:songKey -or $script:songKey -eq 'none') { return }
    if ($energy -lt 0.04) { return }
    $script:energySamples++
    if ($script:energySamples -eq 1) { $script:songEnergyAvg = $energy }
    else {
        $alpha = if ($script:energySamples -le 30) { 0.14 } else { 0.04 }
        $script:songEnergyAvg = $script:songEnergyAvg * (1.0 - $alpha) + $energy * $alpha
    }
    if ($script:energySamples -lt 35) { return }
    $avg = $script:songEnergyAvg
    $tier = if ($avg -ge 0.74) { 3 } elseif ($avg -ge 0.56) { 2 } elseif ($avg -ge 0.36) { 1 } else { 0 }
    $script:energyTierNow = $tier
    if ($script:songCoverCols -and $script:songCoverCols.Count -gt 0) {
        Set-Hero (Pick-BestColorHero $script:songCoverCols @() $tier)
    } else {
        Set-Hero (Pick-HeroFromPool "en-$tier" (Get-HeroEnergyPool $tier))
    }
    # Decide ONCE per song and lock immediately (no mid-song flipping when verses/choruses change!).
    $script:songHeroLocked = $true
}

$heroNow = 0
$null = $stage.Children.Add($heroes[0])
$heroScale = New-Object Windows.Media.ScaleTransform(1, 1, 0, -14)
$stage.RenderTransform = $heroScale
# The heroes match the song's mood & album-art color (plus live audio energy), with an optional 20s showcase cycle.
function Move-Hero($on) {
    foreach ($j in $heroes[$script:heroNow].Tag) { $j.Move.BeginAnimation($j.Property, $(if ($on) { $j.Run } else { $null })) }
    $ov = $script:heroOverlays[$script:heroNow]
    if ($ov) { Start-Fade $ov.Trail ([Windows.UIElement]::OpacityProperty) $(if ($on) { 0.85 } else { 0 }) 300 }
}
function Set-Hero($index) {
    if ($heroes.Count -eq 0) { return }
    $next = (($index % $heroes.Count) + $heroes.Count) % $heroes.Count
    $script:nextHeroAt = [DateTime]::Now.AddSeconds($script:cycleSeconds)
    if ($next -eq $script:heroNow -and $stage.Children.Count -gt 0) { return }
    Move-Hero $false
    $script:heroNow = $next
    $stage.Children.Clear()
    $null = $stage.Children.Add($heroes[$script:heroNow])
    Move-Hero ($script:moving -and $script:open)
}
function Switch-Hero {
    $script:songEnergyAvg = 0.0
    $script:energySamples = 0
    $script:energyTierNow = -1
    $script:songCoverCols = @()
    $script:songHeroLocked = $false
    if ($script:autoMood -and $script:songKey -and $script:songKey -ne 'none') {
        $picked = Get-MoodHero $script:songKey
        if ($script:songMatchMode -eq 'exact') {
            Set-Hero $picked
            $script:songHeroLocked = $true
        } elseif ($script:songMatchMode -eq 'mood') {
            Set-Hero $picked
            # Stay unlocked only until the first cover art arrives to refine color within the mood pool.
        } else {
            # Wait briefly for cover art or initial audio energy to lock one single hero without flickering.
            Set-Hero $picked
        }
    } else {
        Set-Hero ($script:heroNow + 1)
        $script:songHeroLocked = $true
    }
}

# Right-click Character submenu (10 3D heroes + mood/color match + optional 20s cycle + next).
if ($ui.CharacterMenu -and $heroes.Count -gt 0) {
    for ($hi = 0; $hi -lt $heroes.Count; $hi++) {
        $mi = New-Object Windows.Controls.MenuItem -Property @{ Header = $heroNames[$hi]; Tag = $hi }
        $mi.Add_Click({ param($s, $e) Set-Hero ([int]$s.Tag); $script:songHeroLocked = $true })
        $null = $ui.CharacterMenu.Items.Add($mi)
    }
    $null = $ui.CharacterMenu.Items.Add((New-Object Windows.Controls.Separator))
    $moodMi = New-Object Windows.Controls.MenuItem -Property @{ Header = 'Match song mood & color'; IsCheckable = $true; IsChecked = $true }
    $moodMi.Add_Click({ param($s, $e) $script:autoMood = [bool]$s.IsChecked })
    $null = $ui.CharacterMenu.Items.Add($moodMi)
    $cycleMi = New-Object Windows.Controls.MenuItem -Property @{ Header = "Cycle heroes every ${cycleSeconds}s"; IsCheckable = $true; IsChecked = $false }
    $cycleMi.Add_Click({ param($s, $e) $script:autoCycle = [bool]$s.IsChecked; $script:nextHeroAt = [DateTime]::Now.AddSeconds($script:cycleSeconds) })
    $null = $ui.CharacterMenu.Items.Add($cycleMi)
    $nextMi = New-Object Windows.Controls.MenuItem -Property @{ Header = 'Next character' }
    $nextMi.Add_Click({ Set-Hero ($script:heroNow + 1); $script:songHeroLocked = $true })
    $null = $ui.CharacterMenu.Items.Add($nextMi)
}

# Right-click Sleep Timer submenu (Option 5)
$sleepUntil = $null
function Set-SleepTimer($mins) {
    if ($mins -le 0) { $script:sleepUntil = $null; Show-Peek 0xE708 'Sleep timer cancelled'; return }
    $script:sleepUntil = [DateTime]::Now.AddMinutes($mins)
    Show-Peek 0xE708 "Sleep timer: ${mins}m"
}
if ($ui.SleepMenu) {
    foreach ($m in 15, 30, 60) {
        $smi = New-Object Windows.Controls.MenuItem -Property @{ Header = "$m minutes"; Tag = $m }
        $smi.Add_Click({ param($s, $e) Set-SleepTimer ([int]$s.Tag) })
        $null = $ui.SleepMenu.Items.Add($smi)
    }
    $null = $ui.SleepMenu.Items.Add((New-Object Windows.Controls.Separator))
    $cmi = New-Object Windows.Controls.MenuItem -Property @{ Header = 'Cancel timer' }
    $cmi.Add_Click({ Set-SleepTimer 0 })
    $null = $ui.SleepMenu.Items.Add($cmi)
}

# Karaoke gradient brush for current lyric line (Option 2)
$lyricFillStop = New-Object Windows.Media.GradientStop([Windows.Media.ColorConverter]::ConvertFromString('#7BE8FF'), 0.0)
$lyricEdgeStop = New-Object Windows.Media.GradientStop([Windows.Media.Color]::FromArgb(165, 255, 255, 255), 0.06)
$lyricBrush = New-Object Windows.Media.LinearGradientBrush -Property @{
    StartPoint = '0,0'; EndPoint = '1,0'
    GradientStops = [Windows.Media.GradientStop[]]($lyricFillStop, $lyricEdgeStop)
}
$ui.Line.Foreground = $lyricBrush
$ui.Line.RenderTransform = New-Object Windows.Media.TranslateTransform

# Real audio-reactive bar state (Option 1) — smoothing runs in compiled C# to stay ultra-light.
$barScales = @($bars | ForEach-Object { $_.RenderTransform })
$lastBorderOp = 1.0
function Update-AudioBars {
    if (-not $script:moving) { return }
    $limit = if ($script:open) { $barScales.Count } else { 3 }
    $lvls = [MusicDot.AudioMeter]::StepBars($limit)
    for ($i = 0; $i -lt $limit; $i++) { $barScales[$i].ScaleY = $lvls[$i] }
    $energy = [MusicDot.AudioMeter]::LastEnergy
    Update-MoodByEnergy $energy
    $op = 0.78 + 0.22 * $energy
    if ([Math]::Abs($op - $script:lastBorderOp) -ge 0.015) {
        $script:lastBorderOp = $op
        $ui.Island.BorderBrush.Opacity = $op
    }
    if ($script:open) {
        $hs = 1.0 + 0.055 * $energy
        $heroScale.ScaleX = $hs; $heroScale.ScaleY = $hs
    }
}

$audioTimer = New-Object Windows.Threading.DispatcherTimer
$audioTimer.Interval = [TimeSpan]::FromMilliseconds(50)
$audioTimer.Add_Tick({ try { Update-AudioBars } catch { } })

function New-Loop($from, $to, $ms, $reverse) {
    $a = New-Object Windows.Media.Animation.DoubleAnimation($from, $to, [Windows.Duration][TimeSpan]::FromMilliseconds($ms))
    $a.AutoReverse = $reverse
    $a.RepeatBehavior = [Windows.Media.Animation.RepeatBehavior]::Forever
    [Windows.Media.Animation.Timeline]::SetDesiredFrameRate($a, 30)   # silky smooth on GPU, still light
    $a
}

$moving = $false
function Set-Motion($on) {
    $on = $on -and [Windows.SystemParameters]::ClientAreaAnimation
    if ($on -eq $script:moving) { return }
    $script:moving = $on
    if ($on) {
        $audioTimer.Start()
    } else {
        $audioTimer.Stop()
        foreach ($bs in $barScales) { $bs.ScaleY = 0.28 }
        $script:lastBorderOp = 1.0
        $ui.Island.BorderBrush.Opacity = 1.0
        $heroScale.ScaleX = 1.0; $heroScale.ScaleY = 1.0
    }
    $a = if ($on) { New-Loop 0 360 8000 $false } else { $null }
    $spin.BeginAnimation([Windows.Media.RotateTransform]::AngleProperty, $a)
    $a = if ($on -and $script:open) { New-Loop 0 90 3000 $false } else { $null }
    $flow.BeginAnimation([Windows.Media.TranslateTransform]::XProperty, $a)
    Move-Hero ($on -and $script:open)
}

function Format-Time($seconds) {
    $t = [TimeSpan]::FromSeconds($seconds)
    if ($t.TotalHours -ge 1) { $t.ToString('h\:mm\:ss') } else { $t.ToString('m\:ss') }
}

# Never take keyboard focus and stay out of Alt+Tab.
$win.Add_SourceInitialized({
        $h = (New-Object Windows.Interop.WindowInteropHelper $win).Handle
        $style = [MusicDot.Native]::GetWindowLong($h, -20)
        $null = [MusicDot.Native]::SetWindowLong($h, -20, $style -bor 0x08000000 -bor 0x80)
    })

$session = $null; $open = $false; $songKey = ''; $artTicks = 0
$propsTask = $null; $artTask = $null
$desk = $false; $lastHover = [DateTime]::Now

function Start-Fade($element, $property, $to, $ms, $from) {
    if (-not [Windows.SystemParameters]::ClientAreaAnimation) { $ms = 0 }
    $a = New-Object Windows.Media.Animation.DoubleAnimation($to, [Windows.Duration][TimeSpan]::FromMilliseconds($ms))
    if ($null -ne $from) { $a.From = $from }
    $a.EasingFunction = New-Object Windows.Media.Animation.QuinticEase -Property @{ EasingMode = 'EaseOut' }
    $element.BeginAnimation($property, $a)
}

function Get-PlayerHeight {
    if ($searching) {
        $ui.Search.Measure((New-Object Windows.Size(($PlayerWidth - 24), [double]::PositiveInfinity)))
        $PlayerHeight + $ui.Search.DesiredSize.Height
    }
    elseif ($lyrics.Count) {
        $ui.Lyrics.Measure((New-Object Windows.Size(($PlayerWidth - 22), [double]::PositiveInfinity)))
        $PlayerHeight + [Math]::Max($LyricsHeight, [Math]::Ceiling($ui.Lyrics.DesiredSize.Height) + 2)
    } else { $PlayerHeight }
}

# Search takes the place of the lyrics while it is open.
function Update-Layout {
    $ui.Search.Visibility = if ($searching) { 'Visible' } else { 'Collapsed' }
    $ui.Lyrics.Visibility = if ($lyrics.Count -and -not $searching) { 'Visible' } else { 'Collapsed' }
    if ($open) { Start-Fade $ui.Island ([Windows.FrameworkElement]::HeightProperty) (Get-PlayerHeight) 380 }
}

function Set-IslandSize($w, $h) {
    Start-Fade $ui.Island ([Windows.FrameworkElement]::WidthProperty) $w 380
    Start-Fade $ui.Island ([Windows.FrameworkElement]::HeightProperty) $h 380
}

# The dot widens for a moment to show one short line. The open player already shows more, so it is left alone.
$peekUntil = $null
function Show-Peek($icon, $text) {
    if ($open) { return }
    $ui.PeekIcon.Text = [string][char]$icon
    $ui.PeekText.Text = $text
    $ui.Dot.Visibility = 'Collapsed'; $ui.Peek.Visibility = 'Visible'
    $ui.Peek.Measure((New-Object Windows.Size([double]::PositiveInfinity, [double]::PositiveInfinity)))
    Set-IslandSize ($ui.Peek.DesiredSize.Width + 3) 26
    Start-Fade $ui.Peek ([Windows.UIElement]::OpacityProperty) 1 300 0
    $script:peekUntil = [DateTime]::Now.AddSeconds($PeekSeconds)
}

$lastPower = $null; $lastCharge = 100
function Update-Power {
    $ps = [MusicDot.SysInfo]::PowerStatus()
    $power = if ($ps[0] -eq 1) { 'Online' } else { 'Offline' }; $charge = $ps[1]
    if ($script:lastPower -and $power -ne $script:lastPower) {
        if ($power -eq 'Online') { Show-Peek 0xE945 "Charging $charge%" } else { Show-Peek 0xE83F "On battery $charge%" }
    }
    elseif ($power -eq 'Offline' -and $charge -le $LowBattery -and $script:lastCharge -gt $LowBattery) {
        Show-Peek 0xE7BA "Battery low $charge%"
    }
    $script:lastPower = $power; $script:lastCharge = $charge
}

# Bluetooth earbuds send their battery level a moment after they connect, so the pop-up waits for it.
$buds = $null; $newBuds = $null; $budsDue = $null
function Update-Buds {
    $on = @([MusicDot.Buds]::Connected()) + @([MusicDot.Buds]::Wired())
    if ($null -ne $script:buds) {
        foreach ($b in $on) { if ($b -notin $script:buds) { $script:newBuds = $b; $script:budsDue = [DateTime]::Now.AddSeconds($(if ($b[0] -eq '{') { 0 } else { 3 })) } }
    }
    $script:buds = $on
    if ($script:newBuds -and [DateTime]::Now -gt $script:budsDue) {
        $address, $name = $script:newBuds -split '\|', 2
        if ($script:newBuds -in $on) {
            $charge = [MusicDot.Buds]::Battery($address)
            Show-Peek 0xE7F6 $(if ($charge -ge 0) { "$name $charge%" } else { $name })
        }
        $script:newBuds = $null
    }
}

# Smart system peeks (Option 6): volume, mute, Caps Lock, clipboard copied.
$lastVol = $null; $lastMute = $null; $lastCaps = $null; $lastClipSeq = $null
function Update-SmartPeeks {
    $vol = [MusicDot.AudioMeter]::GetVolumePercent()
    $mute = [MusicDot.AudioMeter]::GetMuted()
    if ($null -ne $script:lastMute -and $mute -ge 0 -and $mute -ne $script:lastMute) {
        if ($mute -eq 1) { Show-Peek 0xE74F 'Muted' } else { Show-Peek 0xE767 "Unmuted $vol%" }
    } elseif ($null -ne $script:lastVol -and $vol -ge 0 -and [Math]::Abs($vol - $script:lastVol) -ge 2) {
        $ico = if ($vol -eq 0) { 0xE74F } elseif ($vol -lt 35) { 0xE993 } elseif ($vol -lt 70) { 0xE994 } else { 0xE995 }
        Show-Peek $ico "Volume $vol%"
    }
    if ($vol -ge 0) { $script:lastVol = $vol }
    if ($mute -ge 0) { $script:lastMute = $mute }

    $caps = [MusicDot.SysInfo]::CapsLock()
    if ($null -ne $script:lastCaps -and $caps -ne $script:lastCaps) {
        Show-Peek 0xE756 $(if ($caps) { 'Caps Lock ON' } else { 'Caps Lock OFF' })
    }
    $script:lastCaps = $caps

    $seq = [MusicDot.SysInfo]::GetClipboardSequenceNumber()
    if ($null -ne $script:lastClipSeq -and $seq -ne $script:lastClipSeq -and $seq -ne 0) {
        Show-Peek 0xE8C8 'Copied'
    }
    $script:lastClipSeq = $seq
}

# Dual-purpose Clock slot (Option 5): Time -> Date -> Battery -> CPU/RAM -> Sleep timer.
$clockMode = 0
function Update-ClockText($now) {
    # Show sleep countdown briefly when timer is active & clock hovered
    $mode = $script:clockMode
    if ($script:sleepUntil) {
        $rem = $script:sleepUntil - $now
        if ($rem.TotalSeconds -le 0) {
            $script:sleepUntil = $null
            if ($script:session) { try { $null = $script:session.TryPauseAsync() } catch { try { $null = $script:session.TryTogglePlayPauseAsync() } catch { } } }
            Show-Peek 0xE708 'Sleep timer ended'
        } elseif ($ui.Clock.IsMouseOver -and $mode -eq 0) {
            $mode = 4
        }
    } elseif ($mode -eq 4) { $mode = 0; $script:clockMode = 0 }

    if ($ui.Clock.IsMouseOver -and $mode -eq 0) {
        $ps = [MusicDot.SysInfo]::PowerStatus()
        $pct = $ps[1]
        $stats = [MusicDot.SysInfo]::CpuRam()
        $ui.Clock.Text = "$($now.ToString('ddd d MMM')) · $pct% · CPU $($stats[0])%"
        return
    }
    switch ($mode) {
        1 { $ui.Clock.Text = $now.ToString('ddd, d MMM') }
        2 {
            $ps = [MusicDot.SysInfo]::PowerStatus()
            $tag = if ($ps[0] -eq 1) { 'Charging' } else { 'Battery' }
            $ui.Clock.Text = "$tag $($ps[1])%"
        }
        3 {
            $stats = [MusicDot.SysInfo]::CpuRam()
            $ui.Clock.Text = "CPU $($stats[0])% · RAM $($stats[1])%"
        }
        4 {
            $rem = $script:sleepUntil - $now
            $ui.Clock.Text = ('Sleep ' + [Math]::Max(0, [int]$rem.TotalMinutes) + ':' + ('{0:D2}' -f [Math]::Max(0, $rem.Seconds)))
        }
        default { $ui.Clock.Text = $now.ToShortTimeString() }
    }
}

# Jump to a point in the song, from 0 (start) to 1 (end).
function Set-Position($part) {
    if (-not $script:session) { return }
    $endTicks = $script:session.GetTimelineProperties().EndTime.Ticks
    if ($endTicks -le 0) { return }
    $part = [Math]::Min(1.0, [Math]::Max(0.0, $part))
    Start-Fade $ui.Progress ([Windows.Controls.ProgressBar]::ValueProperty) $part 250
    Trigger-SeekBurst
    $ticks = [long]($endTicks * $part)
    $null = $script:session.TryChangePlaybackPositionAsync($ticks)
}

function Set-Open($value) {
    $script:peekUntil = $null; $ui.Peek.Visibility = 'Collapsed'
    if ($searching) { Set-Search $false }
    $script:open = $value
    $script:lastHover = [DateTime]::Now
    $ui.Dot.Visibility = if ($value) { 'Collapsed' } else { 'Visible' }
    $ui.Player.Visibility = if ($value) { 'Visible' } else { 'Collapsed' }
    $w = if ($value) { $PlayerWidth } else { $DotSize }
    $h = if ($value) { Get-PlayerHeight } else { $DotSize }
    Set-IslandSize $w $h
    Start-Fade $ui.Player ([Windows.UIElement]::OpacityProperty) ([int]$value) 300
    # Run 3D hero & bar-flow animations only while the player is open (keeps collapsed dot smooth & ultra-light).
    $audioTimer.Interval = [TimeSpan]::FromMilliseconds($(if ($value) { 33 } else { 50 }))
    $flow.BeginAnimation([Windows.Media.TranslateTransform]::XProperty, $(if ($value -and $script:moving) { New-Loop 0 90 3000 $false } else { $null }))
    Move-Hero ($value -and $script:moving)
}

function Start-ColorFade($stop, $color) {
    $fade = New-Object Windows.Media.Animation.ColorAnimation($color, [Windows.Duration][TimeSpan]::FromMilliseconds(800))
    $stop.BeginAnimation([Windows.Media.GradientStop]::ColorProperty, $fade)
}

function Set-Colors($colors) {
    for ($i = 0; $i -lt $stops.Count; $i++) {
        $n = $colors[$i % $colors.Count]
        Start-ColorFade $stops[$i] $n
        Start-ColorFade $insideStops[$i] ([Windows.Media.Color]::FromRgb($n.R * $InsideColor, $n.G * $InsideColor, $n.B * $InsideColor))
    }
    $fill = New-Object Windows.Media.SolidColorBrush($colors[0])
    foreach ($b in $bars) { $b.Fill = $fill }
    $c = $colors[0]
    $second = if ($colors.Count -gt 1) { $colors[1] } else { [Windows.Media.Color]::FromRgb($c.R / 2 + 127, $c.G / 2 + 127, $c.B / 2 + 127) }
    $accent = [Windows.Media.Color]::FromRgb([Math]::Min(255, [int]($c.R * 0.6 + 102)), [Math]::Min(255, [int]($c.G * 0.6 + 102)), [Math]::Min(255, [int]($c.B * 0.6 + 102)))
    $lyricFillStop.Color = $accent
    $ui.Progress.Foreground = New-Object Windows.Media.LinearGradientBrush -Property @{
        MappingMode = 'Absolute'; StartPoint = '0,0'; EndPoint = '90,0'; SpreadMethod = 'Repeat'; Transform = $flow
        GradientStops = [Windows.Media.GradientStop[]]((New-Object Windows.Media.GradientStop($c, 0)), (New-Object Windows.Media.GradientStop($second, 0.5)), (New-Object Windows.Media.GradientStop($c, 1)))
    }
}

# The cover's most vivid colours that differ from each other, brightened to show on black.
function Get-CoverColors($bitmap) {
    $scale = New-Object Windows.Media.ScaleTransform((8 / $bitmap.PixelWidth), (8 / $bitmap.PixelHeight))
    $small = New-Object Windows.Media.Imaging.TransformedBitmap($bitmap, $scale)
    $small = New-Object Windows.Media.Imaging.FormatConvertedBitmap($small, [Windows.Media.PixelFormats]::Bgra32, $null, 0)
    $stride = $small.PixelWidth * 4
    $px = New-Object byte[] ($stride * $small.PixelHeight)
    $small.CopyPixels($px, $stride, 0)
    $vivid = for ($i = 0; $i -lt $px.Length; $i += 4) {
        $max = [Math]::Max($px[$i], [Math]::Max($px[$i + 1], $px[$i + 2]))
        $min = [Math]::Min($px[$i], [Math]::Min($px[$i + 1], $px[$i + 2]))
        $cut = $min * 0.6
        $k = 255 / [Math]::Max(1.0, $max - $cut)
        [pscustomobject]@{
            Score = $max - $min
            Color = [Windows.Media.Color]::FromRgb(($px[$i + 2] - $cut) * $k, ($px[$i + 1] - $cut) * $k, ($px[$i] - $cut) * $k)
        }
    }
    $picked = @()
    foreach ($v in $vivid | Sort-Object Score -Descending) {
        $n = $v.Color
        $close = $picked | Where-Object { [Math]::Abs($_.R - $n.R) + [Math]::Abs($_.G - $n.G) + [Math]::Abs($_.B - $n.B) -lt 90 }
        if (-not $close) { $picked += $n }
        if ($picked.Count -eq $stops.Count) { break }
    }
    , $picked
}

function Set-Art($bitmap) {
    if (-not $bitmap) {
        $ui.Art.Background = '#222222'
        Set-Colors @($BorderColors | ForEach-Object { [Windows.Media.ColorConverter]::ConvertFromString($_) })
        return
    }
    $ui.Art.Background = New-Object Windows.Media.ImageBrush($bitmap) -Property @{ Stretch = 'UniformToFill' }
    $coverCols = @(Get-CoverColors $bitmap)
    Set-Colors $coverCols
    if ($coverCols.Count -gt 0) { Apply-SongColorHero $coverCols }
}

# Lyrics come from lrclib.net, which is sent the song title and artist.
[Net.ServicePointManager]::SecurityProtocol = [Net.ServicePointManager]::SecurityProtocol -bor [Net.SecurityProtocolType]::Tls12
$http = New-Object Net.Http.HttpClient
$http.Timeout = [TimeSpan]::FromSeconds(15)
$http.DefaultRequestHeaders.UserAgent.ParseAdd('MusicDot/1.0')
$lyrics = @(); $lyricHits = $null; $lyricTask = $null; $lyricLength = 0
$lyricFallbackQuery = $null; $lyricUsedFallback = $false; $lastLyricH = 0

function Set-Lyrics($lines) {
    $script:lyrics = @($lines); $script:lyricNow = -2; $script:lastLyricH = 0
    if ($script:lyrics.Count -eq 0) { $ui.Line.Text = ''; $ui.NextLine.Text = '' }
    Update-Layout
}

function Request-Lyrics($title, $artist) {
    $script:lyricHits = $null; $script:lyricTask = $null; $script:lyricLength = 0
    $script:lyricFallbackQuery = $null; $script:lyricUsedFallback = $false
    Set-Lyrics @()
    # Clean YouTube Music / streaming suffixes ("- Topic", "VEVO", "| Official Video", "(From ...)").
    $cleanArtist = ($artist -replace '\s*-\s*Topic$', '' -replace '\s+VEVO$', '')
    $cleanArtist = ($cleanArtist -split '\s*(?:,|&|\band\b|\bfeat\b|\bft\b)\s*' | Where-Object { $_ } | Select-Object -First 1)
    $cleanTitle = ($title -split '\s*\|\s*' | Select-Object -First 1)
    $cleanTitle = ($cleanTitle -replace '\s*[\(\[].*?[\)\]]', '').Trim()
    if (-not $cleanTitle) { $cleanTitle = "$title".Trim() }
    if ($cleanArtist -and $cleanTitle) {
        $script:lyricFallbackQuery = "$cleanTitle $cleanArtist"
        $script:lyricTask = $http.GetStringAsync("https://lrclib.net/api/search?track_name=$([Uri]::EscapeDataString($cleanTitle))&artist_name=$([Uri]::EscapeDataString($cleanArtist))")
    } elseif ($cleanTitle -match '^(.+?)\s+-\s+(.+)$') {
        $script:lyricFallbackQuery = $cleanTitle
        $script:lyricTask = $http.GetStringAsync("https://lrclib.net/api/search?q=$([Uri]::EscapeDataString($cleanTitle))")
    }
}

# One Hindi (or similar) word in everyday English letters: "raata" from Windows becomes "raat".
$vowel = '[aeiou\u0101\u012B\u016B\u0113\u014D\u00F4\u00EA]'
$cons = '[b-df-hj-np-tv-z\u00F1\u0100-\u1EFF-[\u0101\u012B\u016B\u0113\u014D]]'
$silentA = New-Object regex("(?<=$vowel${cons}h?)a(?=${cons}h?$vowel)", 'RightToLeft')
function ConvertTo-EnglishWord($word) {
    $w = [MusicDot.Native]::ToLatin($word).Normalize('FormC')
    $w = $w -creplace 'm\u0310', "$([char]0x1E41)"
    $w = $w -creplace "(?<=$vowel.*)(?<!${cons}h?[ryvl])(?<=$cons)a$", ''
    do { $before = $w; $w = $silentA.Replace($w, '', 1) } while ($w -cne $before)
    $w = $w -creplace '\u0113\u1E41$', 'ein' -creplace '\u1E41(?=[pb])', 'm' -creplace '\u1E41', 'n'
    $w = $w -creplace 'c(h?)', 'ch$1' -creplace '[\u015B\u1E63]h?', 'sh' -creplace "['\u2019]", ''
    $w = $w -creplace '(?<=.)\u0101$', 'a' -creplace '\u0101', 'aa'
    $w.Normalize('FormD') -replace '\p{Mn}', ''
}
function ConvertTo-EnglishLetters($text) {
    # Hindi, Bengali, Punjabi and Gujarati, word by word, so English words in the line stay as they are.
    $text = [regex]::Replace($text, '[\u0900-\u0963\u0970-\u0AFF]+', [Text.RegularExpressions.MatchEvaluator] { param($m) ConvertTo-EnglishWord $m.Value })
    if ($text -match $otherScript) { $text = [MusicDot.Native]::ToLatin($text).Normalize('FormD') -replace '\p{Mn}', '' }
    $text
}
$otherScript = '[\u0370-\u1DFF\u2E80-\uFFEF]'

function Update-Lyrics($at, $length) {
    if ($script:lyricTask -and $script:lyricTask.IsCompleted) {
        $task = $script:lyricTask; $script:lyricTask = $null
        if ($task.Status -eq 'RanToCompletion') {
            # PowerShell 5.1 wraps ConvertFrom-Json arrays inside @(...) as a 1-element nested array — unwrap cleanly!
            try {
                $parsedJson = ConvertFrom-Json $task.Result
                if ($parsedJson -is [array]) { $script:lyricHits = $parsedJson }
                elseif ($null -ne $parsedJson) { $script:lyricHits = @($parsedJson) }
                else { $script:lyricHits = @() }
            } catch { $script:lyricHits = @() }
        } else { $script:lyricHits = @() }
        # Fall back to broad q= search if strict track_name+artist_name returned nothing!
        if ($script:lyricHits.Count -eq 0 -and -not $script:lyricUsedFallback -and $script:lyricFallbackQuery) {
            $script:lyricUsedFallback = $true
            $script:lyricHits = $null
            $script:lyricTask = $http.GetStringAsync("https://lrclib.net/api/search?q=$([Uri]::EscapeDataString($script:lyricFallbackQuery))")
        }
    }
    # Match on duration (strict ±6s first, then ±15s), preferring Latin script & fullest line count!
    if ($script:lyricHits -and $script:lyricHits.Count -gt 0 -and $length -ne $script:lyricLength) {
        $script:lyricLength = $length
        $syncNear = @($script:lyricHits | Where-Object { $_.syncedLyrics -and [Math]::Abs($_.duration - $length) -le 6 })
        if ($syncNear.Count -eq 0) {
            $syncNear = @($script:lyricHits | Where-Object { $_.syncedLyrics -and [Math]::Abs($_.duration - $length) -le 15 })
        }
        if ($syncNear.Count -gt 0) {
            $best = $syncNear | Sort-Object { $_.syncedLyrics -match $otherScript }, { -($_.syncedLyrics -split "`n").Count }, { [Math]::Abs($_.duration - $length) } | Select-Object -First 1
            $parsed = @()
            foreach ($row in "$($best.syncedLyrics)" -split "`r?`n") {
                # Support both single [mm:ss.xx] and repeated-chorus multi-timestamp [mm:ss.xx][mm:ss.xx] LRC lines!
                if ($row -match '^((?:\[\d+:\d+(?:\.\d+)?\])+)\s*(.*?)\s*$') {
                    $tags = [regex]::Matches($Matches[1], '\[(\d+):(\d+(?:\.\d+)?)\]')
                    $txt = ConvertTo-EnglishLetters $Matches[2]
                    foreach ($tg in $tags) {
                        $tSec = [int]$tg.Groups[1].Value * 60 + [double]$tg.Groups[2].Value
                        $parsed += [pscustomobject]@{ Time = $tSec; Text = $txt }
                    }
                }
            }
            Set-Lyrics @($parsed | Sort-Object Time)
        } else {
            # Fallback to plainLyrics spread smoothly across the song when no synced LRC is available
            $plainBest = $script:lyricHits | Where-Object { $_.plainLyrics -and [Math]::Abs($_.duration - $length) -le 15 } |
                Sort-Object { $_.plainLyrics -match $otherScript }, { -($_.plainLyrics -split "`n").Count } | Select-Object -First 1
            if ($plainBest -and $length -gt 0) {
                $rawLines = @("$($plainBest.plainLyrics)" -split "`r?`n" | Where-Object { $_.Trim() })
                if ($rawLines.Count -gt 0) {
                    $step = [Math]::Max(2.0, ($length * 0.90) / $rawLines.Count)
                    $parsed = for ($li = 0; $li -lt $rawLines.Count; $li++) {
                        [pscustomobject]@{ Time = 2.0 + $li * $step; Text = ConvertTo-EnglishLetters $rawLines[$li].Trim() }
                    }
                    Set-Lyrics @($parsed)
                }
            }
        }
    }
    if ($script:lyrics.Count) {
        $now = -1
        # 0.3 s early, because the screen updates only twice a second.
        while ($now + 1 -lt $script:lyrics.Count -and $script:lyrics[$now + 1].Time -le $at + 0.3) { $now++ }
        if ($now -eq $script:lyricNow) { return }
        $script:lyricNow = $now
        $text = if ($now -ge 0) { $script:lyrics[$now].Text }
        $ui.Line.Text = if ($text) { $text } else { [string][char]0x266A }
        $ui.NextLine.Text = if ($now + 1 -lt $script:lyrics.Count) { $script:lyrics[$now + 1].Text } else { '' }
        # Resize pill smoothly whenever wrapped lyrics change height so EVERY word displays cleanly!
        $newH = [int](Get-PlayerHeight)
        if ($script:open -and [Math]::Abs($newH - $script:lastLyricH) -ge 2) {
            $script:lastLyricH = $newH
            Start-Fade $ui.Island ([Windows.FrameworkElement]::HeightProperty) $newH 260
        }
        # The new line rises from where the next line was + karaoke gradient sweep across the active lyric!
        Start-Fade $ui.Line.RenderTransform ([Windows.Media.TranslateTransform]::YProperty) 0 450 14
        Start-Fade $ui.Line ([Windows.UIElement]::OpacityProperty) 1 450 0.2
        Start-Fade $ui.NextLine ([Windows.UIElement]::OpacityProperty) 1 700 0
        if ($now -ge 0 -and $now + 1 -lt $script:lyrics.Count) {
            $spanMs = [Math]::Max(450, [Math]::Min(14000, [int](($script:lyrics[$now + 1].Time - $script:lyrics[$now].Time) * 1000)))
            $sw1 = New-Object Windows.Media.Animation.DoubleAnimation(0.0, 1.0, [Windows.Duration][TimeSpan]::FromMilliseconds($spanMs))
            $sw2 = New-Object Windows.Media.Animation.DoubleAnimation(0.08, 1.08, [Windows.Duration][TimeSpan]::FromMilliseconds($spanMs))
            $lyricFillStop.BeginAnimation([Windows.Media.GradientStop]::OffsetProperty, $sw1)
            $lyricEdgeStop.BeginAnimation([Windows.Media.GradientStop]::OffsetProperty, $sw2)
        } else {
            $lyricFillStop.BeginAnimation([Windows.Media.GradientStop]::OffsetProperty, $null); $lyricFillStop.Offset = 1.0
            $lyricEdgeStop.BeginAnimation([Windows.Media.GradientStop]::OffsetProperty, $null); $lyricEdgeStop.Offset = 1.08
        }
    }
}
function Update-Song {
    if ($script:propsTask -and $script:propsTask.IsCompleted) {
        $task = $script:propsTask; $script:propsTask = $null
        if ($task.Status -eq 'RanToCompletion' -and $task.Result) {
            $p = $task.Result
            $key = "$($p.Title)|$($p.Artist)"
            # Details go blank for a moment between songs; keep the last ones until then.
            if ($p.Title -and $key -ne $script:songKey) {
                $script:songKey = $key; Switch-Hero
                $ui.Song.Text = $p.Title
                $ui.Artist.Text = $p.Artist
                $script:artTicks = 5
                Set-Art $null
                Request-Lyrics $p.Title $p.Artist
                if ($playing) { Show-Peek 0xE8D6 $(if ($p.Artist) { "$($p.Title) - $($p.Artist)" } else { $p.Title }) }
            }
            # Players often send the cover a moment after the title, so read it twice.
            if ($script:artTicks -gt 0) {
                if ($script:artTicks -in 5, 1 -and $p.Thumbnail) {
                    $script:artTask = ConvertTo-Task ($thumbType.GetMethod('OpenReadAsync').Invoke($p.Thumbnail, @())) $streamType
                }
                $script:artTicks--
            }
        }
    }
    if ($script:artTask -and $script:artTask.IsCompleted) {
        $task = $script:artTask; $script:artTask = $null
        if ($task.Status -eq 'RanToCompletion') {
            # PowerShell cannot pick this overload for a WinRT object, so call it by reflection.
            $stream = $asStream.Invoke($null, @($task.Result))
            try {
                $bmp = New-Object Windows.Media.Imaging.BitmapImage
                $bmp.BeginInit(); $bmp.CacheOption = 'OnLoad'; $bmp.DecodePixelWidth = 160
                $bmp.StreamSource = $stream; $bmp.EndInit(); $bmp.Freeze()
                Set-Art $bmp
            }
            finally { $stream.Dispose() }
        }
    }
    if (-not $script:propsTask) { $script:propsTask = ConvertTo-Task ($script:session.TryGetMediaPropertiesAsync()) $propsType }
}

# Search uses the YouTube Music app's own "API Server" plugin, on this laptop only.
# The key is encrypted for this Windows user; it was issued when the app asked to allow MusicDot.
$api = 'http://127.0.0.1:26538/api/v1'
$music = $null
$keyFile = Join-Path $PSScriptRoot 'youtube-music.key'
if (Test-Path $keyFile) {
    try {
        $rawKey = (Get-Content -LiteralPath $keyFile -Raw -ErrorAction Stop).Trim()
        $secKey = ConvertTo-SecureString -String $rawKey -ErrorAction Stop
        $key = (New-Object Net.NetworkCredential('', $secKey)).Password
        if (-not $key) { throw 'empty key' }
        $music = New-Object Net.Http.HttpClient
        $music.Timeout = [TimeSpan]::FromSeconds(15)
        $music.DefaultRequestHeaders.Authorization = New-Object Net.Http.Headers.AuthenticationHeaderValue('Bearer', $key)
    } catch { $music = $null }   # key copied from another PC/user or corrupt: stay usable without in-app search
}
$searching = $false; $searchTask = $null; $previousWindow = [IntPtr]::Zero
$playId = $null; $playTask = $null; $playStep = ''; $playTries = 0

function Send-Music($path, $data) {
    $json = New-Object Net.Http.StringContent((ConvertTo-Json $data -Compress), [Text.Encoding]::UTF8, 'application/json')
    $music.PostAsync("$api/$path", $json)
}

function Set-Search($value) {
    if ($value -eq $script:searching) { return }
    $h = (New-Object Windows.Interop.WindowInteropHelper $win).Handle
    $style = [MusicDot.Native]::GetWindowLong($h, -20)
    $wasActive = $win.IsActive
    $script:searching = $value
    if ($value) {
        # Typing needs keyboard focus, so allow it only while search is open.
        $script:previousWindow = [MusicDot.Native]::GetForegroundWindow()
        $null = [MusicDot.Native]::SetWindowLong($h, -20, $style -band (-bnot 0x08000000))
        $ui.Box.Text = ''; $ui.Results.Children.Clear(); $ui.Message.Visibility = 'Collapsed'
        Update-Layout
        $null = $win.Activate()
        $null = $ui.Box.Focus()
    }
    else {
        $script:searchTask = $null
        $null = [MusicDot.Native]::SetWindowLong($h, -20, $style -bor 0x08000000)
        if ($wasActive) { $null = [MusicDot.Native]::SetForegroundWindow($script:previousWindow) }
        Update-Layout
    }
}

function Show-Message($text) {
    $ui.Results.Children.Clear()
    $ui.Message.Text = $text; $ui.Message.Visibility = 'Visible'
    Update-Layout
}

function Start-Search {
    $query = $ui.Box.Text.Trim()
    if (-not $query) { return }
    if (-not $music) { Show-Message 'Not connected to YouTube Music. You can still use the browser.'; return }
    Show-Message 'Searching...'
    # This code is YouTube Music's own "Songs" filter.
    $script:searchTask = Send-Music 'search' @{ query = $query; params = 'EgWKAQIIAWoMEA4QChADEAQQCRAF' }
}

function Start-Song($id) {
    Show-Message 'Playing...'
    $script:playId = $id; $script:playStep = 'add'; $script:playTries = 0
    $script:playTask = Send-Music 'queue' @{ videoId = $id; insertPosition = 'INSERT_AFTER_CURRENT_VIDEO' }
}

function Update-Search {
    if ($script:searchTask -and $script:searchTask.IsCompleted) {
        $task = $script:searchTask; $script:searchTask = $null
        if ($task.Status -ne 'RanToCompletion' -or -not $task.Result.IsSuccessStatusCode) {
            Show-Message 'YouTube Music did not answer. Is the app open?'
        }
        else {
            try {
                $data = ConvertFrom-Json $task.Result.Content.ReadAsStringAsync().Result
                $songs = $data.contents.tabbedSearchResultsRenderer.tabs[0].tabRenderer.content.sectionListRenderer.contents.musicShelfRenderer.contents.musicResponsiveListItemRenderer |
                Where-Object { $_.playlistItemData.videoId } | Select-Object -First 5
            } catch {
                Show-Message 'Could not read search results.'
                return
            }
            if (-not $songs) { Show-Message 'No songs found.' } else {
                $ui.Message.Visibility = 'Collapsed'
                $ui.Results.Children.Clear()
                foreach ($s in $songs) {
                    $title = $s.flexColumns[0].musicResponsiveListItemFlexColumnRenderer.text.runs.text -join ''
                    $artist = (($s.flexColumns[1].musicResponsiveListItemFlexColumnRenderer.text.runs.text -join '') -split [char]0x2022)[0].Trim()
                    $label = New-Object Windows.Controls.TextBlock -Property @{ TextTrimming = 'CharacterEllipsis' }
                    $label.Inlines.Add((New-Object Windows.Documents.Run $title))
                    $label.Inlines.Add((New-Object Windows.Documents.Run "  $artist" -Property @{ Foreground = '#D0D0D0' }))
                    $row = New-Object Windows.Controls.Button -Property @{ Style = $win.FindResource('Row'); Content = $label; Tag = $s.playlistItemData.videoId }
                    [Windows.Automation.AutomationProperties]::SetName($row, "Play $title by $artist")
                    $row.Add_Click({ param($sender, $e) Start-Song $sender.Tag })
                    $null = $ui.Results.Children.Add($row)
                }
                Update-Layout
            }
        }
    }
    # The app adds a song in the background, so skip to it only once it is really next in line.
    if ($script:playTask -and $script:playTask.IsCompleted) {
        $task = $script:playTask; $script:playTask = $null
        $ok = $task.Status -eq 'RanToCompletion' -and $task.Result.IsSuccessStatusCode
        if ($ok -and $script:playStep -eq 'check') {
            $next = $task.Result.Content.ReadAsStringAsync().Result
            $nextId = try { if ($next) { (ConvertFrom-Json $next).videoId } } catch { $null }
            if ($nextId -eq $script:playId) {
                $script:playStep = 'skip'
                $script:playTask = Send-Music 'next' @{}
                return
            }
            $script:playTries++
        }
        if ($ok -and $script:playStep -eq 'skip') { Set-Search $false }
        elseif ($ok -and $script:playTries -lt 12) {
            $script:playStep = 'check'
            $script:playTask = $music.GetAsync("$api/queue/next")
        }
        else { Show-Message 'Could not play that song.' }
    }
}

$tickCount = 0
function Update-Dot {
    $now = [DateTime]::Now
    $script:tickCount++
    Update-Search
    if ($script:peekUntil -and $now -gt $script:peekUntil) { Set-Open $false }
    $players = @($manager.GetSessions() | Where-Object { "$($_.GetPlaybackInfo().PlaybackType)" -ne 'Video' })
    $playing = $players | Where-Object { "$($_.GetPlaybackInfo().PlaybackStatus)" -eq 'Playing' } | Select-Object -First 1
    # With nothing playing, stay with the last player for as long as it is there.
    $script:session = if ($playing) { $playing } else {
        $players | Sort-Object { $_.SourceAppUserModelId -ne $script:player } | Select-Object -First 1
    }
    $script:player = $script:session.SourceAppUserModelId

    # Bluetooth/Registry enumeration every 3s (6 ticks) instead of every 500ms.
    if ($script:tickCount % 6 -eq 1) { Update-Buds }
    # States 2-4 mean a full-screen app, game or presentation is up.
    $state = 0
    $null = [MusicDot.Native]::SHQueryUserNotificationState([ref]$state)
    $show = $state -notin 2, 3, 4
    Set-Motion ($show -and [bool]$playing)
    if (-not $show) {
        $script:desk = $false
        if ($win.IsVisible) { if ($script:open) { Set-Open $false }; $win.Hide() }
        return
    }
    if (-not $win.IsVisible) {
        $win.Left = ([Windows.SystemParameters]::PrimaryScreenWidth - $win.Width) / 2
        $win.Top = $TopGap
        $win.Show()
    }

    # Only arriving on the home screen opens the player, so it stays closed there after a click.
    $was = $script:desk; $script:desk = [MusicDot.Native]::OnDesktop()
    if ($script:desk -and -not $was -and -not $script:open) { Set-Open $true }
    if ($was -and -not $script:desk) { $script:lastHover = [DateTime]::MinValue }   # work has started: no need to wait
    if ($script:open) {
        if ($script:autoCycle -and $script:moving -and $now -ge $script:nextHeroAt) { Set-Hero ($script:heroNow + 1) }
        if ($ui.Island.IsMouseOver -or ($searching -and $win.IsActive)) { $script:lastHover = $now }
        elseif (-not $script:desk -and ($now - $script:lastHover).TotalSeconds -gt $CloseAfter) { Set-Open $false }
    }

    Update-Power
    Update-SmartPeeks
    Update-ClockText $now
    $ui.Play.Content = [string][char]$(if ($playing) { 0xE769 } else { 0xE768 })
    foreach ($b in $ui.Prev, $ui.Play, $ui.Next) { $b.IsEnabled = [bool]$script:session; $b.Opacity = if ($script:session) { 1 } else { 0.35 } }
    if (-not $script:session) {
        if ($script:songKey -ne 'none') {
            $script:songKey = 'none'; $script:propsTask = $null; $script:artTask = $null
            $ui.Song.Text = 'Nothing playing'; $ui.Artist.Text = ''
            $ui.Times.Visibility = 'Visible'; $ui.At.Text = $ui.Length.Text = ''
            Start-Fade $ui.Progress ([Windows.Controls.ProgressBar]::ValueProperty) 0 500
            Set-Art $null; Request-Lyrics '' ''
        }
        return
    }
    if (-not $playing -and -not $script:open) { return }   # a paused song behind a closed dot needs no updates
    Update-Song
    $t = $script:session.GetTimelineProperties()
    $length = $t.EndTime.TotalSeconds
    $ui.Times.Visibility = if ($length -gt 0) { 'Visible' } else { 'Hidden' }
    if ($length -gt 0) {
        $at = $t.Position.TotalSeconds
        if ($playing) { $at += ([DateTimeOffset]::Now - $t.LastUpdatedTime).TotalSeconds }
        $at = [Math]::Min($length, [Math]::Max(0.0, $at))
        Start-Fade $ui.Progress ([Windows.Controls.ProgressBar]::ValueProperty) ($at / $length) 500
        $ui.At.Text = Format-Time $at
        $ui.Length.Text = Format-Time $length
        Update-Lyrics $at $length
    }
}

$ui.Clock.Add_MouseEnter({ Update-ClockText ([DateTime]::Now) })
$ui.Clock.Add_MouseLeave({ Update-ClockText ([DateTime]::Now) })
$ui.Clock.Add_MouseLeftButtonUp({ param($sender, $e) $e.Handled = $true; $maxM = if ($script:sleepUntil) { 4 } else { 3 }; $script:clockMode = ($script:clockMode + 1) % ($maxM + 1); Update-ClockText ([DateTime]::Now) })
$ui.Dot.Add_Click({ Set-Open $true })
$ui.Island.Add_MouseLeftButtonUp({ if ($open) { Set-Open $false } else { Set-Open $true } })
$ui.Progress.Add_MouseLeftButtonUp({ param($sender, $e) $e.Handled = $true; if ($session -and $sender.ActualWidth -gt 0) { Set-Position ($e.GetPosition($sender).X / $sender.ActualWidth) } })
$ui.Prev.Add_Click({ if ($session) { try { $null = $session.TrySkipPreviousAsync() } catch { } } })
$ui.Play.Add_Click({ if ($session) { try { $null = $session.TryTogglePlayPauseAsync() } catch { } } })
$ui.Next.Add_Click({ if ($session) { try { $null = $session.TrySkipNextAsync() } catch { } } })
$ui.Find.Add_Click({ Set-Search (-not $searching) })
$ui.Box.Add_TextChanged({ $ui.Hint.Visibility = if ($ui.Box.Text) { 'Collapsed' } else { 'Visible' } })
$ui.Box.Add_KeyDown({ param($sender, $e) if ($e.Key -eq 'Return') { Start-Search } })
$ui.Browser.Add_Click({ Start-Process "https://music.youtube.com/search?q=$([Uri]::EscapeDataString($ui.Box.Text.Trim()))"; Set-Open $false })
$ui.Search.Add_MouseLeftButtonUp({ param($sender, $e) $e.Handled = $true })   # a click here must not close the player
$win.Add_KeyDown({ param($sender, $e) if ($e.Key -eq 'Escape') { Set-Search $false } })
$ui.Quit.Add_Click({ [Windows.Threading.Dispatcher]::ExitAllFrames() })

$timer = New-Object Windows.Threading.DispatcherTimer
$timer.Interval = [TimeSpan]::FromMilliseconds(500)
# A player can close between two calls; the next tick picks up the new state.
$timer.Add_Tick({ try { Update-Dot } catch { Write-Host "$_ $($_.ScriptStackTrace)" } })
$timer.Start()
[MusicDot.Native]::TrimMemory()
[Windows.Threading.Dispatcher]::Run()
