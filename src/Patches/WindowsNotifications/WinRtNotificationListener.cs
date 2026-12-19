using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using System.Runtime.Versioning;
using System.Text;
using System.Threading;
using System.Xml.Linq;
using xsoverlay_plugin_loader;

namespace xsoverlay_tweak.Patches.WindowsNotifications
{
    [SupportedOSPlatform("windows")]
    internal sealed class WinRtNotificationListener : IDisposable
    {
        public readonly record struct ToastNotificationData(uint Id, string AppId, string AppName, string Title, string Content);
        public readonly record struct AppInfoEntry(string AppId, string AppName);

        public event Action<ToastNotificationData> NotificationReceived;

        private const string PushNotificationChannel = "Microsoft-Windows-PushNotification-Platform/Operational";
        private const string ToastDeliveredQuery = "*[System[(EventID=3153)]]";
        private const uint NotificationKindToast = 1;
        private const int RoInitMultithreaded = 1;
        private const int EvtSubscribeToFutureEvents = 1;
        private const int EvtSubscribeActionError = 0;
        private const int EvtSubscribeActionDeliver = 1;

        private readonly Lock _stateLock = new();
        private readonly HashSet<uint> _processedIds = [];
        private readonly ConcurrentDictionary<string, string> _seenApps = new(StringComparer.OrdinalIgnoreCase);

        private volatile bool _isRunning;
        private AutoResetEvent _wakeEvent;
        private ManualResetEventSlim _stopEvent;
        private Thread _workerThread;
        private IntPtr _listenerPtr;
        private IntPtr _evtSubHandle;
        private long _winRtEventToken;
        private bool _hasWinRtToken;
        private unsafe ComCallbackBlock* _notificationChangedHandler;
        private unsafe EvtSubscribeCallbackDelegate _evtCallbackDelegate;
        private GCHandle _selfPin;

        public bool IsRunning => _isRunning;
        public string EventMode { get; private set; } = "Inactive";

        public void Start()
        {
            lock (_stateLock)
            {
                if (_isRunning)
                    return;

                _stopEvent = new ManualResetEventSlim(false);
                _wakeEvent = new AutoResetEvent(false);
                _isRunning = true;

                _workerThread = new Thread(WorkerMain)
                {
                    IsBackground = true,
                    Name = "XSOverlayTweak_WinNotificationListener"
                };
                _workerThread.SetApartmentState(ApartmentState.MTA);
                _workerThread.Start();
            }
        }

        public void Stop()
        {
            Thread threadToJoin;
            lock (_stateLock)
            {
                if (!_isRunning)
                    return;

                _isRunning = false;
                _stopEvent?.Set();
                _wakeEvent?.Set();
                threadToJoin = _workerThread;
                _workerThread = null;
            }

            if (threadToJoin != null && threadToJoin.IsAlive && Thread.CurrentThread != threadToJoin)
                threadToJoin.Join(3000);

            CleanupNativeResources();
        }

        public void Dispose()
        {
            Stop();
        }

        public List<AppInfoEntry> GetDiscoveredApps()
        {
            var result = new List<AppInfoEntry>(_seenApps.Count);

            foreach (KeyValuePair<string, string> kv in _seenApps)
                result.Add(new AppInfoEntry(kv.Key, kv.Value));

            result.Sort((a, b) => string.Compare(a.AppName, b.AppName, StringComparison.OrdinalIgnoreCase));
            return result;
        }

        private unsafe void WorkerMain()
        {
            int roHr = RoInitialize(RoInitMultithreaded);
            bool roInitializedHere = (roHr == 0 || roHr == 1); // S_OK or S_FALSE

            try
            {
                _listenerPtr = GetUserNotificationListenerCurrent();
                if (_listenerPtr == IntPtr.Zero)
                {
                    Logger.Error("UserNotificationListener is unavailable on this OS.");
                    return;
                }

                int accessStatus = RequestAccessSync(_listenerPtr);
                Logger.Info($"Notification listener access status: {accessStatus}");
                if (accessStatus != 1) // UserNotificationListenerAccessStatus.Allowed
                {
                    Logger.Error("Windows Notification access denied.");
                    return;
                }

                // Baseline snapshot of pre-existing notifications so they are not re-pushed
                List<ToastNotificationData> baseline = FetchToastNotifications(_listenerPtr, existingIds: null);
                lock (_processedIds)
                {
                    _processedIds.Clear();
                    foreach (ToastNotificationData item in baseline)
                    {
                        _processedIds.Add(item.Id);
                        RecordSeenApp(item.AppId, item.AppName);
                    }
                }
                Logger.Info($"Baseline cached {baseline.Count} pre-existing notifications.");

                if (IsWindows11OrNewer())
                {
                    if (!TrySubscribeWinRtNotificationChanged() && !TrySubscribeWindowsEventLog())
                    {
                        Logger.Error("Failed to subscribe to Windows notification events.");
                        return;
                    }
                }
                else
                {
                    if (!TrySubscribeWindows10())
                    {
                        Logger.Error("Failed to initialize Windows 10 notification listener.");
                        return;
                    }
                }

                int timeoutMs = IsWindows11OrNewer() ? Timeout.Infinite : 3000;
                WaitHandle[] waitHandles = [_stopEvent.WaitHandle, _wakeEvent];
                while (_isRunning)
                {
                    int signaled = WaitHandle.WaitAny(waitHandles, timeoutMs);
                    if (signaled == 0 || !_isRunning)
                        break;

                    ProcessNewNotifications();
                }
            }
            catch (Exception ex)
            {
                Logger.Error(ex, "Listener thread failed");
            }
            finally
            {
                CleanupNativeResources();
                if (roInitializedHere)
                    RoUninitialize();
            }
        }

