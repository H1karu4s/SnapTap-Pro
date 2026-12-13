using System;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Threading;

namespace SnapTapCS2
{
    public enum BindSlot
    {
        Left,
        Right,
        Forward,
        Backward,
        ToggleAll,
        ToggleAutoStop
    }

    public struct MonitorSnapshot
    {
        public bool Enabled;
        public bool AutoStopAD;
        public bool AutoStopWS;
        public bool IsCs2Focused;
        public bool HookInstalled;
        public int LastHookError;

        public bool LeftPhys;
        public bool LeftVirt;
        public bool LeftAutoStop;

        public bool RightPhys;
        public bool RightVirt;
        public bool RightAutoStop;

        public bool FwdPhys;
        public bool FwdVirt;
        public bool FwdAutoStop;

        public bool BackPhys;
        public bool BackVirt;
        public bool BackAutoStop;

        public string LastEvent;
    }

    public sealed class InputEngine : IDisposable
    {
        private static readonly UIntPtr InjectedTag = new UIntPtr(0x48314B34);

        private sealed class KeyState
        {
            public bool PhysDown;
            public bool VirtDown;
            public long PressTick;
        }

        private sealed class AxisState
        {
            public readonly KeyState A = new KeyState();
            public readonly KeyState B = new KeyState();
            public bool AutoStopActive;
            public bool AutoStopIsB;
            public long AutoStopEndTick;
        }

        private readonly object _sync = new object();
        private readonly AxisState _adAxis = new AxisState();
        private readonly AxisState _wsAxis = new AxisState();
        private readonly AutoResetEvent _workerWake = new AutoResetEvent(false);
        private readonly ManualResetEvent _hookReady = new ManualResetEvent(false);

        private AppConfig _config;
        private volatile bool _disposed;
        private volatile bool _hookInstalled;
        private volatile int _lastHookError;
        private Thread _hookThread;
        private Thread _workerThread;
        private uint _hookThreadId;
        private IntPtr _hookHandle;
        private NativeMethods.LowLevelKeyboardProc _hookProc;

        private bool _toggleAllDown;
        private bool _toggleAutoStopDown;

        private IntPtr _cachedHwnd;
        private bool _cachedIsCs2;
        private long _lastFocusCheckTick;

        private string _lastEvent = "Ожидание ввода...";

        private BindSlot? _listeningSlot;
        public event Action<BindSlot, KeyBind> KeyCaptured;
        public event Action ConfigToggledFromHotkey;

        public InputEngine(AppConfig config)
        {
            _config = config.Clone();
            NativeMethods.timeBeginPeriod(1);

            _workerThread = new Thread(AutoStopWorkerLoop);
            _workerThread.IsBackground = true;
            _workerThread.Priority = ThreadPriority.Highest;
            _workerThread.Start();

            _hookThread = new Thread(HookMessageLoop);
            _hookThread.IsBackground = true;
            _hookThread.Priority = ThreadPriority.Highest;
            _hookThread.SetApartmentState(ApartmentState.STA);
            _hookThread.Start();

            _hookReady.WaitOne(2000);
        }

        public AppConfig GetConfigCopy()
        {
            lock (_sync)
            {
                return _config.Clone();
            }
        }

        public void UpdateConfig(AppConfig config)
        {
            lock (_sync)
            {
                bool wasEnabled = _config.Enabled;
                bool wasOnlyCs2 = _config.OnlyCS2;
                _config = config.Clone();
                if ((wasEnabled && !_config.Enabled) || (!wasOnlyCs2 && _config.OnlyCS2))
                {
                    ReleaseAllLocked();
                }
            }
        }

        public void BeginKeyCapture(BindSlot slot)
        {
            lock (_sync)
            {
                _listeningSlot = slot;
            }
        }

        public void CancelKeyCapture()
        {
            lock (_sync)
            {
                _listeningSlot = null;
            }
        }

        public bool IsCapturing()
        {
            lock (_sync)
            {
                return _listeningSlot.HasValue;
            }
        }

