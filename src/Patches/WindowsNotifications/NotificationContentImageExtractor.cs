using Microsoft.Win32;
using System;
using System.Collections.Concurrent;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Runtime.Versioning;
using System.Text;
using System.Xml.Linq;
using xsoverlay_plugin_loader;

namespace xsoverlay_tweak.Patches.WindowsNotifications
{
    [SupportedOSPlatform("windows")]
    public static class NotificationContentImageExtractor
    {
        private const int TargetIconSize = 128;
        private const int MaxContentImageWidth = 360;
        private const int MaxContentImageHeight = 220;

        private const int SQLITE_OK = 0;
        private const int SQLITE_ROW = 100;
        private const int SQLITE_OPEN_READONLY = 0x00000001;
        private const int SQLITE_OPEN_URI = 0x00000040;

        private static readonly string WpnDatabasePath = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Microsoft", "Windows", "Notifications", "wpndatabase.db");
        private static readonly ConcurrentDictionary<string, string> IconBase64Cache = new(StringComparer.OrdinalIgnoreCase);

        public static string TryGetToastImagesBase64(uint notificationId, string packageFamilyName = null, string appName = null)
        {
            string logoIconBase64 = null;

            if (File.Exists(WpnDatabasePath))
            {
                try
                {
                    logoIconBase64 = QueryToastCollectionIconBase64(notificationId, packageFamilyName);
                }
                catch (Exception ex)
                {
                    Logger.Warning($"[WinNotifications] Failed querying toast collection icon for #{notificationId}: {ex.Message}");
                }
            }

            if (string.IsNullOrEmpty(logoIconBase64) && !string.IsNullOrWhiteSpace(packageFamilyName))
                logoIconBase64 = GetBase64Icon(packageFamilyName, appName);

            return logoIconBase64;
        }

        public static string TryGetContentImageBase64(uint notificationId, string packageFamilyName = null)
        {
            if (notificationId == 0 || !File.Exists(WpnDatabasePath))
                return null;

            try
            {
                string payloadXml = QueryNotificationPayloadXml(notificationId);
                if (string.IsNullOrWhiteSpace(payloadXml))
                    return null;

                string imageSrc = ExtractBestImageSrcFromToastXml(payloadXml);
                if (string.IsNullOrWhiteSpace(imageSrc))
                    return null;

                string resolvedPath = ResolveLocalImagePath(imageSrc, packageFamilyName);
                if (string.IsNullOrEmpty(resolvedPath) || !File.Exists(resolvedPath))
                    return null;

                // Read bytes first so we don't lock temp files held by browsers/apps
                byte[] fileBytes = File.ReadAllBytes(resolvedPath);
                if (fileBytes.Length == 0)
                    return null;

                using MemoryStream inMs = new(fileBytes);
                using Image img = Image.FromStream(inMs, useEmbeddedColorManagement: false, validateImageData: true);
                return EncodeContentImageToBase64Png(img);
            }
            catch (Exception ex)
            {
                Logger.Warning($"[WinNotifications] Failed extracting content image for #{notificationId}: {ex.Message}");
                return null;
            }
        }

        private static string GetBase64Icon(string appId, string appName = null)
        {
            string cacheKey = !string.IsNullOrWhiteSpace(appId) ? appId : (appName ?? string.Empty);
            if (string.IsNullOrWhiteSpace(cacheKey) || cacheKey == "Unknown App")
                return null;

            if (IconBase64Cache.TryGetValue(cacheKey, out string cached))
                return string.IsNullOrEmpty(cached) ? null : cached;

            string extracted = ExtractBase64IconUncached(appId);
            if (string.IsNullOrEmpty(extracted) && !string.IsNullOrWhiteSpace(appId))
            {
                int bangIdx = appId.IndexOf('!');
                if (bangIdx > 0)
                {
                    string trimmedAppId = appId[..bangIdx];
                    extracted = ExtractBase64IconUncached(trimmedAppId + "!App") ?? ExtractBase64IconUncached(trimmedAppId);
                }
            }
            if (string.IsNullOrEmpty(extracted) && !string.IsNullOrWhiteSpace(appName) && !string.Equals(appName, appId, StringComparison.OrdinalIgnoreCase))
            {
                extracted = ExtractBase64IconUncached(appName);
            }

            IconBase64Cache[cacheKey] = extracted ?? string.Empty;
            return extracted;
        }