        private void ProcessNewNotifications()
        {
            if (!_isRunning || _listenerPtr == IntPtr.Zero)
                return;

            try
            {
                HashSet<uint> knownIds;
                lock (_processedIds)
                    knownIds = [.. _processedIds];

                List<ToastNotificationData> active = FetchToastNotifications(_listenerPtr, knownIds);
                if (active == null || active.Count == 0)
                    return;

                List<ToastNotificationData> newlyAdded = [];

                lock (_processedIds)
                {
                    foreach (ToastNotificationData item in active)
                    {
                        if (item.Id == 0)
                            continue;

                        if (!string.IsNullOrEmpty(item.AppId) && item.AppId != "Unknown App")
                            RecordSeenApp(item.AppId, item.AppName);

                        if (_processedIds.Add(item.Id))
                            newlyAdded.Add(item);
                    }
                }

                foreach (ToastNotificationData toast in newlyAdded)
                    NotificationReceived?.Invoke(toast);
            }
            catch (Exception ex)
            {
                Logger.Error(ex, "Failed processing toast notifications");
            }
        }

        private void RecordSeenApp(string appId, string appName)
        {
            if (string.IsNullOrWhiteSpace(appId) || appId == "Unknown App")
                return;

            string display = string.IsNullOrWhiteSpace(appName) ? appId : appName;
            _seenApps[appId] = display;
        }

        private static bool IsWindows11OrNewer()
        {
            return OperatingSystem.IsWindowsVersionAtLeast(10, 0, 22000);
        }

        private bool TrySubscribeWindows10()
        {
            if (!_selfPin.IsAllocated)
                _selfPin = GCHandle.Alloc(this);

            TrySubscribeWindowsEventLog();

            EventMode = "Windows 10 Polling Listener";
            Logger.Info("Initialized Windows 10 notification polling listener method.");
            return true;
        }

        private unsafe bool TrySubscribeWinRtNotificationChanged()
        {
            try
            {
                if (!_selfPin.IsAllocated)
                    _selfPin = GCHandle.Alloc(this);

                _notificationChangedHandler = CreateComCallback(IID_TypedEventHandler_NotifChanged, (delegate* unmanaged[Stdcall]<IntPtr, IntPtr, IntPtr, int>)&OnWinRtNotificationChanged, (IntPtr)_selfPin);

                long token = 0;
                int hr = ((delegate* unmanaged[Stdcall]<IntPtr, IntPtr, long*, int>)GetVtbl(_listenerPtr)[8])(_listenerPtr, (IntPtr)_notificationChangedHandler, &token);

                if (hr >= 0)
                {
                    _winRtEventToken = token;
                    _hasWinRtToken = true;
                    EventMode = "WinRT NotificationChanged";
                    Logger.Info("Subscribed via WinRT UserNotificationListener::NotificationChanged.");
                    return true;
                }

                FreeComCallback(_notificationChangedHandler);
                _notificationChangedHandler = null;
                Logger.Info($"WinRT NotificationChanged unavailable unpackaged (0x{hr:X8}); using Windows Event Log subscription.");
            }
            catch (Exception ex)
            {
                Logger.Error($"WinRT event subscription failed: {ex.Message}");
            }

            return false;
        }

        private bool TrySubscribeWindowsEventLog()
        {
            if (!_selfPin.IsAllocated)
                _selfPin = GCHandle.Alloc(this);

            _evtCallbackDelegate = OnWindowsEventLogDelivered;
            IntPtr hSub = EvtSubscribe(IntPtr.Zero, IntPtr.Zero, PushNotificationChannel, ToastDeliveredQuery, IntPtr.Zero, (IntPtr)_selfPin, _evtCallbackDelegate, EvtSubscribeToFutureEvents);

            if (hSub == IntPtr.Zero)
            {
                int err = Marshal.GetLastWin32Error();
                Logger.Error($"EvtSubscribe failed with Win32 error {err}.");
                return false;
            }

            _evtSubHandle = hSub;
            EventMode = "Windows EventLog (EvtSubscribe)";
            Logger.Info("Subscribed to PushNotification-Platform toast events.");
            return true;
        }

