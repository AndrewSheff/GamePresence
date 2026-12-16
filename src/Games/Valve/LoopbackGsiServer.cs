using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Net;
using System.Net.Sockets;
using System.Text;
using System.Threading.Tasks;

namespace GamePresence
{
    // Valve posts Content-Length framed JSON. A managed loopback socket works
    // under a standard Windows account without an HTTP.sys URL reservation.
    internal sealed class LoopbackGsiServer
    {
        private const int MaxBody = 65536;
        private static readonly object registration = new object();
        private static LoopbackGsiServer shared;
        private readonly TcpListener listener;
        private readonly Dictionary<string, Func<string, int>> routes = new Dictionary<string, Func<string, int>>();
        private readonly object gate = new object();
        private TcpClient active;
        private volatile bool stopping;
        private readonly Task worker;
        internal volatile bool Failed;
        internal int Port { get { return ((IPEndPoint)listener.LocalEndpoint).Port; } }

        // Each enabled game owns a route. The last game releases the shared port.
        internal static LoopbackGsiServer Register(int preferredPort, string route, Func<string, int> receive)
        {
            lock (registration)
            {
                if (shared == null) shared = new LoopbackGsiServer(preferredPort);
                lock (shared.gate)
                {
                    if (shared.routes.ContainsKey(route)) throw new IOException(Strings.Get("AlreadyConnected"));
                    shared.routes.Add(route, receive);
                }
                return shared;
            }
        }

        private LoopbackGsiServer(int preferredPort)
        {
            try { listener = Bind(preferredPort); }
            catch (SocketException ex)
            {
                if (preferredPort == 0 || (ex.SocketErrorCode != SocketError.AddressAlreadyInUse &&
                    ex.SocketErrorCode != SocketError.AccessDenied)) throw;
                listener = Bind(0);
            }
            try { worker = Task.Run((Action)Listen); }
            catch { listener.Stop(); throw; }
        }

        private static TcpListener Bind(int port)
        {
            var server = new TcpListener(IPAddress.Loopback, port);
            try { server.ExclusiveAddressUse = true; server.Start(8); return server; }
            catch { server.Stop(); throw; }
        }

        private void Listen()
        {
            try
            {
                while (!stopping)
                {
                    using (var client = listener.AcceptTcpClient())
                    {
                        lock (gate)
                        {
                            if (stopping) return;
                            active = client;
                        }
                        try
                        {
                            client.ReceiveTimeout = 2500;
                            client.SendTimeout = 1500;
                            using (var stream = client.GetStream())
                            using (var input = new BufferedStream(stream, 4096))
                            {
                                int code = ReadPost(input, stream);
                                string result;
                                switch (code)
                                {
                                    case 200: result = "200 OK"; break;
                                    case 403: result = "403 Forbidden"; break;
                                    case 404: result = "404 Not Found"; break;
                                    case 413: result = "413 Payload Too Large"; break;
                                    default: result = "400 Bad Request"; break;
                                }
                                WriteAscii(stream, "HTTP/1.1 " + result + "\r\nContent-Length: 0\r\nConnection: close\r\n\r\n");
                            }
                        }
                        catch (IOException) { /* Incomplete or timed-out POST. */ }
                        catch (SocketException) { }
                        catch (InvalidOperationException) { /* Client disconnected before GetStream. */ }
                        finally { lock (gate) active = null; }
                    }
                }
            }
            catch (SocketException) { /* Listener closed or failed. */ }
            catch (InvalidOperationException) { /* Stop raced with AcceptTcpClient. */ }
            finally { Failed = !stopping; }
        }

        private static void WriteAscii(Stream stream, string text)
        {
            byte[] bytes = Encoding.ASCII.GetBytes(text);
            stream.Write(bytes, 0, bytes.Length);
        }

        private int ReadPost(BufferedStream input, Stream output)
        {
            var header = new byte[8192];
            int count = 0;
            while (true)
            {
                if (count == header.Length) return 400;
                int b = input.ReadByte();
                if (b < 0) return 400;
                header[count++] = (byte)b;
                if (count >= 4 && b == 10 && header[count - 2] == 13 &&
                    header[count - 3] == 10 && header[count - 4] == 13) break;
            }
            var lines = Encoding.ASCII.GetString(header, 0, count).Split(new[] { "\r\n" }, StringSplitOptions.RemoveEmptyEntries);
            if (lines.Length == 0) return 400;
            string[] request = lines[0].Split(' ');
            if (request.Length != 3 || request[0] != "POST" || (request[2] != "HTTP/1.1" && request[2] != "HTTP/1.0")) return 404;
            Func<string, int> receive;
            lock (gate)
            {
                if (!routes.TryGetValue(request[1], out receive)) return 404;
            }
            int length = -1;
            bool expectContinue = false;
            for (int i = 1; i < lines.Length; i++)
            {
                int colon = lines[i].IndexOf(':');
                if (colon <= 0) return 400;
                string key = lines[i].Substring(0, colon);
                string value = lines[i].Substring(colon + 1).Trim();
                if (key.Equals("Content-Length", StringComparison.OrdinalIgnoreCase))
                {
                    if (length != -1 || !int.TryParse(value, NumberStyles.None, CultureInfo.InvariantCulture, out length)) return 400;
                }
                else if (key.Equals("Transfer-Encoding", StringComparison.OrdinalIgnoreCase)) return 400;
                else if (key.Equals("Expect", StringComparison.OrdinalIgnoreCase))
                    expectContinue = value.Equals("100-continue", StringComparison.OrdinalIgnoreCase);
            }
            if (length < 1) return 400;
            if (length > MaxBody) return 413;
            if (expectContinue) WriteAscii(output, "HTTP/1.1 100 Continue\r\n\r\n");
            var body = new byte[length];
            for (int offset = 0; offset < length; )
            {
                int read = input.Read(body, offset, length - offset);
                if (read == 0) return 400;
                offset += read;
            }
            return receive(Encoding.UTF8.GetString(body));
        }

        internal void Unregister(string route)
        {
            lock (registration)
            {
                lock (gate)
                {
                    if (!routes.Remove(route) || routes.Count != 0) return;
                    shared = null;
                    stopping = true;
                    listener.Stop();
                    if (active != null) active.Close();
                }
                worker.GetAwaiter().GetResult();
            }
        }
    }
}