        private static string ExtractBase64IconUncached(string appId)
        {
            if (string.IsNullOrWhiteSpace(appId))
                return null;

            try
            {
                // Check AppUserModelId registry IconUri (used by Zen Browser, Electron/desktop toast apps, etc.)
                string fromRegistry = TryExtractFromRegistryIconUri(appId);
                if (!string.IsNullOrEmpty(fromRegistry))
                    return fromRegistry;

                // Query Windows Shell AppsFolder (works for UWP/MSIX apps and registered desktop shortcuts)
                string fromShell = TryExtractFromAppsFolder(appId);
                if (!string.IsNullOrEmpty(fromShell))
                    return fromShell;

                // Fallback: if appId resolves to an executable path, extract its associated icon
                string fromExe = TryExtractFromExecutablePath(appId);
                if (!string.IsNullOrEmpty(fromExe))
                    return fromExe;
            }
            catch (Exception ex)
            {
                Logger.Warning($"[WinNotifications] Failed extracting icon for '{appId}': {ex.Message}");
            }

            return null;
        }

        private static string TryExtractFromRegistryIconUri(string appId)
        {
            string subKey = $@"Software\Classes\AppUserModelId\{appId}";
            string iconUri = ReadRegString(Registry.CurrentUser, subKey, "IconUri")
                          ?? ReadRegString(Registry.LocalMachine, subKey, "IconUri");

            if (string.IsNullOrWhiteSpace(iconUri))
                return null;

            iconUri = Environment.ExpandEnvironmentVariables(iconUri.Trim());
            if (iconUri.StartsWith("file:///", StringComparison.OrdinalIgnoreCase))
            {
                if (Uri.TryCreate(iconUri, UriKind.Absolute, out Uri uri))
                    iconUri = uri.LocalPath;
            }

            // Handle "path,index" resource syntax
            string filePath = iconUri;
            int iconIndex = 0;
            int commaIdx = iconUri.LastIndexOf(',');
            if (commaIdx > 1 && int.TryParse(iconUri[(commaIdx + 1)..].Trim(), out int parsedIndex))
            {
                filePath = iconUri[..commaIdx].Trim().Trim('"');
                iconIndex = parsedIndex;
            }
            else
            {
                filePath = filePath.Trim('"');
            }

            if (!File.Exists(filePath))
                return null;

            if (filePath.EndsWith(".exe", StringComparison.OrdinalIgnoreCase) ||
                filePath.EndsWith(".dll", StringComparison.OrdinalIgnoreCase) ||
                filePath.EndsWith(".ico", StringComparison.OrdinalIgnoreCase))
            {
                return ExtractIconFromBinaryOrIco(filePath, iconIndex);
            }

            using Image img = Image.FromFile(filePath);
            return EncodeImageToBase64Png(img);
        }

        private static string ReadRegString(RegistryKey root, string subKey, string valueName)
        {
            try
            {
                using RegistryKey key = root.OpenSubKey(subKey);
                return key?.GetValue(valueName) as string;
            }
            catch
            {
                return null;
            }
        }