        private static uint OnWindowsEventLogDelivered(int action, IntPtr userContext, IntPtr hEvent)
        {
            try
            {
                if (userContext == IntPtr.Zero)
                    return 0;

                var handle = GCHandle.FromIntPtr(userContext);
                if (handle.Target is not WinRtNotificationListener self || !self._isRunning)
                    return 0;

                if (action == EvtSubscribeActionDeliver)
                    self._wakeEvent?.Set();
                else if (action == EvtSubscribeActionError)
                    Logger.Error($"Event Log subscription error ({(uint)hEvent.ToInt64()}).");
            }
            catch
            {
                // Keep callback exception-safe
            }
            return 0;
        }

        [UnmanagedCallersOnly(CallConvs = [typeof(CallConvStdcall)])]
        private static unsafe int OnWinRtNotificationChanged(IntPtr thisPtr, IntPtr sender, IntPtr args)
        {
            try
            {
                var block = (ComCallbackBlock*)thisPtr;
                if (block != null && block->Context != IntPtr.Zero)
                {
                    var handle = GCHandle.FromIntPtr(block->Context);
                    if (handle.Target is WinRtNotificationListener self && self._isRunning)
                    {
                        if (args != IntPtr.Zero)
                        {
                            int changeKind = 0;
                            ((delegate* unmanaged[Stdcall]<IntPtr, int*, int>)GetVtbl(args)[6])(args, &changeKind);
                            if (changeKind == 1) // Removed
                            {
                                return 0;
                            }
                        }
                        self._wakeEvent?.Set();
                    }
                }
            }
            catch
            {
                // Never throw across unmanaged WinRT boundary
            }
            return 0;
        }

        private unsafe void CleanupNativeResources()
        {
            if (_hasWinRtToken && _listenerPtr != IntPtr.Zero)
            {
                try
                {
                    ((delegate* unmanaged[Stdcall]<IntPtr, long, int>)GetVtbl(_listenerPtr)[9])(_listenerPtr, _winRtEventToken);
                }
                catch { }
                _hasWinRtToken = false;
                _winRtEventToken = 0;
            }

            if (_notificationChangedHandler != null)
            {
                _notificationChangedHandler->Context = IntPtr.Zero;
                ReleaseComCallback(_notificationChangedHandler);
                _notificationChangedHandler = null;
            }

            if (_evtSubHandle != IntPtr.Zero)
            {
                EvtClose(_evtSubHandle);
                _evtSubHandle = IntPtr.Zero;
            }

            if (_listenerPtr != IntPtr.Zero)
            {
                Marshal.Release(_listenerPtr);
                _listenerPtr = IntPtr.Zero;
            }

            if (_selfPin.IsAllocated)
                _selfPin.Free();

            _wakeEvent?.Dispose();
            _wakeEvent = null;
            _stopEvent?.Dispose();
            _stopEvent = null;
            EventMode = "Inactive";
        }

        #region WinRT COM Interop

        private static readonly Guid IID_IUnknown = new("00000000-0000-0000-C000-000000000046");
        private static readonly Guid IID_IAgileObject = new("94EA2B94-E9CC-49E0-C0FF-EE64CA8F5B90");
        private static readonly Guid IID_IUserNotificationListenerStatics = new("FF6123CF-4386-4AA3-B73D-B804E5B63B23");
        private static readonly Guid IID_IKnownNotificationBindingsStatics = new("79427BAE-A8B7-4D58-89EA-76A7B7BCCDED");
        private static readonly Guid IID_IAsyncInfo = new("00000036-0000-0000-C000-000000000046");
        private static readonly Guid IID_Completed_AccessStatus = new("F09E843A-13CB-559B-A9FC-015722C2CD57");
        private static readonly Guid IID_Completed_NotifList = new("9E42ED08-45B3-5643-B5C7-B216F5781594");
        private static readonly Guid IID_TypedEventHandler_NotifChanged = new("10242902-B897-5507-9922-2C0A7D34464D");

        private static unsafe IntPtr* GetVtbl(IntPtr obj) => *(IntPtr**)obj;

        private static unsafe IntPtr GetActivationFactory(string className, Guid iid)
        {
            IntPtr hStr = CreateHString(className);
            try
            {
                int hr = RoGetActivationFactory(hStr, ref iid, out IntPtr factory);
                return hr >= 0 ? factory : IntPtr.Zero;
            }
            finally
            {
                if (hStr != IntPtr.Zero)
                    WindowsDeleteString(hStr);
            }
        }

