using System;
using System.ComponentModel;
using System.IO;
using System.Net;
using System.Runtime.InteropServices;

namespace iPaVersion
{
    // Use a private session so Fiddler cannot proxy its own plugin requests.
    internal static class WinHttp
    {
        const int NoProxy = 1, SecureProtocols = 84, Tls12 = 0x800;
        const int SecureRequest = 0x00800000, NumericStatus = 0x20000000 | 19;

        [DllImport("winhttp.dll", CharSet=CharSet.Unicode, ExactSpelling=true, SetLastError=true)]
        static extern IntPtr WinHttpOpen(string agent, int access, string proxy, string bypass, int flags);
        [DllImport("winhttp.dll", SetLastError=true)]
        static extern bool WinHttpSetOption(IntPtr handle, int option, ref int value, int size);
        [DllImport("winhttp.dll", SetLastError=true)]
        static extern bool WinHttpSetTimeouts(IntPtr handle, int resolve, int connect, int send, int receive);
        [DllImport("winhttp.dll", CharSet=CharSet.Unicode, ExactSpelling=true, SetLastError=true)]
        static extern IntPtr WinHttpConnect(IntPtr session, string host, ushort port, int reserved);
        [DllImport("winhttp.dll", CharSet=CharSet.Unicode, ExactSpelling=true, SetLastError=true)]
        static extern IntPtr WinHttpOpenRequest(IntPtr connection, string verb, string path,
            string version, string referer, IntPtr types, int flags);
        [DllImport("winhttp.dll", CharSet=CharSet.Unicode, ExactSpelling=true, SetLastError=true)]
        static extern bool WinHttpSendRequest(IntPtr request, string headers, int length,
            IntPtr body, int bodySize, int total, IntPtr context);
        [DllImport("winhttp.dll", SetLastError=true)]
        static extern bool WinHttpReceiveResponse(IntPtr request, IntPtr reserved);
        [DllImport("winhttp.dll", SetLastError=true)]
        static extern bool WinHttpQueryHeaders(IntPtr request, int info, IntPtr name,
            out int value, ref int size, IntPtr index);
        [DllImport("winhttp.dll", SetLastError=true)]
        static extern bool WinHttpReadData(IntPtr request, [Out] byte[] buffer, int size, out int count);
        [DllImport("winhttp.dll")]
        static extern bool WinHttpCloseHandle(IntPtr handle);

        static void Check(bool ok, string stage)
        {
            if (ok) return;
            int code = Marshal.GetLastWin32Error();
            throw new WebException("WinHTTP " + stage + " (" + code + ") " + new Win32Exception(code).Message);
        }

        public static byte[] Fetch(Uri uri, int limit)
        {
            IntPtr session = IntPtr.Zero, connection = IntPtr.Zero, request = IntPtr.Zero;
            try
            {
                session = WinHttpOpen(Product.Name + "/" + Product.Version, NoProxy, null, null, 0);
                Check(session != IntPtr.Zero, "打开会话");
                bool https = uri.Scheme == Uri.UriSchemeHttps;
                if (https)
                {
                    int protocols = Tls12;
                    Check(WinHttpSetOption(session, SecureProtocols, ref protocols, sizeof(int)), "TLS 1.2");
                }
                Check(WinHttpSetTimeouts(session, 15000, 15000, 15000, 15000), "设置超时");
                connection = WinHttpConnect(session, uri.DnsSafeHost, (ushort)uri.Port, 0);
                Check(connection != IntPtr.Zero, "建立连接");
                request = WinHttpOpenRequest(connection, "GET", uri.PathAndQuery, null, null,
                    IntPtr.Zero, https ? SecureRequest : 0);
                Check(request != IntPtr.Zero, "创建请求");
                const string headers = "Accept-Encoding: identity\r\n";
                Check(WinHttpSendRequest(request, headers, headers.Length, IntPtr.Zero, 0, 0, IntPtr.Zero), "发送请求");
                Check(WinHttpReceiveResponse(request, IntPtr.Zero), "接收响应");
                int status, size = sizeof(int);
                Check(WinHttpQueryHeaders(request, NumericStatus, IntPtr.Zero, out status, ref size, IntPtr.Zero), "读取状态");
                if (status < 200 || status >= 300) throw new WebException(uri.Host + " HTTP " + status);

                using (var data = new MemoryStream())
                {
                    byte[] buffer = new byte[16384];
                    while (true)
                    {
                        int count;
                        Check(WinHttpReadData(request, buffer, buffer.Length, out count), "读取正文");
                        if (count == 0) return data.ToArray();
                        if (data.Length + count > limit) throw new WebException("返回数据过大");
                        data.Write(buffer, 0, count);
                    }
                }
            }
            catch (WebException e)
            {
                throw new WebException(uri.GetLeftPart(UriPartial.Authority) + " · " + e.Message, e);
            }
            finally
            {
                if (request != IntPtr.Zero) WinHttpCloseHandle(request);
                if (connection != IntPtr.Zero) WinHttpCloseHandle(connection);
                if (session != IntPtr.Zero) WinHttpCloseHandle(session);
            }
        }
    }
}