        private static unsafe string TryExtractFromAppsFolder(string appId)
        {
            string parsingName = $@"shell:AppsFolder\{appId}";
            Guid iidFactory = typeof(IShellItemImageFactory).GUID;
            int hr = SHCreateItemFromParsingName(parsingName, IntPtr.Zero, in iidFactory, out IShellItemImageFactory factory);
            if (hr < 0 || factory == null)
                return null;

            IntPtr hBitmap = IntPtr.Zero;
            try
            {
                // Prefer transparent icon if available; fall back to default resized image
                hr = factory.GetImage(new SIZE(TargetIconSize, TargetIconSize), SIIGBF_ICONONLY | SIIGBF_BIGGERSIZEOK, out hBitmap);
                if (hr < 0 || hBitmap == IntPtr.Zero)
                    hr = factory.GetImage(new SIZE(TargetIconSize, TargetIconSize), SIIGBF_RESIZETOFIT | SIIGBF_BIGGERSIZEOK, out hBitmap);

                if (hr < 0 || hBitmap == IntPtr.Zero)
                    return null;

                return ConvertHBitmapToBase64Png(hBitmap);
            }
            finally
            {
                if (hBitmap != IntPtr.Zero)
                    DeleteObject(hBitmap);
                Marshal.ReleaseComObject(factory);
            }
        }

        private static string TryExtractFromExecutablePath(string appId)
        {
            string candidate = Environment.ExpandEnvironmentVariables(appId.Trim().Trim('"'));
            if (candidate.StartsWith('{'))
            {
                int slash = candidate.IndexOf('\\');
                if (slash > 1 && Guid.TryParse(candidate[..slash], out Guid folderId))
                {
                    if (SHGetKnownFolderPath(in folderId, 0, IntPtr.Zero, out IntPtr pPath) == 0 && pPath != IntPtr.Zero)
                    {
                        try
                        {
                            string baseFolder = Marshal.PtrToStringUni(pPath);
                            if (!string.IsNullOrEmpty(baseFolder))
                                candidate = Path.Combine(baseFolder, candidate[(slash + 1)..]);
                        }
                        finally
                        {
                            Marshal.FreeCoTaskMem(pPath);
                        }
                    }
                }
            }

            if (!File.Exists(candidate))
                return null;

            return ExtractIconFromBinaryOrIco(candidate, 0);
        }

        private static string ExtractIconFromBinaryOrIco(string filePath, int iconIndex)
        {
            if (filePath.EndsWith(".ico", StringComparison.OrdinalIgnoreCase))
            {
                using Icon ico = new(filePath, TargetIconSize, TargetIconSize);
                using Bitmap bmp = ico.ToBitmap();
                return EncodeImageToBase64Png(bmp);
            }

            IntPtr[] large = new IntPtr[1];
            uint count = ExtractIconExW(filePath, iconIndex, large, null, 1);
            if (count > 0 && large[0] != IntPtr.Zero)
            {
                try
                {
                    using Icon ico = Icon.FromHandle(large[0]);
                    using Bitmap bmp = ico.ToBitmap();
                    return EncodeImageToBase64Png(bmp);
                }
                finally
                {
                    DestroyIcon(large[0]);
                }
            }

            using Icon fallback = Icon.ExtractAssociatedIcon(filePath);
            if (fallback == null)
                return null;

            using Bitmap fallbackBmp = fallback.ToBitmap();
            return EncodeImageToBase64Png(fallbackBmp);
        }

