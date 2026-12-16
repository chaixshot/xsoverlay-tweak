using System;
using System.Runtime.InteropServices;
using System.Threading;

namespace xsoverlay_tweak.Patches.Mouse
{
    public unsafe class MouseInputDetector : IDisposable
    {
        public event Action<int, int> PhysicalMouseMoved;

        private const uint WM_INPUT = 0x00FF;
        private const uint WM_CLOSE = 0x0010;
        private const int RID_INPUT = 0x10000003;
        private const uint RIDEV_INPUTSINK = 0x00000100;
        private const uint RIDEV_REMOVE = 0x00000001;
        private const uint PM_REMOVE = 0x00000001;
        private const int MOVEMENT_THRESHOLD = 2;

        private static readonly IntPtr HWND_MESSAGE = new(-3);

        private readonly uint headerSize = (uint)Marshal.SizeOf<RAWINPUTHEADER>();
        private readonly WndProcDelegate wndProc;
        private readonly Thread messageThread;
        private readonly ManualResetEventSlim ready = new(false);

        private byte[] inputBuffer = new byte[128];
        private IntPtr hwnd;
        private uint threadId;
        private string className;
        private IntPtr hInstance;
        private Exception initException;
        private bool disposed;
        private bool enabled = true;

        public IntPtr Handle => hwnd;

        public bool Enabled
        {
            get => enabled;
            set
            {
                if (disposed || enabled == value)
                    return;
                enabled = value;

                if (hwnd != IntPtr.Zero)
                {
                    if (value)
                        RegisterDevice(hwnd);
                    else
                        UnregisterDevice();
                }
            }
        }

        public MouseInputDetector()
        {
            wndProc = WndProc;
            messageThread = new Thread(MessageLoop)
            {
                Name = nameof(MouseInputDetector),
                IsBackground = true
            };
            messageThread.Start();
            ready.Wait();

            if (initException != null)
                throw new InvalidOperationException("Failed to initialize MouseInputDetector.", initException);
        }

        private void MessageLoop()
        {
            try
            {
                threadId = GetCurrentThreadId();
                className = $"XSO_MouseInputDetector_{Guid.NewGuid():N}";
                hInstance = GetModuleHandle(null);
                IntPtr pClassName = Marshal.StringToHGlobalUni(className);

                try
                {
                    WNDCLASSEX wc = new()
                    {
                        cbSize = (uint)Marshal.SizeOf<WNDCLASSEX>(),
                        lpfnWndProc = Marshal.GetFunctionPointerForDelegate(wndProc),
                        hInstance = hInstance,
                        lpszClassName = pClassName
                    };

                    if (RegisterClassEx(ref wc) == 0)
                        throw new InvalidOperationException($"RegisterClassEx failed. Win32Error={Marshal.GetLastWin32Error()}");
                }
                finally
                {
                    Marshal.FreeHGlobal(pClassName);
                }

                hwnd = CreateWindowEx(
                    0,
                    className,
                    string.Empty,
                    0,
                    0, 0, 0, 0,
                    HWND_MESSAGE,
                    IntPtr.Zero,
                    hInstance,
                    IntPtr.Zero);

                if (hwnd == IntPtr.Zero)
                {
                    int err = Marshal.GetLastWin32Error();
                    UnregisterClass(className, hInstance);
                    className = null;
                    throw new InvalidOperationException($"CreateWindowEx failed. Win32Error={err}");
                }

                if (enabled)
                    RegisterDevice(hwnd);

                ready.Set();

                while (GetMessage(out MSG msg, IntPtr.Zero, 0, 0) > 0)
                {
                    if (msg.message == WM_INPUT)
                    {
                        if (!enabled)
                        {
                            DefWindowProc(hwnd, WM_INPUT, msg.wParam, msg.lParam);
                            continue;
                        }

                        int totalX = 0;
                        int totalY = 0;

                        ProcessRawInput(msg.lParam, ref totalX, ref totalY);
                        DefWindowProc(hwnd, WM_INPUT, msg.wParam, msg.lParam);

                        while (PeekMessage(out MSG nextMsg, hwnd, WM_INPUT, WM_INPUT, PM_REMOVE))
                        {
                            ProcessRawInput(nextMsg.lParam, ref totalX, ref totalY);
                            DefWindowProc(hwnd, WM_INPUT, nextMsg.wParam, nextMsg.lParam);
                        }

                        if (Math.Abs(totalX) >= MOVEMENT_THRESHOLD || Math.Abs(totalY) >= MOVEMENT_THRESHOLD)
                            PhysicalMouseMoved?.Invoke(totalX, totalY);
                    }
                    else
                    {
                        TranslateMessage(ref msg);
                        DispatchMessage(ref msg);
                    }
                }
            }
            catch (Exception ex)
            {
                initException = ex;
                ready.Set();
            }
            finally
            {
                if (hwnd != IntPtr.Zero)
                {
                    DestroyWindow(hwnd);
                    hwnd = IntPtr.Zero;
                }

                if (className is not null && hInstance != IntPtr.Zero)
                {
                    UnregisterClass(className, hInstance);
                    className = null;
                }
            }
        }