        private static unsafe IntPtr GetUserNotificationListenerCurrent()
        {
            IntPtr statics = GetActivationFactory("Windows.UI.Notifications.Management.UserNotificationListener", IID_IUserNotificationListenerStatics);
            if (statics == IntPtr.Zero)
                return IntPtr.Zero;

            try
            {
                IntPtr listener = IntPtr.Zero;
                int hr = ((delegate* unmanaged[Stdcall]<IntPtr, IntPtr*, int>)GetVtbl(statics)[6])(statics, &listener);
                return hr >= 0 ? listener : IntPtr.Zero;
            }
            finally
            {
                Marshal.Release(statics);
            }
        }

        private static unsafe int RequestAccessSync(IntPtr listener)
        {
            IntPtr asyncOp = IntPtr.Zero;
            int hr = ((delegate* unmanaged[Stdcall]<IntPtr, IntPtr*, int>)GetVtbl(listener)[6])(listener, &asyncOp);
            if (hr < 0 || asyncOp == IntPtr.Zero)
                return 0;

            try
            {
                if (!WaitForAsyncOperation(asyncOp, IID_Completed_AccessStatus))
                    return 0;

                int status = 0;
                hr = ((delegate* unmanaged[Stdcall]<IntPtr, int*, int>)GetVtbl(asyncOp)[8])(asyncOp, &status);
                return hr >= 0 ? status : 0;
            }
            finally
            {
                Marshal.Release(asyncOp);
            }
        }

        private static unsafe List<ToastNotificationData> FetchFromDatabase(HashSet<uint> existingIds)
        {
            if (!File.Exists(WpnDatabasePath))
                return null;

            string uri = "file:///" + WpnDatabasePath.Replace('\\', '/') + "?mode=ro";
            byte[] uriUtf8 = Encoding.UTF8.GetBytes(uri + '\0');

            IntPtr db = IntPtr.Zero;
            int rc;
            fixed (byte* pUri = uriUtf8)
            {
                rc = sqlite3_open_v2((IntPtr)pUri, out db, SQLITE_OPEN_READONLY | SQLITE_OPEN_URI, IntPtr.Zero);
            }
            if (rc != SQLITE_OK || db == IntPtr.Zero)
            {
                if (db != IntPtr.Zero) sqlite3_close(db);
                return null;
            }

            try
            {
                sqlite3_busy_timeout(db, 500);

                string sql = @"SELECT n.Id, h.PrimaryId, a.AssetValue, n.Payload
                               FROM Notification n
                               JOIN NotificationHandler h ON n.HandlerId = h.RecordId
                               LEFT JOIN HandlerAssets a ON n.HandlerId = a.HandlerId AND a.AssetKey = 'DisplayName'
                               ORDER BY n.Id DESC LIMIT 30";

                byte[] sqlUtf8 = Encoding.UTF8.GetBytes(sql + '\0');
                IntPtr stmt = IntPtr.Zero;
                fixed (byte* pSql = sqlUtf8)
                {
                    rc = sqlite3_prepare_v2(db, (IntPtr)pSql, -1, out stmt, IntPtr.Zero);
                }
                if (rc != SQLITE_OK || stmt == IntPtr.Zero)
                    return null;

                try
                {
                    List<ToastNotificationData> list = [];
                    while (sqlite3_step(stmt) == SQLITE_ROW)
                    {
                        uint id = (uint)sqlite3_column_int64(stmt, 0);

                        IntPtr primPtr = sqlite3_column_blob(stmt, 1);
                        int primLen = sqlite3_column_bytes(stmt, 1);
                        string primaryId = primPtr != IntPtr.Zero && primLen > 0 ? Encoding.UTF8.GetString((byte*)primPtr, primLen) : "Unknown App";

                        IntPtr dispPtr = sqlite3_column_blob(stmt, 2);
                        int dispLen = sqlite3_column_bytes(stmt, 2);
                        string displayName = dispPtr != IntPtr.Zero && dispLen > 0 ? Encoding.UTF8.GetString((byte*)dispPtr, dispLen) : null;

                        string appId = primaryId;
                        string appName = !string.IsNullOrWhiteSpace(displayName) ? displayName : primaryId;

                        if (existingIds != null && existingIds.Contains(id))
                        {
                            list.Add(new ToastNotificationData(id, string.Empty, string.Empty, string.Empty, string.Empty));
                            continue;
                        }

                        IntPtr payPtr = sqlite3_column_blob(stmt, 3);
                        int payLen = sqlite3_column_bytes(stmt, 3);
                        string payloadXml = payPtr != IntPtr.Zero && payLen > 0 ? Encoding.UTF8.GetString((byte*)payPtr, payLen) : null;

                        string title = string.Empty;
                        string content = string.Empty;

                        if (!string.IsNullOrWhiteSpace(payloadXml))
                        {
                            ParseToastXml(payloadXml, out title, out content);
                        }

                        list.Add(new ToastNotificationData(id, appId, appName, title, content));
                    }

                    return list;
                }
                finally
                {
                    sqlite3_finalize(stmt);
                }
            }
            catch
            {
                return null;
            }
            finally
            {
                sqlite3_close(db);
            }
        }