        private static unsafe string ConvertHBitmapToBase64Png(IntPtr hBitmap)
        {
            BITMAP bm = default;
            if (GetObjectW(hBitmap, sizeof(BITMAP), &bm) == 0 || bm.bmWidth <= 0 || bm.bmHeight <= 0)
                return null;

            int width = bm.bmWidth;
            int height = bm.bmHeight;

            BITMAPINFO bmi = default;
            bmi.bmiHeader.biSize = sizeof(BITMAPINFOHEADER);
            bmi.bmiHeader.biWidth = width;
            bmi.bmiHeader.biHeight = -height; // top-down
            bmi.bmiHeader.biPlanes = 1;
            bmi.bmiHeader.biBitCount = 32;
            bmi.bmiHeader.biCompression = BI_RGB;

            byte[] pixels = new byte[width * height * 4];
            IntPtr hdc = GetDC(IntPtr.Zero);
            try
            {
                fixed (byte* pPixels = pixels)
                {
                    int lines = GetDIBits(hdc, hBitmap, 0, (uint)height, pPixels, ref bmi, DIB_RGB_COLORS);
                    if (lines == 0)
                        return null;
                }
            }
            finally
            {
                ReleaseDC(IntPtr.Zero, hdc);
            }

            // Detect whether alpha channel is actually populated (some legacy icons output 0 alpha for all pixels)
            bool hasAlpha = false;
            for (int i = 3; i < pixels.Length; i += 4)
            {
                if (pixels[i] != 0)
                {
                    hasAlpha = true;
                    break;
                }
            }

            if (!hasAlpha)
            {
                for (int i = 3; i < pixels.Length; i += 4)
                    pixels[i] = 255;
            }

            PixelFormat pixelFmt = hasAlpha ? PixelFormat.Format32bppPArgb : PixelFormat.Format32bppArgb;
            using Bitmap bmp = new(width, height, pixelFmt);
            BitmapData data = bmp.LockBits(new Rectangle(0, 0, width, height), ImageLockMode.WriteOnly, pixelFmt);
            try
            {
                int rowBytes = width * 4;
                for (int y = 0; y < height; y++)
                    Marshal.Copy(pixels, y * rowBytes, data.Scan0 + (y * data.Stride), rowBytes);
            }
            finally
            {
                bmp.UnlockBits(data);
            }

            return EncodeImageToBase64Png(bmp);
        }

        private static string EncodeImageToBase64Png(Image source)
        {
            if (source.Width <= TargetIconSize && source.Height <= TargetIconSize)
            {
                using MemoryStream ms = new();
                source.Save(ms, ImageFormat.Png);
                return Convert.ToBase64String(ms.ToArray());
            }

            int dstW = TargetIconSize;
            int dstH = TargetIconSize;
            if (source.Width > source.Height)
                dstH = Math.Max(1, (int)Math.Round(source.Height * (TargetIconSize / (double)source.Width)));
            else if (source.Height > source.Width)
                dstW = Math.Max(1, (int)Math.Round(source.Width * (TargetIconSize / (double)source.Height)));

            using Bitmap resized = new(dstW, dstH, PixelFormat.Format32bppArgb);
            using (Graphics g = Graphics.FromImage(resized))
            {
                g.InterpolationMode = InterpolationMode.HighQualityBicubic;
                g.SmoothingMode = SmoothingMode.HighQuality;
                g.PixelOffsetMode = PixelOffsetMode.HighQuality;
                g.DrawImage(source, 0, 0, dstW, dstH);
            }

            using MemoryStream outMs = new();
            resized.Save(outMs, ImageFormat.Png);
            return Convert.ToBase64String(outMs.ToArray());
        }

        internal static string ExtractBestImageSrcFromToastXml(string xml)
        {
            try
            {
                XDocument doc = XDocument.Parse(xml);
                string inlineSrc = null;
                string heroSrc = null;
                string logoSrc = null;

                foreach (XElement img in doc.Descendants().Where(e => string.Equals(e.Name.LocalName, "image", StringComparison.OrdinalIgnoreCase)))
                {
                    string src = img.Attributes().FirstOrDefault(a => string.Equals(a.Name.LocalName, "src", StringComparison.OrdinalIgnoreCase))?.Value;
                    if (string.IsNullOrWhiteSpace(src))
                        continue;

                    string placement = img.Attributes().FirstOrDefault(a => string.Equals(a.Name.LocalName, "placement", StringComparison.OrdinalIgnoreCase))?.Value;
                    if (string.IsNullOrWhiteSpace(placement))
                    {
                        inlineSrc ??= src;
                    }
                    else if (string.Equals(placement, "appLogoOverride", StringComparison.OrdinalIgnoreCase))
                    {
                        logoSrc ??= src;
                    }
                    else if (string.Equals(placement, "hero", StringComparison.OrdinalIgnoreCase))
                    {
                        heroSrc ??= src;
                    }
                    else
                    {
                        inlineSrc ??= src;
                    }
                }

                return logoSrc ?? inlineSrc ?? heroSrc;
            }
            catch
            {
                return null;
            }
        }