        private void RegisterDevice(IntPtr targetHandle)
        {
            RAWINPUTDEVICE[] rid =
            [
                new RAWINPUTDEVICE
                {
                    usUsagePage = 0x01,
                    usUsage = 0x02,
                    dwFlags = RIDEV_INPUTSINK,
                    hwndTarget = targetHandle
                }
            ];

            if (!RegisterRawInputDevices(rid, (uint)rid.Length, (uint)Marshal.SizeOf<RAWINPUTDEVICE>()))
                throw new InvalidOperationException("Failed to register Raw Input device.");
        }

        private void UnregisterDevice()
        {
            try
            {
                RAWINPUTDEVICE[] rid =
                [
                    new RAWINPUTDEVICE
                    {
                        usUsagePage = 0x01,
                        usUsage = 0x02,
                        dwFlags = RIDEV_REMOVE,
                        hwndTarget = IntPtr.Zero
                    }
                ];

                RegisterRawInputDevices(rid, (uint)rid.Length, (uint)Marshal.SizeOf<RAWINPUTDEVICE>());
            }
            catch
            {
                // Ignore fallback
            }
        }

        private IntPtr WndProc(IntPtr hWnd, uint msg, IntPtr wParam, IntPtr lParam)
        {
            if (msg == WM_CLOSE)
            {
                DestroyWindow(hWnd);
                return IntPtr.Zero;
            }

            return DefWindowProc(hWnd, msg, wParam, lParam);
        }

        private void ProcessRawInput(IntPtr lParam, ref int totalX, ref int totalY)
        {
            byte[] buffer = inputBuffer;
            if (buffer == null)
                return;

            uint dwSize = (uint)buffer.Length;

            fixed (byte* pBuffer = buffer)
            {
                int result = GetRawInputData(
                    lParam,
                    RID_INPUT,
                    (IntPtr)pBuffer,
                    ref dwSize,
                    headerSize);

                if (result >= 0)
                {
                    RAWINPUTHEADER* header = (RAWINPUTHEADER*)pBuffer;

                    if (header->hDevice != IntPtr.Zero)
                    {
                        RAWMOUSE* mouse = (RAWMOUSE*)(pBuffer + headerSize);
                        totalX += mouse->lLastX;
                        totalY += mouse->lLastY;
                    }
                }
            }
        }

        public void Dispose()
        {
            if (disposed)
            {
                return;
            }
            disposed = true;

            UnregisterDevice();

            if (threadId != 0 && messageThread.IsAlive)
            {
                PostThreadMessage(threadId, WM_CLOSE, IntPtr.Zero, IntPtr.Zero);
                messageThread.Join(TimeSpan.FromSeconds(1));
            }

            ready.Dispose();
            inputBuffer = null;
            GC.SuppressFinalize(this);
        }