        private static void ParseToastXml(string xml, out string title, out string content)
        {
            title = string.Empty;
            content = string.Empty;
            try
            {
                XDocument doc = XDocument.Parse(xml);
                var texts = doc.Descendants()
                    .Where(e => string.Equals(e.Name.LocalName, "text", StringComparison.OrdinalIgnoreCase))
                    .Select(e => e.Value?.Trim())
                    .Where(v => !string.IsNullOrEmpty(v))
                    .ToList();

                if (texts.Count > 0)
                    title = texts[0];
                if (texts.Count > 1)
                    content = string.Join("\n", texts.Skip(1));
            }
            catch
            {
            }
        }

        private static unsafe List<ToastNotificationData> FetchToastNotifications(IntPtr listener, HashSet<uint> existingIds)
        {
            var dbList = FetchFromDatabase(existingIds);
            if (dbList != null)
                return dbList;

            IntPtr asyncOp = IntPtr.Zero;
            int hr = ((delegate* unmanaged[Stdcall]<IntPtr, uint, IntPtr*, int>)GetVtbl(listener)[10])(listener, NotificationKindToast, &asyncOp);
            if (hr < 0 || asyncOp == IntPtr.Zero)
                return null;

            List<ToastNotificationData> result = [];
            IntPtr vectorView = IntPtr.Zero;
            IntPtr toastGenericHStr = IntPtr.Zero;
            try
            {
                if (!WaitForAsyncOperation(asyncOp, IID_Completed_NotifList))
                    return null;

                hr = ((delegate* unmanaged[Stdcall]<IntPtr, IntPtr*, int>)GetVtbl(asyncOp)[8])(asyncOp, &vectorView);
                if (hr < 0 || vectorView == IntPtr.Zero)
                    return null;

                uint size = 0;
                hr = ((delegate* unmanaged[Stdcall]<IntPtr, uint*, int>)GetVtbl(vectorView)[7])(vectorView, &size);
                if (hr < 0)
                    return null;

                for (uint i = 0; i < size; i++)
                {
                    IntPtr userNotif = IntPtr.Zero;
                    if (((delegate* unmanaged[Stdcall]<IntPtr, uint, IntPtr*, int>)GetVtbl(vectorView)[6])(vectorView, i, &userNotif) >= 0 && userNotif != IntPtr.Zero)
                    {
                        try
                        {
                            uint id = 0;
                            ((delegate* unmanaged[Stdcall]<IntPtr, uint*, int>)GetVtbl(userNotif)[8])(userNotif, &id);

                            if (existingIds != null && existingIds.Contains(id))
                                result.Add(new ToastNotificationData(id, string.Empty, string.Empty, string.Empty, string.Empty));
                            else
                            {
                                bool parseText = existingIds != null;
                                if (parseText && toastGenericHStr == IntPtr.Zero)
                                    toastGenericHStr = GetToastGenericHString();

                                result.Add(ExtractNotification(userNotif, id, toastGenericHStr, parseText));
                            }
                        }
                        finally
                        {
                            Marshal.Release(userNotif);
                        }
                    }
                }
            }
            finally
            {
                if (toastGenericHStr != IntPtr.Zero)
                    WindowsDeleteString(toastGenericHStr);
                if (vectorView != IntPtr.Zero)
                    Marshal.Release(vectorView);
                Marshal.Release(asyncOp);
            }

            return result;
        }

