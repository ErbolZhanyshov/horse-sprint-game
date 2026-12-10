using System;
using System.Collections.Concurrent;
using System.IO;
using System.Net.Sockets;
using System.Text;
using System.Threading;
using UnityEngine;

/// <summary>
/// Real Desktop Standalone IPC Transport for macOS and Windows.
///
/// Connects back to Flutter Desktop's local loopback TCP server (127.0.0.1:<port>)
/// passed via command-line arguments:
///   --flutter-ipc-port <port> --flutter-ipc-token <token>
///
/// Uses newline-delimited UTF-8 JSON (NDJSON) with the exact same Phase 23
/// FlutterBridgeRequestEnvelope / FlutterBridgeOutgoingEnvelope protocol as Android/iOS UaaL.
/// Incoming lines are queued thread-safely and dispatched on Unity's main thread via PumpIncomingOnMainThread().
/// </summary>
public sealed class DesktopIpcFlutterBridgeTransport : IFlutterBridgeTransport, IDisposable
{
    public const string ArgPort = "--flutter-ipc-port";
    public const string ArgToken = "--flutter-ipc-token";

    private readonly int _port;
    private readonly string _token;
    private readonly ConcurrentQueue<string> _incomingQueue = new ConcurrentQueue<string>();
    private readonly ConcurrentQueue<string> _outgoingQueue = new ConcurrentQueue<string>();
    private readonly object _writeLock = new object();

    private TcpClient _tcpClient;
    private StreamWriter _writer;
    private Thread _workerThread;
    private volatile bool _running;
    private volatile bool _disposed;
    private volatile bool _connected;

    public bool IsConnected => !_disposed && (_connected || _running);
    public bool IsSocketConnected => _connected && !_disposed;
    public int Port => _port;

    public event Action<string> OnIncomingMessageJson;

    public DesktopIpcFlutterBridgeTransport(int port, string token)
    {
        _port = port;
        _token = token ?? string.Empty;
    }

    /// <summary>
    /// Parses --flutter-ipc-port and --flutter-ipc-token from process command-line arguments.
    /// Returns null if Unity was launched directly by a user rather than by Flutter Desktop.
    /// </summary>
    public static DesktopIpcFlutterBridgeTransport TryCreateFromCommandLineArgs(string[] overrideArgs = null)
    {
        string[] args = overrideArgs ?? Environment.GetCommandLineArgs();
        if (args == null || args.Length == 0) return null;

        int port = 0;
        string token = string.Empty;

        for (int i = 0; i < args.Length; i++)
        {
            string arg = args[i];
            if (string.Equals(arg, ArgPort, StringComparison.OrdinalIgnoreCase) && i + 1 < args.Length)
            {
                int.TryParse(args[i + 1], out port);
                i++;
            }
            else if (arg != null && arg.StartsWith(ArgPort + "=", StringComparison.OrdinalIgnoreCase))
            {
                int.TryParse(arg.Substring(ArgPort.Length + 1), out port);
            }
            else if (string.Equals(arg, ArgToken, StringComparison.OrdinalIgnoreCase) && i + 1 < args.Length)
            {
                token = args[i + 1] ?? string.Empty;
                i++;
            }
            else if (arg != null && arg.StartsWith(ArgToken + "=", StringComparison.OrdinalIgnoreCase))
            {
                token = arg.Substring(ArgToken.Length + 1);
            }
        }

        if (port <= 0 || port > 65535 || string.IsNullOrWhiteSpace(token))
            return null;

        return new DesktopIpcFlutterBridgeTransport(port, token.Trim());
    }

    public void Start()
    {
        if (_running || _disposed) return;
        _running = true;
        _workerThread = new Thread(RunConnectionLoop)
        {
            Name = "FlutterDesktopIpcTransport",
            IsBackground = true
        };
        _workerThread.Start();
    }

    private void RunConnectionLoop()
    {
        try
        {
            var client = new TcpClient();
            client.NoDelay = true;
            client.Connect("127.0.0.1", _port);

            if (_disposed)
            {
                client.Close();
                return;
            }

            _tcpClient = client;
            var stream = client.GetStream();
            var utf8NoBom = new UTF8Encoding(encoderShouldEmitUTF8Identifier: false);
            var reader = new StreamReader(stream, utf8NoBom);
            var writer = new StreamWriter(stream, utf8NoBom) { AutoFlush = true };

            lock (_writeLock)
            {
                _writer = writer;
                string escapedToken = EscapeJsonString(_token);
                writer.WriteLine($"{{\"type\":\"hello\",\"token\":\"{escapedToken}\"}}");
                _connected = true;
                FlushOutgoingLocked();
            }

            Debug.Log($"[DesktopIpcFlutterBridge] Connected to Flutter Desktop IPC on 127.0.0.1:{_port}.");

            while (_running && !_disposed)
            {
                string line = reader.ReadLine();
                if (line == null)
                    break;
                string trimmed = line.Trim();
                if (!string.IsNullOrEmpty(trimmed))
                {
                    _incomingQueue.Enqueue(trimmed);
                }
            }
        }
        catch (Exception ex)
        {
            if (!_disposed)
            {
                Debug.LogWarning($"[DesktopIpcFlutterBridge] IPC connection ended: {ex.Message}");
            }
        }
        finally
        {
            _connected = false;
            _running = false;
            lock (_writeLock)
            {
                _writer = null;
            }
        }
    }

    public void SendToFlutter(string messageJson)
    {
        if (_disposed || string.IsNullOrWhiteSpace(messageJson))
            return;

        string singleLine = messageJson.Replace("\r", "").Replace("\n", " ");
        lock (_writeLock)
        {
            if (_connected && _writer != null)
            {
                try
                {
                    _writer.WriteLine(singleLine);
                    return;
                }
                catch (Exception ex)
                {
                    Debug.LogWarning($"[DesktopIpcFlutterBridge] SendToFlutter failed: {ex.Message}");
                }
            }

            _outgoingQueue.Enqueue(singleLine);
        }
    }

    private void FlushOutgoingLocked()
    {
        if (!_connected || _writer == null) return;
        while (_outgoingQueue.TryDequeue(out string queued))
        {
            try
            {
                _writer.WriteLine(queued);
            }
            catch
            {
                break;
            }
        }
    }

    /// <summary>
    /// Must be called from Unity's main thread (e.g. FlutterUnityNativeHost.Update).
    /// </summary>
    public void PumpIncomingOnMainThread()
    {
        if (_disposed) return;
        while (_incomingQueue.TryDequeue(out string json))
        {
            OnIncomingMessageJson?.Invoke(json);
        }
    }

    public void NotifyNativeHostClose(string reason)
    {
        Debug.Log($"[DesktopIpcFlutterBridge] Closing standalone Unity session (reason={reason}).");
        Dispose();
#if !UNITY_EDITOR
        Application.Quit();
#endif
    }

    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;
        _running = false;
        _connected = false;

        lock (_writeLock)
        {
            try { _writer?.Flush(); } catch { }
            try { _writer?.Dispose(); } catch { }
            _writer = null;
        }

        try { _tcpClient?.Close(); } catch { }
        _tcpClient = null;
    }

    private static string EscapeJsonString(string raw)
    {
        if (string.IsNullOrEmpty(raw)) return string.Empty;
        return raw.Replace("\\", "\\\\").Replace("\"", "\\\"");
    }
}