        public void CheckFocusGuard()
        {
            bool cs2Focused = UpdateForegroundCache();
            lock (_sync)
            {
                if (_config.Enabled && _config.OnlyCS2 && !cs2Focused)
                {
                    if (HasAnyActiveStateLocked())
                        ReleaseAllLocked();
                }
            }
        }

        public MonitorSnapshot GetSnapshot()
        {
            bool cs2 = UpdateForegroundCache();
            lock (_sync)
            {
                MonitorSnapshot s = new MonitorSnapshot();
                s.Enabled = _config.Enabled;
                s.AutoStopAD = _config.AutoStopAD;
                s.AutoStopWS = _config.AutoStopWS;
                s.IsCs2Focused = cs2;
                s.HookInstalled = _hookInstalled;
                s.LastHookError = _lastHookError;

                s.LeftPhys = _adAxis.A.PhysDown;
                s.LeftVirt = _adAxis.A.VirtDown;
                s.LeftAutoStop = _adAxis.AutoStopActive && !_adAxis.AutoStopIsB;

                s.RightPhys = _adAxis.B.PhysDown;
                s.RightVirt = _adAxis.B.VirtDown;
                s.RightAutoStop = _adAxis.AutoStopActive && _adAxis.AutoStopIsB;

                s.FwdPhys = _wsAxis.A.PhysDown;
                s.FwdVirt = _wsAxis.A.VirtDown;
                s.FwdAutoStop = _wsAxis.AutoStopActive && !_wsAxis.AutoStopIsB;

                s.BackPhys = _wsAxis.B.PhysDown;
                s.BackVirt = _wsAxis.B.VirtDown;
                s.BackAutoStop = _wsAxis.AutoStopActive && _wsAxis.AutoStopIsB;

                s.LastEvent = _lastEvent;
                return s;
            }
        }

        private void HookMessageLoop()
        {
            _hookThreadId = NativeMethods.GetCurrentThreadId();
            _hookProc = HookCallback;

            IntPtr hMod = Marshal.GetHINSTANCE(typeof(InputEngine).Module);
            _hookHandle = NativeMethods.SetWindowsHookEx(NativeMethods.WH_KEYBOARD_LL, _hookProc, hMod, 0);
            if (_hookHandle == IntPtr.Zero)
            {
                hMod = NativeMethods.GetModuleHandle(null);
                _hookHandle = NativeMethods.SetWindowsHookEx(NativeMethods.WH_KEYBOARD_LL, _hookProc, hMod, 0);
            }
            if (_hookHandle == IntPtr.Zero)
            {
                _hookHandle = NativeMethods.SetWindowsHookEx(NativeMethods.WH_KEYBOARD_LL, _hookProc, IntPtr.Zero, 0);
            }

            _hookInstalled = (_hookHandle != IntPtr.Zero);
            _lastHookError = _hookInstalled ? 0 : Marshal.GetLastWin32Error();
            _hookReady.Set();

            NativeMethods.MSG msg;
            while (NativeMethods.GetMessage(out msg, IntPtr.Zero, 0, 0) > 0)
            {
                NativeMethods.TranslateMessage(ref msg);
                NativeMethods.DispatchMessage(ref msg);
            }

            if (_hookHandle != IntPtr.Zero)
            {
                NativeMethods.UnhookWindowsHookEx(_hookHandle);
                _hookHandle = IntPtr.Zero;
                _hookInstalled = false;
            }
        }

