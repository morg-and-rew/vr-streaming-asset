using UnityEngine;
using UnityEngine.EventSystems;

public sealed class CagateTouchscreenPad :
    MonoBehaviour,
    IPointerDownHandler,
    IPointerUpHandler,
    IDragHandler,
    ICancelHandler
{
    private const int MaxCoord = 10000;

    [SerializeField] private CagateControlClient client;
    [SerializeField] private RectTransform padRect;

    [Header("Send limits")]
    [SerializeField, Min(0f)] private float minSendInterval = 0.02f;
    [SerializeField, Min(0)] private int minCoordDelta = 8;

    private bool _pressed;
    private int _pointerId = int.MinValue;

    private int _lastX = int.MinValue;
    private int _lastY = int.MinValue;
    private float _lastSendTime = -999f;

    private void Awake()
    {
        if (padRect == null) padRect = transform as RectTransform;
    }

    public void OnPointerDown(PointerEventData eventData)
    {
        if (!IsReady() || _pressed) return;

        _pressed = true;
        _pointerId = eventData.pointerId;

        if (TryGetCoords(eventData, out var x, out var y))
            SendTouch(x, y, 1, force: true);
    }

    public void OnDrag(PointerEventData eventData)
    {
        if (!IsReady() || !_pressed || eventData.pointerId != _pointerId) return;
        if (!TryGetCoords(eventData, out var x, out var y)) return;
        if (ShouldSkipSend(x, y)) return;

        SendTouch(x, y, 1, force: false);
    }

    public void OnPointerUp(PointerEventData eventData)
    {
        if (!IsReady() || !_pressed || eventData.pointerId != _pointerId) return;

        _pressed = false;

        if (TryGetCoords(eventData, out var x, out var y))
            SendTouch(x, y, 0, force: true);
        else
            SendReleaseLast();

        _pointerId = int.MinValue;
    }

    public void OnCancel(BaseEventData eventData)
    {
        if (!_pressed) return;
        _pressed = false;
        SendReleaseLast();
        _pointerId = int.MinValue;
    }

    private void OnDisable()
    {
        if (!_pressed) return;
        _pressed = false;
        SendReleaseLast();
        _pointerId = int.MinValue;
    }

    private bool IsReady() => client != null && padRect != null;

    private bool TryGetCoords(PointerEventData e, out int x, out int y)
    {
        x = 0;
        y = 0;

        if (!RectTransformUtility.ScreenPointToLocalPointInRectangle(
                padRect, e.position, e.pressEventCamera, out var local))
            return false;

        var rect = padRect.rect;

        var nx = Mathf.Clamp01(Mathf.InverseLerp(rect.xMin, rect.xMax, local.x));
        var ny = Mathf.Clamp01(Mathf.InverseLerp(rect.yMin, rect.yMax, local.y));

        x = Mathf.Clamp(Mathf.RoundToInt(nx * MaxCoord), 0, MaxCoord);
        y = Mathf.Clamp(Mathf.RoundToInt(ny * MaxCoord), 0, MaxCoord);

        return true;
    }

    private bool ShouldSkipSend(int x, int y)
    {
        if (minSendInterval > 0f && (Time.unscaledTime - _lastSendTime) < minSendInterval)
            return true;

        if (_lastX == int.MinValue || _lastY == int.MinValue)
            return false;

        return Mathf.Abs(x - _lastX) < minCoordDelta && Mathf.Abs(y - _lastY) < minCoordDelta;
    }

    private void SendTouch(int x, int y, int state, bool force)
    {
        _lastX = x;
        _lastY = y;
        _lastSendTime = Time.unscaledTime;

        client.EnqueueSetTouch(x, y, state);
    }

    private void SendReleaseLast()
    {
        if (_lastX == int.MinValue || _lastY == int.MinValue) return;
        client.EnqueueSetTouch(_lastX, _lastY, 0);
    }
}
