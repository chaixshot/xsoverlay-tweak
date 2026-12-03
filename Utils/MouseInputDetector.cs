using System;
using System.Runtime.InteropServices;
using System.Threading;

namespace xsoverlay_tweak.Utils
{
    public unsafe class MouseInputDetector : IDisposable
    {
        public event Action<int, int> PhysicalMouseMoved;

        private const uint WM_INPUT = 0x00FF;
        private const uint WM_CLOSE = 0x0010;
        private const int RID_INPUT = 0x10000003;
        private const uint RIDEV_INPUTSINK = 0x00000100;
        private const uint RIDEV_REMOVE = 0x00000001;
        private const int MOVEMENT_THRESHOLD = 2;

        private static readonly IntPtr HWND_MESSAGE = new(-3);

        private readonly uint _headerSize = (uint)Marshal.SizeOf<RAWINPUTHEADER>();
        private readonly WndProcDelegate _wndProc;
        private readonly Thread _messageThread;
        private readonly ManualResetEventSlim _ready = new(false);

        private byte[] _inputBuffer = new byte[128];
        private IntPtr _hwnd;
        private uint _threadId;
        private string _className;
        private IntPtr _hInstance;
        private Exception _initException;
        private bool _disposed;

        public IntPtr Handle => _hwnd;

        public MouseInputDetector()
        {
            _wndProc = WndProc;
            _messageThread = new Thread(MessageLoop)
            {
                Name = nameof(MouseInputDetector),
                IsBackground = true
            };
            _messageThread.Start();
            _ready.Wait();

            if (_initException != null)
                throw new InvalidOperationException("Failed to initialize MouseInputDetector.", _initException);
        }

        private void MessageLoop()
        {
            try
            {
                _threadId = GetCurrentThreadId();
                _className = $"XSO_MouseInputDetector_{Guid.NewGuid():N}";
                _hInstance = GetModuleHandle(null);
                IntPtr pClassName = Marshal.StringToHGlobalUni(_className);

                try
                {
                    WNDCLASSEX wc = new()
                    {
                        cbSize = (uint)Marshal.SizeOf<WNDCLASSEX>(),
                        lpfnWndProc = Marshal.GetFunctionPointerForDelegate(_wndProc),
                        hInstance = _hInstance,
                        lpszClassName = pClassName
                    };

                    if (RegisterClassEx(ref wc) == 0)
                        throw new InvalidOperationException($"RegisterClassEx failed. Win32Error={Marshal.GetLastWin32Error()}");
                }
                finally
                {
                    Marshal.FreeHGlobal(pClassName);
                }

                _hwnd = CreateWindowEx(
                    0,
                    _className,
                    string.Empty,
                    0,
                    0, 0, 0, 0,
                    HWND_MESSAGE,
                    IntPtr.Zero,
                    _hInstance,
                    IntPtr.Zero);

                if (_hwnd == IntPtr.Zero)
                {
                    int err = Marshal.GetLastWin32Error();
                    UnregisterClass(_className, _hInstance);
                    _className = null;
                    throw new InvalidOperationException($"CreateWindowEx failed. Win32Error={err}");
                }

                RegisterDevice(_hwnd);
                _ready.Set();

                while (GetMessage(out MSG msg, IntPtr.Zero, 0, 0) > 0)
                {
                    if (msg.message == WM_INPUT)
                        HandleRawInput(msg.lParam);
                    else
                    {
                        TranslateMessage(ref msg);
                        DispatchMessage(ref msg);
                    }
                }
            }
            catch (Exception ex)
            {
                _initException = ex;
                _ready.Set();
            }
            finally
            {
                if (_hwnd != IntPtr.Zero)
                {
                    DestroyWindow(_hwnd);
                    _hwnd = IntPtr.Zero;
                }

                if (_className is not null && _hInstance != IntPtr.Zero)
                {
                    UnregisterClass(_className, _hInstance);
                    _className = null;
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

        private IntPtr WndProc(IntPtr hWnd, uint msg, IntPtr wParam, IntPtr lParam)
        {
            if (msg == WM_INPUT)
            {
                HandleRawInput(lParam);
                return IntPtr.Zero;
            }

            if (msg == WM_CLOSE)
            {
                DestroyWindow(hWnd);
                return IntPtr.Zero;
            }

            return DefWindowProc(hWnd, msg, wParam, lParam);
        }

        private void HandleRawInput(IntPtr lParam)
        {
            byte[] buffer = _inputBuffer;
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
                    _headerSize);

                if (result >= 0)
                {
                    RAWINPUTHEADER* header = (RAWINPUTHEADER*)pBuffer;

                    if (header->hDevice != IntPtr.Zero)
                    {
                        RAWMOUSE* mouse = (RAWMOUSE*)(pBuffer + _headerSize);

                        if (Math.Abs(mouse->lLastX) >= MOVEMENT_THRESHOLD || Math.Abs(mouse->lLastY) >= MOVEMENT_THRESHOLD)
                            PhysicalMouseMoved?.Invoke(mouse->lLastX, mouse->lLastY);
                    }
                }
            }
        }

        public void Dispose()
        {
            if (_disposed)
            {
                return;
            }
            _disposed = true;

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
                // Safe fallback to ensure cleanup still runs
            }

            if (_threadId != 0 && _messageThread.IsAlive)
            {
                PostThreadMessage(_threadId, WM_CLOSE, IntPtr.Zero, IntPtr.Zero);
                _messageThread.Join(TimeSpan.FromSeconds(1));
            }

            _ready.Dispose();
            _inputBuffer = null;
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

        [DllImport("user32.dll", SetLastError = true)]
        [return: MarshalAs(UnmanagedType.Bool)]
        private static extern bool PostThreadMessage(uint idThread, uint Msg, IntPtr wParam, IntPtr lParam);
    }
}