        private IntPtr HookCallback(int nCode, IntPtr wParam, IntPtr lParam)
        {
            if (nCode < 0)
                return NativeMethods.CallNextHookEx(_hookHandle, nCode, wParam, lParam);

            int msg = wParam.ToInt32();
            bool isDown = (msg == NativeMethods.WM_KEYDOWN || msg == NativeMethods.WM_SYSKEYDOWN);
            bool isUp = (msg == NativeMethods.WM_KEYUP || msg == NativeMethods.WM_SYSKEYUP);

            if (!isDown && !isUp)
                return NativeMethods.CallNextHookEx(_hookHandle, nCode, wParam, lParam);

            NativeMethods.KBDLLHOOKSTRUCT kbd = (NativeMethods.KBDLLHOOKSTRUCT)Marshal.PtrToStructure(
                lParam, typeof(NativeMethods.KBDLLHOOKSTRUCT));

            // Ignore synthetic keys from SendInput to prevent recursion
            if ((kbd.flags & NativeMethods.LLKHF_INJECTED) != 0 || kbd.dwExtraInfo == InjectedTag)
                return NativeMethods.CallNextHookEx(_hookHandle, nCode, wParam, lParam);

            ushort scan = (ushort)kbd.scanCode;
            bool ext = (kbd.flags & NativeMethods.LLKHF_EXTENDED) != 0;

            BindSlot? capturedSlot = null;
            KeyBind capturedBind = null;
            bool swallow = false;
            bool notifyToggle = false;
            bool playSound = false;
            int beepFreq = 0;
            int beepDur = 60;

            lock (_sync)
            {
                if (_listeningSlot.HasValue)
                {
                    if (isDown)
                    {
                        capturedSlot = _listeningSlot.Value;
                        _listeningSlot = null;
                        if (kbd.vkCode != NativeMethods.VK_ESCAPE)
                        {
                            string label = NativeMethods.FormatKeyLabel(scan, ext, kbd.vkCode);
                            capturedBind = new KeyBind(scan, ext, kbd.vkCode, label);
                        }
                    }
                    swallow = true;
                }
                else
                {
                    if (_config.HotkeyToggleAll.Matches(scan, ext))
                    {
                        if (isDown && !_toggleAllDown)
                        {
                            _toggleAllDown = true;
                            _config.Enabled = !_config.Enabled;
                            if (!_config.Enabled)
                                ReleaseAllLocked();
                            _lastEvent = _config.Enabled ? "Скрипт включён хоткеем" : "Скрипт поставлен на паузу";
                            notifyToggle = true;
                            if (_config.SoundFeedback)
                            {
                                playSound = true;
                                beepFreq = _config.Enabled ? 820 : 400;
                                beepDur = 75;
                            }
                        }
                        else if (isUp)
                        {
                            _toggleAllDown = false;
                        }
                        swallow = true;
                    }
                    else if (_config.HotkeyToggleAutoStop.Matches(scan, ext))
                    {
                        if (isDown && !_toggleAutoStopDown)
                        {
                            _toggleAutoStopDown = true;
                            _config.AutoStopAD = !_config.AutoStopAD;
                            if (!_config.AutoStopAD && !_config.AutoStopWS)
                                CancelAutoStopLocked();
                            _lastEvent = _config.AutoStopAD ? "Auto-Stop: ВКЛ" : "Auto-Stop: ВЫКЛ";
                            notifyToggle = true;
                            if (_config.SoundFeedback)
                            {
                                playSound = true;
                                beepFreq = _config.AutoStopAD ? 1050 : 320;
                                beepDur = 60;
                            }
                        }
                        else if (isUp)
                        {
                            _toggleAutoStopDown = false;
                        }
                        swallow = true;
                    }
                    else if (_config.Enabled)
                    {
                        bool contextActive = !_config.OnlyCS2 || IsCs2ForegroundFast();
                        if (!contextActive)
                        {
                            if (HasAnyActiveStateLocked())
                                ReleaseAllLocked();
                        }
                        else
                        {
                            swallow = ProcessMovementKeyLocked(scan, ext, isDown);
                        }
                    }
                }
            }

            if (capturedSlot.HasValue)
            {
                Action<BindSlot, KeyBind> handler = KeyCaptured;
                if (handler != null)
                    handler(capturedSlot.Value, capturedBind);
            }

            if (notifyToggle)
            {
                Action handler = ConfigToggledFromHotkey;
                if (handler != null)
                    handler();
            }

            if (playSound)
                PlayBeepAsync(beepFreq, beepDur);

            if (swallow)
                return (IntPtr)1;

            return NativeMethods.CallNextHookEx(_hookHandle, nCode, wParam, lParam);
        }