        private static unsafe ToastNotificationData ExtractNotification(IntPtr userNotif, uint id, IntPtr toastGenericHStr, bool includeText)
        {

            string appId = "Unknown App";
            string appName = "Unknown App";
            IntPtr appInfo = IntPtr.Zero;
            if (((delegate* unmanaged[Stdcall]<IntPtr, IntPtr*, int>)GetVtbl(userNotif)[7])(userNotif, &appInfo) >= 0 && appInfo != IntPtr.Zero)
            {
                try
                {
                    IntPtr aumidHStr = IntPtr.Zero;
                    if (((delegate* unmanaged[Stdcall]<IntPtr, IntPtr*, int>)GetVtbl(appInfo)[7])(appInfo, &aumidHStr) >= 0 && aumidHStr != IntPtr.Zero)
                    {
                        string parsedId = ConsumeHString(aumidHStr);
                        if (!string.IsNullOrEmpty(parsedId))
                        {
                            appId = parsedId;
                            appName = parsedId;
                        }
                    }

                    IntPtr displayInfo = IntPtr.Zero;
                    if (((delegate* unmanaged[Stdcall]<IntPtr, IntPtr*, int>)GetVtbl(appInfo)[8])(appInfo, &displayInfo) >= 0 && displayInfo != IntPtr.Zero)
                    {
                        try
                        {
                            IntPtr displayHStr = IntPtr.Zero;
                            if (((delegate* unmanaged[Stdcall]<IntPtr, IntPtr*, int>)GetVtbl(displayInfo)[6])(displayInfo, &displayHStr) >= 0 && displayHStr != IntPtr.Zero)
                            {
                                string parsedName = ConsumeHString(displayHStr);
                                if (!string.IsNullOrWhiteSpace(parsedName))
                                    appName = parsedName;
                            }
                        }
                        finally
                        {
                            Marshal.Release(displayInfo);
                        }
                    }
                }
                finally
                {
                    Marshal.Release(appInfo);
                }
            }

            string title = string.Empty;
            string content = string.Empty;
            if (!includeText)
                return new ToastNotificationData(id, appId, appName, title, content);

            IntPtr notification = IntPtr.Zero;
            if (((delegate* unmanaged[Stdcall]<IntPtr, IntPtr*, int>)GetVtbl(userNotif)[6])(userNotif, &notification) >= 0 && notification != IntPtr.Zero)
            {
                try
                {
                    IntPtr visual = IntPtr.Zero;
                    if (((delegate* unmanaged[Stdcall]<IntPtr, IntPtr*, int>)GetVtbl(notification)[8])(notification, &visual) >= 0 && visual != IntPtr.Zero)
                    {
                        try
                        {
                            IntPtr binding = IntPtr.Zero;
                            if (toastGenericHStr != IntPtr.Zero)
                                ((delegate* unmanaged[Stdcall]<IntPtr, IntPtr, IntPtr*, int>)GetVtbl(visual)[9])(visual, toastGenericHStr, &binding);

                            if (binding == IntPtr.Zero)
                            {
                                IntPtr bindings = IntPtr.Zero;
                                if (((delegate* unmanaged[Stdcall]<IntPtr, IntPtr*, int>)GetVtbl(visual)[8])(visual, &bindings) >= 0 && bindings != IntPtr.Zero)
                                {
                                    try
                                    {
                                        uint bCount = 0;
                                        if (((delegate* unmanaged[Stdcall]<IntPtr, uint*, int>)GetVtbl(bindings)[7])(bindings, &bCount) >= 0 && bCount > 0)
                                            ((delegate* unmanaged[Stdcall]<IntPtr, uint, IntPtr*, int>)GetVtbl(bindings)[6])(bindings, 0, &binding);
                                    }
                                    finally
                                    {
                                        Marshal.Release(bindings);
                                    }
                                }
                            }

                            if (binding != IntPtr.Zero)
                            {
                                try
                                {
                                    IntPtr textElements = IntPtr.Zero;
                                    if (((delegate* unmanaged[Stdcall]<IntPtr, IntPtr*, int>)GetVtbl(binding)[11])(binding, &textElements) >= 0 && textElements != IntPtr.Zero)
                                    {
                                        try
                                        {
                                            uint tCount = 0;
                                            if (((delegate* unmanaged[Stdcall]<IntPtr, uint*, int>)GetVtbl(textElements)[7])(textElements, &tCount) >= 0 && tCount > 0)
                                            {
                                                StringBuilder sb = new();
                                                for (uint t = 0; t < tCount; t++)
                                                {
                                                    IntPtr textObj = IntPtr.Zero;
                                                    if (((delegate* unmanaged[Stdcall]<IntPtr, uint, IntPtr*, int>)GetVtbl(textElements)[6])(textElements, t, &textObj) >= 0 && textObj != IntPtr.Zero)
                                                    {
                                                        try
                                                        {
                                                            IntPtr textHStr = IntPtr.Zero;
                                                            if (((delegate* unmanaged[Stdcall]<IntPtr, IntPtr*, int>)GetVtbl(textObj)[6])(textObj, &textHStr) >= 0 && textHStr != IntPtr.Zero)
                                                            {
                                                                string str = ConsumeHString(textHStr);
                                                                if (t == 0)
                                                                    title = str;
                                                                else
                                                                {
                                                                    if (sb.Length > 0) sb.Append('\n');
                                                                    sb.Append(str);
                                                                }
                                                            }
                                                        }
                                                        finally
                                                        {
                                                            Marshal.Release(textObj);
                                                        }
                                                    }
                                                }
                                                content = sb.ToString();
                                            }
                                        }
                                        finally
                                        {
                                            Marshal.Release(textElements);
                                        }
                                    }
                                }
                                finally
                                {
                                    Marshal.Release(binding);
                                }
                            }
                        }
                        finally
                        {
                            Marshal.Release(visual);
                        }
                    }
                }
                finally
                {
                    Marshal.Release(notification);
                }
            }

            return new ToastNotificationData(id, appId, appName, title, content);
        }

        private static unsafe IntPtr GetToastGenericHString()
        {
            IntPtr statics = GetActivationFactory("Windows.UI.Notifications.KnownNotificationBindings", IID_IKnownNotificationBindingsStatics);
            if (statics == IntPtr.Zero)
                return CreateHString("ToastGeneric");

            try
            {
                IntPtr hStr = IntPtr.Zero;
                int hr = ((delegate* unmanaged[Stdcall]<IntPtr, IntPtr*, int>)GetVtbl(statics)[6])(statics, &hStr);
                return (hr >= 0 && hStr != IntPtr.Zero) ? hStr : CreateHString("ToastGeneric");
            }
            finally
            {
                Marshal.Release(statics);
            }
        }

