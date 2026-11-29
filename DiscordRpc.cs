using System;
using System.Diagnostics;
using System.Globalization;
using System.IO.Pipes;
using System.Text;
using System.Threading;

namespace CrosshairDot;

/// <summary>
/// Minimal Discord Rich Presence client over the local Discord IPC pipe.
/// No third-party library is needed: handshake (opcode 0) + SET_ACTIVITY (opcode 1).
/// </summary>
public sealed class DiscordRpc : IDisposable
{
    public const string PlaceholderId = "000000000000000000";

    private readonly object gate = new();
    private Thread? thread;
    private NamedPipeClientStream? pipe;
    private volatile bool stop;
    private string appId;
    private bool enabled;
    private string details = "Dertihair";
    private string state = "";

    public DiscordRpc(string appId, bool enabled)
    {
        this.appId = appId ?? PlaceholderId;
        this.enabled = enabled;
    }

    public void Start()
    {
        if (thread != null) return;
        thread = new Thread(Run) { IsBackground = true, Name = "Dertihair Discord RPC" };
        thread.Start();
    }

    public void SetConfig(string newAppId, bool newEnabled)
    {
        lock (gate)
        {
            appId = string.IsNullOrWhiteSpace(newAppId) ? PlaceholderId : newAppId.Trim();
            enabled = newEnabled;
            pipe?.Dispose();
            pipe = null;
        }
    }

    public void SetPresence(string newDetails, string newState)
    {
        lock (gate)
        {
            details = newDetails;
            state = newState;
        }
        Update();
    }

    private void Update()
    {
        lock (gate)
        {
            if (pipe == null || !pipe.IsConnected || !enabled) return;
            SendLocked(1, BuildActivityLocked());
        }
    }

    private void Run()
    {
        while (!stop)
        {
            bool configured;
            string id;
            lock (gate)
            {
                configured = enabled && appId.Length == 18 && appId != PlaceholderId && appId.AllDigits();
                id = appId;
            }

            if (!configured)
            {
                Thread.Sleep(5000);
                continue;
            }

            try
            {
                NamedPipeClientStream? stream = Connect();
                if (stream == null) { Thread.Sleep(5000); continue; }

                lock (gate)
                {
                    pipe = stream;
                    SendLocked(0, "{\"v\":1,\"client_id\":\"" + Escape(id) + "\"}");
                }
                Thread.Sleep(150);
                Update();

                while (!stop)
                {
                    lock (gate)
                    {
                        if (pipe == null || !pipe.IsConnected || !enabled) break;
                    }
                    Thread.Sleep(250);
                }
            }
            catch { /* Discord is not running or the pipe is busy — retry later. */ }
            finally
            {
                lock (gate)
                {
                    pipe?.Dispose();
                    pipe = null;
                }
            }

            if (!stop) Thread.Sleep(5000);
        }
    }

    private static NamedPipeClientStream? Connect()
    {
        for (int i = 0; i < 10; i++)
        {
            try
            {
                var stream = new NamedPipeClientStream(".", "discord-ipc-" + i, PipeDirection.InOut);
                stream.Connect(400);
                if (stream.IsConnected) return stream;
                stream.Dispose();
            }
            catch { }
        }
        return null;
    }

    private void SendLocked(uint opcode, string json)
    {
        if (pipe == null || !pipe.IsConnected) return;
        byte[] payload = Encoding.UTF8.GetBytes(json);
        byte[] header = new byte[8];
        BitConverter.GetBytes(payload.Length).CopyTo(header, 0);
        BitConverter.GetBytes(opcode).CopyTo(header, 4);
        pipe.Write(header, 0, header.Length);
        pipe.Write(payload, 0, payload.Length);
        pipe.Flush();
    }

    private string BuildActivityLocked()
    {
        string start = DateTimeOffset.UtcNow.ToUnixTimeSeconds().ToString(CultureInfo.InvariantCulture);
        return "{\"pid\":" + Process.GetCurrentProcess().Id.ToString(CultureInfo.InvariantCulture) +
               ",\"activity\":{\"type\":0,\"details\":\"" + Escape(details) +
               "\",\"state\":\"" + Escape(state) +
               "\",\"timestamps\":{\"start\":" + start + "},\"instance\":false}}";
    }

    private static string Escape(string value)
    {
        var sb = new StringBuilder(value.Length);
        foreach (char c in value)
        {
            switch (c)
            {
                case '"': sb.Append("\\\""); break;
                case '\\': sb.Append("\\\\"); break;
                case '\n': sb.Append("\\n"); break;
                case '\r': sb.Append("\\r"); break;
                case '\t': sb.Append("\\t"); break;
                default:
                    if (c < 0x20) sb.Append("\\u").Append(((int)c).ToString("x4", CultureInfo.InvariantCulture));
                    else sb.Append(c);
                    break;
            }
        }
        return sb.ToString();
    }

    public void Dispose()
    {
        stop = true;
        lock (gate)
        {
            pipe?.Dispose();
            pipe = null;
        }
        thread?.Join(300);
    }
}

internal static class RpcIdExtensions
{
    public static bool AllDigits(this string value)
    {
        foreach (char c in value) if (c < '0' || c > '9') return false;
        return true;
    }
}