        private bool ProcessMovementKeyLocked(ushort scan, bool ext, bool isDown)
        {
            if ((_config.SnapTapAD || _config.AutoStopAD))
            {
                if (_config.KeyLeft.Matches(scan, ext))
                {
                    HandleAxisKeyLocked(_adAxis, false, _config.KeyLeft, _config.KeyRight,
                        _config.SnapTapAD, _config.AutoStopAD, isDown);
                    return true;
                }
                if (_config.KeyRight.Matches(scan, ext))
                {
                    HandleAxisKeyLocked(_adAxis, true, _config.KeyRight, _config.KeyLeft,
                        _config.SnapTapAD, _config.AutoStopAD, isDown);
                    return true;
                }
            }

            if ((_config.SnapTapWS || _config.AutoStopWS))
            {
                if (_config.KeyForward.Matches(scan, ext))
                {
                    HandleAxisKeyLocked(_wsAxis, false, _config.KeyForward, _config.KeyBackward,
                        _config.SnapTapWS, _config.AutoStopWS, isDown);
                    return true;
                }
                if (_config.KeyBackward.Matches(scan, ext))
                {
                    HandleAxisKeyLocked(_wsAxis, true, _config.KeyBackward, _config.KeyForward,
                        _config.SnapTapWS, _config.AutoStopWS, isDown);
                    return true;
                }
            }

            return false;
        }

        private void HandleAxisKeyLocked(
            AxisState axis,
            bool isB,
            KeyBind selfBind,
            KeyBind oppBind,
            bool snapTap,
            bool autoStop,
            bool isDown)
        {
            KeyState self = isB ? axis.B : axis.A;
            KeyState opp = isB ? axis.A : axis.B;
            long now = Stopwatch.GetTimestamp();

            if (isDown)
            {
                if (self.PhysDown)
                    return;

                self.PhysDown = true;
                self.PressTick = now;

                if (axis.AutoStopActive)
                {
                    bool autoStopIsSelf = (axis.AutoStopIsB == isB);
                    axis.AutoStopActive = false;

                    if (autoStopIsSelf)
                    {
                        // User pressed the key that Auto-Stop was currently holding down
                        _lastEvent = string.Format("{0} перехвачен вручную", selfBind.Label);
                        return;
                    }

                    if (opp.VirtDown)
                    {
                        SendKeyScan(oppBind, true);
                        opp.VirtDown = false;
                    }
                    if (!self.VirtDown)
                    {
                        SendKeyScan(selfBind, false);
                        self.VirtDown = true;
                    }
                    _lastEvent = string.Format("{0} ↓ (прерван стоп {1})", selfBind.Label, oppBind.Label);
                    return;
                }

                if (snapTap && opp.VirtDown)
                {
                    SendKeyScan(oppBind, true);
                    opp.VirtDown = false;
                    if (!self.VirtDown)
                    {
                        SendKeyScan(selfBind, false);
                        self.VirtDown = true;
                    }
                    _lastEvent = string.Format("Snap Tap: {0} ↑ → {1} ↓", oppBind.Label, selfBind.Label);
                    return;
                }

                if (!self.VirtDown)
                {
                    SendKeyScan(selfBind, false);
                    self.VirtDown = true;
                }
                _lastEvent = string.Format("{0} ↓", selfBind.Label);
            }
            else
            {
                bool wasVirt = self.VirtDown;
                long heldMs = (now - self.PressTick) * 1000 / Stopwatch.Frequency;
                self.PhysDown = false;

                if (self.VirtDown)
                {
                    SendKeyScan(selfBind, true);
                    self.VirtDown = false;
                }

                if (opp.PhysDown)
                {
                    if (!opp.VirtDown)
                    {
                        SendKeyScan(oppBind, false);
                        opp.VirtDown = true;
                        opp.PressTick = now;
                        _lastEvent = string.Format("Возврат: {0} ↑ → {1} ↓", selfBind.Label, oppBind.Label);
                    }
                    return;
                }

                if (autoStop && wasVirt && heldMs >= _config.MinMoveMs)
                {
                    if (_config.DisableAutoStopOnCrouch &&
                        (NativeMethods.GetAsyncKeyState(NativeMethods.VK_CONTROL) & 0x8000) != 0)
                    {
                        _lastEvent = string.Format("{0} ↑ (присед, без стопа)", selfBind.Label);
                        return;
                    }

                    axis.AutoStopActive = true;
                    axis.AutoStopIsB = !isB;
                    axis.AutoStopEndTick = now + (_config.StopHoldMs * Stopwatch.Frequency / 1000);

                    if (!opp.VirtDown)
                    {
                        SendKeyScan(oppBind, false);
                        opp.VirtDown = true;
                    }
                    _workerWake.Set();
                    _lastEvent = string.Format("Auto-Stop: {0} ↑ → {1} ({2} мс)",
                        selfBind.Label, oppBind.Label, _config.StopHoldMs);
                }
                else
                {
                    _lastEvent = string.Format("{0} ↑", selfBind.Label);
                }
            }
        }