        private static unsafe bool WaitForAsyncOperation(IntPtr asyncOp, Guid completedHandlerIid)
        {
            Guid asyncInfoIid = IID_IAsyncInfo;
            if (Marshal.QueryInterface(asyncOp, in asyncInfoIid, out IntPtr asyncInfo) >= 0 && asyncInfo != IntPtr.Zero)
            {
                try
                {
                    int status = 0;
                    if (((delegate* unmanaged[Stdcall]<IntPtr, int*, int>)GetVtbl(asyncInfo)[7])(asyncInfo, &status) >= 0 && status != 0)
                        return status == 1; // AsyncStatus.Completed
                }
                finally
                {
                    Marshal.Release(asyncInfo);
                }
            }

            using var doneEvent = new ManualResetEventSlim(false);
            GCHandle pin = GCHandle.Alloc(doneEvent);
            ComCallbackBlock* cb = CreateComCallback(
                completedHandlerIid,
                (delegate* unmanaged[Stdcall]<IntPtr, IntPtr, int, int>)&OnAsyncCompleted,
                (IntPtr)pin);
            try
            {
                int hr = ((delegate* unmanaged[Stdcall]<IntPtr, IntPtr, int>)GetVtbl(asyncOp)[6])(asyncOp, (IntPtr)cb);
                if (hr < 0)
                    return false;

                return doneEvent.Wait(10000);
            }
            finally
            {
                cb->Context = IntPtr.Zero;
                ReleaseComCallback(cb);
                pin.Free();
            }
        }

        [UnmanagedCallersOnly(CallConvs = [typeof(CallConvStdcall)])]
        private static unsafe int OnAsyncCompleted(IntPtr thisPtr, IntPtr asyncOp, int asyncStatus)
        {
            try
            {
                var block = (ComCallbackBlock*)thisPtr;
                if (block != null && block->Context != IntPtr.Zero)
                {
                    var handle = GCHandle.FromIntPtr(block->Context);
                    if (handle.Target is ManualResetEventSlim ev)
                        ev.Set();
                }
            }
            catch { }
            return 0;
        }

        [StructLayout(LayoutKind.Sequential)]
        private unsafe struct ComCallbackBlock
        {
            public IntPtr* Vtbl;
            public Guid HandlerIid;
            public IntPtr Context;
            public int RefCount;
        }

        private static unsafe ComCallbackBlock* CreateComCallback(Guid handlerIid, void* invokeFn, IntPtr context)
        {
            IntPtr* vtbl = (IntPtr*)Marshal.AllocHGlobal(sizeof(IntPtr) * 4);
            vtbl[0] = (IntPtr)(delegate* unmanaged[Stdcall]<IntPtr, Guid*, IntPtr*, int>)&ComCallbackQueryInterface;
            vtbl[1] = (IntPtr)(delegate* unmanaged[Stdcall]<IntPtr, uint>)&ComCallbackAddRef;
            vtbl[2] = (IntPtr)(delegate* unmanaged[Stdcall]<IntPtr, uint>)&ComCallbackRelease;
            vtbl[3] = (IntPtr)invokeFn;

            var block = (ComCallbackBlock*)Marshal.AllocHGlobal(sizeof(ComCallbackBlock));
            block->Vtbl = vtbl;
            block->HandlerIid = handlerIid;
            block->Context = context;
            block->RefCount = 1;
            return block;
        }

        private static unsafe void FreeComCallback(ComCallbackBlock* block)
        {
            if (block == null) return;
            if (block->Vtbl != null)
            {
                Marshal.FreeHGlobal((IntPtr)block->Vtbl);
                block->Vtbl = null;
            }
            Marshal.FreeHGlobal((IntPtr)block);
        }

        [UnmanagedCallersOnly(CallConvs = [typeof(CallConvStdcall)])]
        private static unsafe int ComCallbackQueryInterface(IntPtr thisPtr, Guid* riid, IntPtr* ppv)
        {
            if (ppv == null || riid == null) return unchecked((int)0x80004003);
            var block = (ComCallbackBlock*)thisPtr;
            Guid target = *riid;
            if (target == IID_IUnknown || target == IID_IAgileObject || target == block->HandlerIid)
            {
                *ppv = thisPtr;
                Interlocked.Increment(ref block->RefCount);
                return 0;
            }
            *ppv = IntPtr.Zero;
            return unchecked((int)0x80004002); // E_NOINTERFACE
        }

