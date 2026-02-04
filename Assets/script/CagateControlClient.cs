using System;
using System.Collections.Concurrent;
using System.Net.WebSockets;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using UnityEngine;

public sealed class CagateControlClient : MonoBehaviour
{
    [Header("Connection")]
    [SerializeField] private string wsUrl = "ws://ghost-wheel.ru:50141/j-rpc/play";
    [SerializeField, Min(0.1f)] private float connectTimeoutSec = 5f;
    [SerializeField, Min(0.1f)] private float reconnectDelaySec = 0.5f;

    [Header("Debug")]
    [SerializeField] private bool logTraffic = true;
    [SerializeField] private bool logConnectErrors = true;

    private readonly ConcurrentQueue<string> _outbox = new();
    private readonly SemaphoreSlim _outboxSignal = new(0);

    private ClientWebSocket _ws;
    private CancellationTokenSource _cts;
    private Task _runTask;
    private long _id;

    public bool IsConnected => _ws is { State: WebSocketState.Open };

    private void Awake()
    {
        _cts = new CancellationTokenSource();
        _runTask = Task.Run(() => RunAsync(_cts.Token));
    }

    public void EnqueueSetButton(int key, int state) =>
        Enqueue(BuildSetButtonJson(NextId(), key, state));

    public void EnqueueSetTouch(int x, int y, int state) =>
        Enqueue(BuildSetTouchJson(NextId(), x, y, state));

    private void Enqueue(string json)
    {
        if (_cts == null || _cts.IsCancellationRequested) return;
        _outbox.Enqueue(json);
        _outboxSignal.Release();
    }

    private async Task RunAsync(CancellationToken ct)
    {
        while (!ct.IsCancellationRequested)
        {
            try
            {
                await EnsureConnectedAsync(ct).ConfigureAwait(false);

                var send = SendLoopAsync(ct);
                var recv = RecvLoopAsync(ct);

                await Task.WhenAny(send, recv).ConfigureAwait(false);
            }
            catch (OperationCanceledException) { }
            catch (Exception e)
            {
                if (logConnectErrors)
                    Debug.LogError($"WS error: {e.GetType().Name}: {e.Message}");
            }

            DisposeSocket();

            try
            {
                await Task.Delay(TimeSpan.FromSeconds(reconnectDelaySec), ct).ConfigureAwait(false);
            }
            catch { }
        }
    }

    private async Task EnsureConnectedAsync(CancellationToken ct)
    {
        if (IsConnected) return;

        DisposeSocket();
        _ws = new ClientWebSocket();

        using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(connectTimeoutSec));
        using var linked = CancellationTokenSource.CreateLinkedTokenSource(ct, timeout.Token);

        try
        {
            await _ws.ConnectAsync(new Uri(wsUrl), linked.Token).ConfigureAwait(false);
        }
        catch
        {
            DisposeSocket();
            throw;
        }
    }

    private async Task SendLoopAsync(CancellationToken ct)
    {
        while (!ct.IsCancellationRequested)
        {
            await _outboxSignal.WaitAsync(ct).ConfigureAwait(false);

            while (_outbox.TryDequeue(out var json))
            {
                var bytes = Encoding.UTF8.GetBytes(json);

                try
                {
                    await _ws.SendAsync(new ArraySegment<byte>(bytes), WebSocketMessageType.Text, true, ct)
                             .ConfigureAwait(false);
                }
                catch
                {
                    throw;
                }

                if (logTraffic) Debug.Log($"=> {json}");
            }
        }
    }

    private async Task RecvLoopAsync(CancellationToken ct)
    {
        var buf = new byte[16 * 1024];
        var sb = new StringBuilder(16 * 1024);

        while (!ct.IsCancellationRequested)
        {
            sb.Clear();

            WebSocketReceiveResult res;
            do
            {
                res = await _ws.ReceiveAsync(new ArraySegment<byte>(buf), ct).ConfigureAwait(false);

                if (res.MessageType == WebSocketMessageType.Text && res.Count > 0)
                    sb.Append(Encoding.UTF8.GetString(buf, 0, res.Count));
            }
            while (!res.EndOfMessage);

            if (logTraffic && sb.Length > 0)
                Debug.Log("<= " + sb.ToString());
        }
    }

    private long NextId() => Interlocked.Increment(ref _id);

    private static string BuildSetButtonJson(long id, int key, int state) =>
        $"{{\"jsonrpc\":\"2.0\",\"id\":{id},\"method\":\"setbutton\",\"params\":{{\"key\":{key},\"state\":{state}}}}}";

    private static string BuildSetTouchJson(long id, int x, int y, int state) =>
        $"{{\"jsonrpc\":\"2.0\",\"id\":{id},\"method\":\"settouch\",\"params\":{{\"x\":{x},\"y\":{y},\"state\":{state}}}}}";

    private void DisposeSocket()
    {
        try { _ws?.Abort(); } catch { }
        try { _ws?.Dispose(); } catch { }
        _ws = null;
    }

    private void OnDestroy()
    {
        try { _cts?.Cancel(); } catch { }
        DisposeSocket();
        try { _cts?.Dispose(); } catch { }
        _cts = null;
    }
}