        private void AutoStopWorkerLoop()
        {
            while (!_disposed)
            {
                long nextTick = long.MaxValue;

                lock (_sync)
                {
                    if (_adAxis.AutoStopActive)
                    {
                        long now = Stopwatch.GetTimestamp();
                        if (now >= _adAxis.AutoStopEndTick)
                            FinishAxisAutoStopLocked(_adAxis, _config.KeyLeft, _config.KeyRight);
                        else if (_adAxis.AutoStopEndTick < nextTick)
                            nextTick = _adAxis.AutoStopEndTick;
                    }

                    if (_wsAxis.AutoStopActive)
                    {
                        long now = Stopwatch.GetTimestamp();
                        if (now >= _wsAxis.AutoStopEndTick)
                            FinishAxisAutoStopLocked(_wsAxis, _config.KeyForward, _config.KeyBackward);
                        else if (_wsAxis.AutoStopEndTick < nextTick)
                            nextTick = _wsAxis.AutoStopEndTick;
                    }
                }

                if (nextTick == long.MaxValue)
                {
                    _workerWake.WaitOne();
                    continue;
                }

                long remainingTicks = nextTick - Stopwatch.GetTimestamp();
                if (remainingTicks <= 0)
                    continue;

                double remainingMs = remainingTicks * 1000.0 / Stopwatch.Frequency;
                if (remainingMs > 2.5)
                {
                    int sleepMs = (int)(remainingMs - 2.0);
                    if (sleepMs > 0)
                        _workerWake.WaitOne(sleepMs);
                }
                else
                {
                    Thread.SpinWait(200);
                }
            }
        }

        private void FinishAxisAutoStopLocked(AxisState axis, KeyBind bindA, KeyBind bindB)
        {
            if (!axis.AutoStopActive)
                return;

            KeyState targetState = axis.AutoStopIsB ? axis.B : axis.A;
            KeyBind targetBind = axis.AutoStopIsB ? bindB : bindA;

            axis.AutoStopActive = false;
            if (!targetState.PhysDown && targetState.VirtDown)
            {
                SendKeyScan(targetBind, true);
                targetState.VirtDown = false;
            }
        }

        private void CancelAutoStopLocked()
        {
            if (_adAxis.AutoStopActive)
                FinishAxisAutoStopLocked(_adAxis, _config.KeyLeft, _config.KeyRight);
            if (_wsAxis.AutoStopActive)
                FinishAxisAutoStopLocked(_wsAxis, _config.KeyForward, _config.KeyBackward);
        }

        private bool HasAnyActiveStateLocked()
        {
            return _adAxis.A.PhysDown || _adAxis.A.VirtDown ||
                   _adAxis.B.PhysDown || _adAxis.B.VirtDown ||
                   _wsAxis.A.PhysDown || _wsAxis.A.VirtDown ||
                   _wsAxis.B.PhysDown || _wsAxis.B.VirtDown ||
                   _adAxis.AutoStopActive || _wsAxis.AutoStopActive;
        }

        private void ReleaseAllLocked()
        {
            _adAxis.AutoStopActive = false;
            _wsAxis.AutoStopActive = false;

            ReleaseOneLocked(_adAxis.A, _config.KeyLeft);
            ReleaseOneLocked(_adAxis.B, _config.KeyRight);
            ReleaseOneLocked(_wsAxis.A, _config.KeyForward);
            ReleaseOneLocked(_wsAxis.B, _config.KeyBackward);
        }

        private static void ReleaseOneLocked(KeyState st, KeyBind bind)
        {
            st.PhysDown = false;
            if (st.VirtDown)
            {
                SendKeyScan(bind, true);
                st.VirtDown = false;
            }
        }