        [UnmanagedCallersOnly(CallConvs = [typeof(CallConvStdcall)])]
        private static unsafe uint ComCallbackAddRef(IntPtr thisPtr)
        {
            var block = (ComCallbackBlock*)thisPtr;
            return (uint)Interlocked.Increment(ref block->RefCount);
        }

        private static unsafe uint ReleaseComCallback(ComCallbackBlock* block)
        {
            if (block == null) return 0;
            int remaining = Interlocked.Decrement(ref block->RefCount);
            if (remaining == 0)
            {
                FreeComCallback(block);
            }
            return (uint)Math.Max(0, remaining);
        }

        [UnmanagedCallersOnly(CallConvs = [typeof(CallConvStdcall)])]
        private static unsafe uint ComCallbackRelease(IntPtr thisPtr)
        {
            return ReleaseComCallback((ComCallbackBlock*)thisPtr);
        }

        private static unsafe IntPtr CreateHString(string value)
        {
            fixed (char* ptr = value)
            {
                int hr = WindowsCreateString(ptr, value.Length, out IntPtr hStr);
                return hr >= 0 ? hStr : IntPtr.Zero;
            }
        }

        private static unsafe string ConsumeHString(IntPtr hStr)
        {
            try
            {
                char* ptr = WindowsGetStringRawBuffer(hStr, out uint len);
                return ptr != null && len > 0 ? new string(ptr, 0, (int)len) : string.Empty;
            }
            finally
            {
                WindowsDeleteString(hStr);
            }
        }

        [UnmanagedFunctionPointer(CallingConvention.StdCall)]
        private delegate uint EvtSubscribeCallbackDelegate(int action, IntPtr userContext, IntPtr hEvent);

        [DllImport("combase.dll")]
        private static extern int RoInitialize(int initType);

        [DllImport("combase.dll")]
        private static extern void RoUninitialize();

        [DllImport("combase.dll")]
        private static extern int RoGetActivationFactory(IntPtr activatableClassId, ref Guid iid, out IntPtr factory);

        [DllImport("combase.dll")]
        private static extern unsafe int WindowsCreateString(char* sourceString, int length, out IntPtr hstring);

        [DllImport("combase.dll")]
        private static extern int WindowsDeleteString(IntPtr hstring);

        [DllImport("combase.dll")]
        private static extern unsafe char* WindowsGetStringRawBuffer(IntPtr hstring, out uint length);

        [DllImport("wevtapi.dll", CharSet = CharSet.Unicode, SetLastError = true)]
        private static extern IntPtr EvtSubscribe(
            IntPtr session,
            IntPtr signalEvent,
            string channelPath,
            string query,
            IntPtr bookmark,
            IntPtr context,
            EvtSubscribeCallbackDelegate callback,
            int flags);

        [DllImport("wevtapi.dll", SetLastError = true)]
        private static extern bool EvtClose(IntPtr handle);

        #region winsqlite3 Native Imports

        private static readonly string WpnDatabasePath = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Microsoft", "Windows", "Notifications", "wpndatabase.db");
        private const int SQLITE_OK = 0;
        private const int SQLITE_ROW = 100;
        private const int SQLITE_OPEN_READONLY = 0x00000001;
        private const int SQLITE_OPEN_URI = 0x00000040;

        [DllImport("winsqlite3.dll", CallingConvention = CallingConvention.Cdecl)]
        private static extern int sqlite3_open_v2(IntPtr filenameUtf8, out IntPtr ppDb, int flags, IntPtr zVfs);

        [DllImport("winsqlite3.dll", CallingConvention = CallingConvention.Cdecl)]
        private static extern int sqlite3_close(IntPtr db);

        [DllImport("winsqlite3.dll", CallingConvention = CallingConvention.Cdecl)]
        private static extern int sqlite3_busy_timeout(IntPtr db, int ms);

        [DllImport("winsqlite3.dll", CallingConvention = CallingConvention.Cdecl)]
        private static extern int sqlite3_prepare_v2(IntPtr db, IntPtr zSqlUtf8, int nByte, out IntPtr ppStmt, IntPtr pzTail);

        [DllImport("winsqlite3.dll", CallingConvention = CallingConvention.Cdecl)]
        private static extern int sqlite3_step(IntPtr stmt);

        [DllImport("winsqlite3.dll", CallingConvention = CallingConvention.Cdecl)]
        private static extern long sqlite3_column_int64(IntPtr stmt, int iCol);

        [DllImport("winsqlite3.dll", CallingConvention = CallingConvention.Cdecl)]
        private static extern IntPtr sqlite3_column_blob(IntPtr stmt, int iCol);

        [DllImport("winsqlite3.dll", CallingConvention = CallingConvention.Cdecl)]
        private static extern int sqlite3_column_bytes(IntPtr stmt, int iCol);

        [DllImport("winsqlite3.dll", CallingConvention = CallingConvention.Cdecl)]
        private static extern int sqlite3_finalize(IntPtr stmt);

        #endregion

        #endregion
    }
}
