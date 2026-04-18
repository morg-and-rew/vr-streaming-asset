using System;
using System.Net.WebSockets;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.UI;

[Serializable]
public struct SlotButtonBinding
{
    public Button button;
    public int key;
}

public sealed class CagateSlotController : MonoBehaviour
{
    private const string SlotURL = "ws://ghost-wheel.ru:50141/j-rpc/play";

    [SerializeField] private Button startButton;
    [SerializeField] private SlotButtonBinding[] slotButtons;

    private UnityAction[] _slotActions;
    private ClientWebSocket _webSocket;
    private CancellationTokenSource _cts;
    private int _nextId;

    public bool IsConnected => _webSocket != null && _webSocket.State == WebSocketState.Open;

    private void OnEnable()
    {
        _cts = new CancellationTokenSource();
        _ = ConnectAsync();
    }

    private void OnDisable()
    {
        try { _cts?.Cancel(); } catch { }
        try { _webSocket?.CloseAsync(WebSocketCloseStatus.NormalClosure, "", CancellationToken.None).GetAwaiter().GetResult(); } catch { }
        try { _webSocket?.Dispose(); } catch { }
        _webSocket = null;
        _cts = null;
    }

    private void Start()
    {
        if (startButton == null)
        {
            Button btn = FindObjectOfType<Button>();
            if (btn != null) startButton = btn;
        }
        if (startButton != null)
            startButton.onClick.AddListener(OnStartClick);

        if (slotButtons != null && slotButtons.Length > 0)
        {
            _slotActions = new UnityAction[slotButtons.Length];
            for (int i = 0; i < slotButtons.Length; i++)
            {
                Button b = slotButtons[i].button;
                int key = slotButtons[i].key;
                if (b != null)
                {
                    _slotActions[i] = () => SendButtonPress(key);
                    b.onClick.AddListener(_slotActions[i]);
                }
            }
        }

        RefreshButton();
    }

    private void OnDestroy()
    {
        if (startButton != null)
            startButton.onClick.RemoveListener(OnStartClick);

        if (slotButtons != null && _slotActions != null)
        {
            for (int i = 0; i < slotButtons.Length && i < _slotActions.Length; i++)
            {
                if (slotButtons[i].button != null && _slotActions[i] != null)
                    slotButtons[i].button.onClick.RemoveListener(_slotActions[i]);
            }
        }
    }

    private void RefreshButton()
    {
        if (startButton != null)
            startButton.interactable = IsConnected;
        if (slotButtons != null)
        {
            for (int i = 0; i < slotButtons.Length; i++)
            {
                if (slotButtons[i].button != null)
                    slotButtons[i].button.interactable = IsConnected;
            }
        }
    }

    public void OnStartClick()
    {
        if (startButton == null || !IsConnected) return;
        _ = SendSetButtonClickAsync();
    }

    public async Task SendSetButtonClickAsync()
    {
        if (!IsConnected) return;
        SendSetButton(0, 1);
        await Task.Delay(TimeSpan.FromSeconds(0.25), _cts?.Token ?? default).ConfigureAwait(false);
        SendSetButton(0, 0);
    }

    public void SendButtonPress(int key)
    {
        if (!IsConnected) return;
        _ = SendButtonPressAsync(key);
    }

    public async Task SendButtonPressAsync(int key)
    {
        if (!IsConnected) return;
        SendSetButton(key, 1);
        await Task.Delay(TimeSpan.FromSeconds(0.25), _cts?.Token ?? default).ConfigureAwait(false);
        SendSetButton(key, 0);
    }

    private void SendSetButton(int key, int state)
    {
        if (_webSocket == null || _webSocket.State != WebSocketState.Open) return;
        int id = Interlocked.Increment(ref _nextId);
        string message = $"{{\"method\":\"setbutton\",\"params\":{{\"key\":{key},\"state\":{state}}},\"id\":{id}}}";
        byte[] bytes = Encoding.UTF8.GetBytes(message);
        try
        {
            _ = _webSocket.SendAsync(new ArraySegment<byte>(bytes), WebSocketMessageType.Text, true, _cts?.Token ?? default);
        }
        catch (Exception e)
        {
            Debug.LogWarning(e.Message);
        }
    }

    public void SendSetTouch(int x, int y, int state)
    {
        if (_webSocket == null || _webSocket.State != WebSocketState.Open) return;
        int id = Interlocked.Increment(ref _nextId);
        string message = $"{{\"method\":\"settouch\",\"params\":{{\"x\":{x},\"y\":{y},\"state\":{state}}},\"id\":{id}}}";
        byte[] bytes = Encoding.UTF8.GetBytes(message);
        try
        {
            _ = _webSocket.SendAsync(new ArraySegment<byte>(bytes), WebSocketMessageType.Text, true, _cts?.Token ?? default);
        }
        catch (Exception e)
        {
            Debug.LogWarning(e.Message);
        }
    }

    private async Task ConnectAsync()
    {
        _webSocket = new ClientWebSocket();
        try
        {
            await _webSocket.ConnectAsync(new Uri(SlotURL), _cts.Token).ConfigureAwait(false);
            _ = ReceiveLoopAsync(_cts.Token);
        }
        catch (Exception)
        {
            try { _webSocket?.Dispose(); } catch { }
            _webSocket = null;
        }
    }

    private async Task ReceiveLoopAsync(CancellationToken ct)
    {
        byte[] buffer = new byte[4096];
        StringBuilder sb = new StringBuilder(4096);

        while (!ct.IsCancellationRequested && _webSocket != null && _webSocket.State == WebSocketState.Open)
        {
            try
            {
                sb.Clear();
                WebSocketReceiveResult result;
                do
                {
                    result = await _webSocket.ReceiveAsync(new ArraySegment<byte>(buffer), ct).ConfigureAwait(false);
                    if (result.MessageType == WebSocketMessageType.Close)
                    {
                        await _webSocket.CloseAsync(WebSocketCloseStatus.NormalClosure, "", CancellationToken.None).ConfigureAwait(false);
                        return;
                    }
                    sb.Append(Encoding.UTF8.GetString(buffer, 0, result.Count));
                } while (!result.EndOfMessage);
            }
            catch (OperationCanceledException) { return; }
            catch (Exception)
            {
                try { _webSocket?.Dispose(); } catch { }
                _webSocket = null;
                return;
            }
        }
    }

    private void Update()
    {
        RefreshButton();
    }
}