        private static void SendKeyScan(KeyBind bind, bool keyUp)
        {
            NativeMethods.INPUT[] inputs = new NativeMethods.INPUT[1];
            inputs[0].type = NativeMethods.INPUT_KEYBOARD;
            inputs[0].U.ki.wVk = 0;
            inputs[0].U.ki.wScan = bind.ScanCode;
            inputs[0].U.ki.dwFlags = NativeMethods.KEYEVENTF_SCANCODE |
                                     (keyUp ? NativeMethods.KEYEVENTF_KEYUP : 0) |
                                     (bind.Extended ? NativeMethods.KEYEVENTF_EXTENDEDKEY : 0);
            inputs[0].U.ki.time = 0;
            inputs[0].U.ki.dwExtraInfo = InjectedTag;

            NativeMethods.SendInput(1, inputs, Marshal.SizeOf(typeof(NativeMethods.INPUT)));
        }

        private bool IsCs2ForegroundFast()
        {
            long now = Stopwatch.GetTimestamp();
            IntPtr hwnd = NativeMethods.GetForegroundWindow();
            if (hwnd == _cachedHwnd && (now - _lastFocusCheckTick) < (Stopwatch.Frequency / 2))
                return _cachedIsCs2;

            return UpdateForegroundCache();
        }

        private bool UpdateForegroundCache()
        {
            IntPtr hwnd = NativeMethods.GetForegroundWindow();
            long now = Stopwatch.GetTimestamp();
            if (hwnd == _cachedHwnd && (now - _lastFocusCheckTick) < (Stopwatch.Frequency / 4))
                return _cachedIsCs2;

            _cachedHwnd = hwnd;
            _lastFocusCheckTick = now;

            if (hwnd == IntPtr.Zero)
            {
                _cachedIsCs2 = false;
                return false;
            }

            try
            {
                uint pid;
                NativeMethods.GetWindowThreadProcessId(hwnd, out pid);
                if (pid == 0)
                {
                    _cachedIsCs2 = false;
                    return false;
                }

                IntPtr hProc = NativeMethods.OpenProcess(NativeMethods.PROCESS_QUERY_LIMITED_INFORMATION, false, pid);
                if (hProc != IntPtr.Zero)
                {
                    try
                    {
                        System.Text.StringBuilder sb = new System.Text.StringBuilder(260);
                        uint size = (uint)sb.Capacity;
                        if (NativeMethods.QueryFullProcessImageName(hProc, 0, sb, ref size))
                        {
                            string fileName = System.IO.Path.GetFileNameWithoutExtension(sb.ToString());
                            _cachedIsCs2 = string.Equals(fileName, "cs2", StringComparison.OrdinalIgnoreCase);
                            return _cachedIsCs2;
                        }
                    }
                    finally
                    {
                        NativeMethods.CloseHandle(hProc);
                    }
                }

                using (Process p = Process.GetProcessById((int)pid))
                {
                    _cachedIsCs2 = string.Equals(p.ProcessName, "cs2", StringComparison.OrdinalIgnoreCase);
                }
            }
            catch
            {
                _cachedIsCs2 = false;
            }
            return _cachedIsCs2;
        }

        private static void PlayBeepAsync(int freq, int durationMs)
        {
            ThreadPool.QueueUserWorkItem(delegate
            {
                try { Console.Beep(freq, durationMs); }
                catch { }
            });
        }

        public void Dispose()
        {
            if (_disposed)
                return;
            _disposed = true;

            lock (_sync)
            {
                ReleaseAllLocked();
            }

            _workerWake.Set();
            if (_hookThreadId != 0)
                NativeMethods.PostThreadMessage(_hookThreadId, NativeMethods.WM_QUIT, IntPtr.Zero, IntPtr.Zero);

            if (_hookThread != null && _hookThread.IsAlive)
                _hookThread.Join(500);
            if (_workerThread != null && _workerThread.IsAlive)
                _workerThread.Join(500);

            _workerWake.Dispose();
            _hookReady.Dispose();
            NativeMethods.timeEndPeriod(1);
        }
    }
}