        private static string ResolveLocalImagePath(string src, string packageFamilyName)
        {
            if (string.IsNullOrWhiteSpace(src))
                return null;

            string trimmed = src.Trim().Trim('"');

            if (trimmed.StartsWith("file://", StringComparison.OrdinalIgnoreCase))
            {
                if (Uri.TryCreate(trimmed, UriKind.Absolute, out Uri uri) && uri.IsFile)
                    return uri.LocalPath;
                return null;
            }

            if (trimmed.StartsWith("ms-appdata:///", StringComparison.OrdinalIgnoreCase) && !string.IsNullOrWhiteSpace(packageFamilyName))
            {
                string pkgFamily = packageFamilyName;
                int bangIdx = pkgFamily.IndexOf('!');
                if (bangIdx > 0)
                    pkgFamily = pkgFamily[..bangIdx];

                string pkgRoot = Path.Combine(
                    Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                    "Packages", pkgFamily);

                string rel = trimmed["ms-appdata:///".Length..].Replace('/', Path.DirectorySeparatorChar);
                if (rel.StartsWith("local\\", StringComparison.OrdinalIgnoreCase))
                    return Path.Combine(pkgRoot, "LocalState", rel["local\\".Length..]);
                if (rel.StartsWith("temp\\", StringComparison.OrdinalIgnoreCase))
                    return Path.Combine(pkgRoot, "TempState", rel["temp\\".Length..]);
                if (rel.StartsWith("roaming\\", StringComparison.OrdinalIgnoreCase))
                    return Path.Combine(pkgRoot, "RoamingState", rel["roaming\\".Length..]);
                return null;
            }

            string normalizedPath = trimmed.Replace('/', Path.DirectorySeparatorChar);
            if (Path.IsPathFullyQualified(normalizedPath) && !normalizedPath.StartsWith(@"\\", StringComparison.Ordinal))
                return normalizedPath;

            return null;
        }

        private static string EncodeContentImageToBase64Png(Image source)
        {
            if (source.Width <= MaxContentImageWidth && source.Height <= MaxContentImageHeight)
            {
                using MemoryStream ms = new();
                source.Save(ms, ImageFormat.Png);
                return Convert.ToBase64String(ms.ToArray());
            }

            double ratioX = MaxContentImageWidth / (double)source.Width;
            double ratioY = MaxContentImageHeight / (double)source.Height;
            double ratio = Math.Min(ratioX, ratioY);

            int dstW = Math.Max(1, (int)Math.Round(source.Width * ratio));
            int dstH = Math.Max(1, (int)Math.Round(source.Height * ratio));

            using Bitmap resized = new(dstW, dstH, PixelFormat.Format32bppArgb);
            using (Graphics g = Graphics.FromImage(resized))
            {
                g.InterpolationMode = InterpolationMode.HighQualityBicubic;
                g.SmoothingMode = SmoothingMode.HighQuality;
                g.PixelOffsetMode = PixelOffsetMode.HighQuality;
                g.DrawImage(source, 0, 0, dstW, dstH);
            }

            using MemoryStream outMs = new();
            resized.Save(outMs, ImageFormat.Png);
            return Convert.ToBase64String(outMs.ToArray());
        }