        private delegate IntPtr WndProcDelegate(IntPtr hWnd, uint msg, IntPtr wParam, IntPtr lParam);

        [StructLayout(LayoutKind.Sequential)]
        private struct WNDCLASSEX
        {
            public uint cbSize;
            public uint style;
            public IntPtr lpfnWndProc;
            public int cbClsExtra;
            public int cbWndExtra;
            public IntPtr hInstance;
            public IntPtr hIcon;
            public IntPtr hCursor;
            public IntPtr hbrBackground;
            public IntPtr lpszMenuName;
            public IntPtr lpszClassName;
            public IntPtr hIconSm;
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct RAWINPUTDEVICE
        {
            public ushort usUsagePage;
            public ushort usUsage;
            public uint dwFlags;
            public IntPtr hwndTarget;
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct RAWINPUTHEADER
        {
            public uint dwType;
            public uint dwSize;
            public IntPtr hDevice;
            public IntPtr wParam;
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct RAWMOUSE
        {
            public ushort usFlags;
            public uint ulButtons;
            public uint ulRawButtons;
            public int lLastX;
            public int lLastY;
            public uint ulExtraInformation;
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct MSG
        {
            public IntPtr hwnd;
            public uint message;
            public IntPtr wParam;
            public IntPtr lParam;
            public uint time;
            public int ptX;
            public int ptY;
        }

        [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
        private static extern IntPtr GetModuleHandle(string lpModuleName);

        [DllImport("kernel32.dll")]
        private static extern uint GetCurrentThreadId();

        [DllImport("user32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
        private static extern ushort RegisterClassEx(ref WNDCLASSEX lpwcx);

        [DllImport("user32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
        [return: MarshalAs(UnmanagedType.Bool)]
        private static extern bool UnregisterClass(string lpClassName, IntPtr hInstance);

        [DllImport("user32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
        private static extern IntPtr CreateWindowEx(
            uint dwExStyle,
            string lpClassName,
            string lpWindowName,
            uint dwStyle,
            int x, int y, int nWidth, int nHeight,
            IntPtr hWndParent,
            IntPtr hMenu,
            IntPtr hInstance,
            IntPtr lpParam);

        [DllImport("user32.dll", SetLastError = true)]
        [return: MarshalAs(UnmanagedType.Bool)]
        private static extern bool DestroyWindow(IntPtr hWnd);

        [DllImport("user32.dll")]
        private static extern IntPtr DefWindowProc(IntPtr hWnd, uint msg, IntPtr wParam, IntPtr lParam);

        [DllImport("user32.dll", SetLastError = true)]
        private static extern bool RegisterRawInputDevices(RAWINPUTDEVICE[] pRawInputDevices, uint uiNumDevices, uint cbSize);

        [DllImport("user32.dll", SetLastError = true)]
        private static extern int GetRawInputData(IntPtr hRawInput, uint uiCommand, IntPtr pData, ref uint pcbSize, uint cbSizeHeader);

        [DllImport("user32.dll")]
        private static extern int GetMessage(out MSG lpMsg, IntPtr hWnd, uint wMsgFilterMin, uint wMsgFilterMax);

        [DllImport("user32.dll")]
        [return: MarshalAs(UnmanagedType.Bool)]
        private static extern bool TranslateMessage(ref MSG lpMsg);

        [DllImport("user32.dll")]
        private static extern IntPtr DispatchMessage(ref MSG lpMsg);

        [DllImport("user32.dll")]
        [return: MarshalAs(UnmanagedType.Bool)]
        private static extern bool PeekMessage(out MSG lpMsg, IntPtr hWnd, uint wMsgFilterMin, uint wMsgFilterMax, uint wRemoveMsg);

        [DllImport("user32.dll", SetLastError = true)]
        [return: MarshalAs(UnmanagedType.Bool)]
        private static extern bool PostThreadMessage(uint idThread, uint Msg, IntPtr wParam, IntPtr lParam);
    }
}