        private static unsafe string QueryNotificationPayloadXml(uint notificationId)
        {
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
                sqlite3_busy_timeout(db, 150);

                byte[] sqlUtf8 = "SELECT Payload FROM Notification WHERE Id = ?1 LIMIT 1\0"u8.ToArray();
                IntPtr stmt = IntPtr.Zero;
                fixed (byte* pSql = sqlUtf8)
                {
                    rc = sqlite3_prepare_v2(db, (IntPtr)pSql, -1, out stmt, IntPtr.Zero);
                }
                if (rc != SQLITE_OK || stmt == IntPtr.Zero)
                    return null;

                try
                {
                    sqlite3_bind_int64(stmt, 1, notificationId);
                    if (sqlite3_step(stmt) != SQLITE_ROW)
                        return null;

                    IntPtr blobPtr = sqlite3_column_blob(stmt, 0);
                    int len = sqlite3_column_bytes(stmt, 0);
                    if (blobPtr == IntPtr.Zero || len <= 0)
                        return null;

                    byte[] bytes = new byte[len];
                    Marshal.Copy(blobPtr, bytes, 0, len);
                    return Encoding.UTF8.GetString(bytes);
                }
                finally
                {
                    sqlite3_finalize(stmt);
                }
            }
            finally
            {
                sqlite3_close(db);
            }
        }

        private static unsafe string QueryToastCollectionIconBase64(uint notificationId, string packageFamilyName)
        {
            if (notificationId == 0 || !File.Exists(WpnDatabasePath))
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

                string sql = @"SELECT a.AssetValue, h.PrimaryId
                               FROM Notification n
                               JOIN NotificationHandler h ON n.HandlerId = h.RecordId
                               JOIN HandlerAssets a ON n.HandlerId = a.HandlerId
                               WHERE n.Id = ?1 AND a.AssetKey = 'IconUri'
                               LIMIT 1";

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
                    if (notificationId != 0)
                    {
                        sqlite3_bind_int64(stmt, 1, notificationId);
                    }

                    if (sqlite3_step(stmt) == SQLITE_ROW)
                    {
                        IntPtr assetPtr = sqlite3_column_blob(stmt, 0);
                        int assetLen = sqlite3_column_bytes(stmt, 0);
                        string iconUri = assetPtr != IntPtr.Zero && assetLen > 0
                            ? Encoding.UTF8.GetString((byte*)assetPtr, assetLen)
                            : null;

                        IntPtr primaryPtr = sqlite3_column_blob(stmt, 1);
                        int primaryLen = sqlite3_column_bytes(stmt, 1);
                        string primaryId = primaryPtr != IntPtr.Zero && primaryLen > 0
                            ? Encoding.UTF8.GetString((byte*)primaryPtr, primaryLen)
                            : null;

                        if (!string.IsNullOrWhiteSpace(iconUri))
                        {
                            string pkgFamily = ExtractPackageFamilyName(packageFamilyName)
                                            ?? ExtractPackageFamilyName(primaryId);

                            string resolvedPath = ResolveLocalImagePath(iconUri, pkgFamily);
                            if (!string.IsNullOrEmpty(resolvedPath) && File.Exists(resolvedPath))
                            {
                                byte[] fileBytes = File.ReadAllBytes(resolvedPath);
                                if (fileBytes.Length > 0)
                                {
                                    using MemoryStream inMs = new(fileBytes);
                                    using Image img = Image.FromStream(inMs, useEmbeddedColorManagement: false, validateImageData: true);
                                    return EncodeContentImageToBase64Png(img);
                                }
                            }
                        }
                    }
                }
                finally
                {
                    sqlite3_finalize(stmt);
                }
            }
            finally
            {
                sqlite3_close(db);
            }

            return null;
        }

        private static string ExtractPackageFamilyName(string input)
        {
            if (string.IsNullOrWhiteSpace(input))
                return null;

            string s = input.Trim();
            int bangIdx = s.IndexOf('!');
            if (bangIdx > 0)
                s = s[..bangIdx];

            return s;
        }

        #region Native Imports

        #region winsqlite3 Native Imports

        [DllImport("winsqlite3.dll", CallingConvention = CallingConvention.Cdecl)]
        private static extern int sqlite3_open_v2(IntPtr filenameUtf8, out IntPtr ppDb, int flags, IntPtr zVfs);

        [DllImport("winsqlite3.dll", CallingConvention = CallingConvention.Cdecl)]
        private static extern int sqlite3_close(IntPtr db);

        [DllImport("winsqlite3.dll", CallingConvention = CallingConvention.Cdecl)]
        private static extern int sqlite3_busy_timeout(IntPtr db, int ms);

        [DllImport("winsqlite3.dll", CallingConvention = CallingConvention.Cdecl)]
        private static extern int sqlite3_prepare_v2(IntPtr db, IntPtr zSqlUtf8, int nByte, out IntPtr ppStmt, IntPtr pzTail);

        [DllImport("winsqlite3.dll", CallingConvention = CallingConvention.Cdecl)]
        private static extern int sqlite3_bind_int64(IntPtr stmt, int idx, long value);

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

        #region Win32 Shell / GDI Native Imports

        private const uint SIIGBF_RESIZETOFIT = 0x00000000;
        private const uint SIIGBF_BIGGERSIZEOK = 0x00000001;
        private const uint SIIGBF_ICONONLY = 0x00000004;
        private const uint BI_RGB = 0;
        private const uint DIB_RGB_COLORS = 0;

        [StructLayout(LayoutKind.Sequential)]
        private struct SIZE(int cx, int cy)
        {
            public int cx = cx;
            public int cy = cy;
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct BITMAP
        {
            public int bmType;
            public int bmWidth;
            public int bmHeight;
            public int bmWidthBytes;
            public ushort bmPlanes;
            public ushort bmBitsPixel;
            public IntPtr bmBits;
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct BITMAPINFOHEADER
        {
            public int biSize;
            public int biWidth;
            public int biHeight;
            public short biPlanes;
            public short biBitCount;
            public uint biCompression;
            public uint biSizeImage;
            public int biXPelsPerMeter;
            public int biYPelsPerMeter;
            public uint biClrUsed;
            public uint biClrImportant;
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct BITMAPINFO
        {
            public BITMAPINFOHEADER bmiHeader;
            public uint bmiColors;
        }

        [ComImport]
        [InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        [Guid("bcc18b79-ba16-442f-80c4-8a59c30c463b")]
        private interface IShellItemImageFactory
        {
            [PreserveSig]
            int GetImage(SIZE size, uint flags, out IntPtr phbm);
        }

        [DllImport("shell32.dll", CharSet = CharSet.Unicode)]
        private static extern int SHCreateItemFromParsingName(
            string pszPath,
            IntPtr pbc,
            in Guid riid,
            out IShellItemImageFactory ppv);

        [DllImport("shell32.dll")]
        private static extern int SHGetKnownFolderPath(
            in Guid rfid,
            uint dwFlags,
            IntPtr hToken,
            out IntPtr ppszPath);

        [DllImport("shell32.dll", CharSet = CharSet.Unicode)]
        private static extern uint ExtractIconExW(
            string lpszFile,
            int nIconIndex,
            [Out] IntPtr[] phiconLarge,
            [Out] IntPtr[] phiconSmall,
            uint nIcons);

        [DllImport("user32.dll")]
        private static extern bool DestroyIcon(IntPtr hIcon);

        [DllImport("user32.dll")]
        private static extern IntPtr GetDC(IntPtr hWnd);

        [DllImport("user32.dll")]
        private static extern int ReleaseDC(IntPtr hWnd, IntPtr hDC);

        [DllImport("gdi32.dll")]
        private static extern unsafe int GetObjectW(IntPtr hgdiobj, int cbBuffer, void* lpvObject);

        [DllImport("gdi32.dll")]
        private static extern unsafe int GetDIBits(
            IntPtr hdc,
            IntPtr hbm,
            uint start,
            uint cLines,
            void* lpvBits,
            ref BITMAPINFO lpbmi,
            uint usage);

        [DllImport("gdi32.dll")]
        private static extern bool DeleteObject(IntPtr hObject);

        #endregion

        #endregion
    }
}
