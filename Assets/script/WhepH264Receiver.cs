using System;
using System.Collections;
using System.Linq;
using System.Reflection;
using System.Text;
using Unity.WebRTC;
using UnityEngine;
using UnityEngine.Networking;
using UnityEngine.UI;

public sealed class WebRtcHttpAutoReceiver : MonoBehaviour
{
    [Header("Output")]
    [SerializeField] private RawImage rawImage;

    [Header("WebRTC (WHEP)")]
    [SerializeField] private string webrtcWhepUrl = "http://ghost-wheel.ru:50157/wrtc-main/whep";
    [SerializeField] private string bearerToken = "";

    [Header("Behavior")]
    [SerializeField] private bool preferH264 = true;
    [SerializeField, Min(1f)] private float httpTimeoutSec = 6f;

    private RTCPeerConnection _pc;
    private MediaStream _stream;

    private bool _started;
    private Coroutine _updateCoroutine;
    private Coroutine _runCoroutine;

    private void Start()
    {
        if (_started) return;
        _started = true;

        if (rawImage == null)
        {
            Debug.LogError($"{nameof(WebRtcHttpAutoReceiver)}: RawImage is not assigned.");
            return;
        }

        if (string.IsNullOrWhiteSpace(webrtcWhepUrl))
        {
            Debug.LogError($"{nameof(WebRtcHttpAutoReceiver)}: WHEP url is empty.");
            return;
        }

        _updateCoroutine = StartCoroutine(WebRTC.Update());
        _runCoroutine = StartCoroutine(Run());
    }

    private void OnDestroy()
    {
        if (_updateCoroutine != null) StopCoroutine(_updateCoroutine);
        if (_runCoroutine != null) StopCoroutine(_runCoroutine);

        Cleanup();
    }

    private IEnumerator Run()
    {
        CreatePeer();

        var offerOp = _pc.CreateOffer();
        yield return offerOp;
        if (offerOp.IsError)
        {
            Debug.LogError($"CreateOffer error: {offerOp.Error.message}");
            yield break;
        }

        var offer = offerOp.Desc;

        // АНАЛИЗИРУЕМ SDP ПРЕДЛОЖЕНИЕ
        Debug.Log("=== SDP Offer Analysis ===");
        Debug.Log($"Full SDP:\n{offer.sdp}");

        // Ищем секцию медиа и кодеки
        var lines = offer.sdp.Split('\n');
        bool inMediaSection = false;
        foreach (var line in lines)
        {
            if (line.StartsWith("m="))
            {
                inMediaSection = line.Contains("video");
                if (inMediaSection)
                    Debug.Log($"Video media line: {line}");
            }
            else if (inMediaSection && line.StartsWith("a=rtpmap:"))
            {
                Debug.Log($"Codec mapping: {line}");
            }
            else if (inMediaSection && line.StartsWith("a=fmtp:"))
            {
                Debug.Log($"Codec parameters: {line}");
            }
        }

        var setLocalOp = _pc.SetLocalDescription(ref offer);
        yield return setLocalOp;
        if (setLocalOp.IsError)
        {
            Debug.LogError($"SetLocalDescription error: {setLocalOp.Error.message}");
            yield break;
        }

        string answerSdp = null;
        string failReason = null;

        yield return PostOffer(
            webrtcWhepUrl.TrimEnd('/'),
            offer.sdp,
            sdp => answerSdp = sdp,
            reason => failReason = reason
        );

        if (string.IsNullOrWhiteSpace(answerSdp))
        {
            Debug.LogError($"WHEP POST failed: {failReason ?? "unknown"}");
            yield break;
        }

        yield return ApplyAnswer(answerSdp);
    }

    private void CreatePeer()
    {
        var config = new RTCConfiguration { iceServers = Array.Empty<RTCIceServer>() };

        _pc = new RTCPeerConnection(ref config);
        _stream = new MediaStream();

        _pc.OnTrack = e => _stream.AddTrack(e.Track);

        _stream.OnAddTrack = e =>
        {
            if (e.Track is VideoStreamTrack vt)
                vt.OnVideoReceived += tex => rawImage.texture = tex;
        };

        var init = new RTCRtpTransceiverInit { direction = RTCRtpTransceiverDirection.RecvOnly };
        var transceiver = _pc.AddTransceiver(TrackKind.Video, init);

        if (preferH264)
            PreferH264(transceiver);
    }

    private static void PreferH264(RTCRtpTransceiver transceiver)
    {
        var caps = RTCRtpReceiver.GetCapabilities(TrackKind.Video);

        var h264 = caps.codecs
            .Where(c => !string.IsNullOrEmpty(c.mimeType) &&
                        c.mimeType.IndexOf("video/h264", StringComparison.OrdinalIgnoreCase) >= 0)
            .ToArray();

        if (h264.Length == 0) return;

        var rest = caps.codecs
            .Where(c => string.IsNullOrEmpty(c.mimeType) ||
                        c.mimeType.IndexOf("video/h264", StringComparison.OrdinalIgnoreCase) < 0)
            .ToArray();

        var ordered = h264.Concat(rest).ToArray();

        var m = transceiver.GetType().GetMethod(
            "SetCodecPreferences",
            BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);

        if (m == null) return;

        try { m.Invoke(transceiver, new object[] { ordered }); }
        catch { }
    }

    private IEnumerator PostOffer(string url, string offerSdp, Action<string> onSuccess, Action<string> onFail)
    {
        Debug.Log($"PostOffer called with URL: {url}");
        Debug.Log($"Offer SDP length: {offerSdp?.Length ?? 0} chars");

        using var req = new UnityWebRequest(url, "POST");

        req.timeout = Mathf.CeilToInt(httpTimeoutSec);

        var bodyRaw = Encoding.UTF8.GetBytes(offerSdp);
        req.uploadHandler = new UploadHandlerRaw(bodyRaw);
        req.downloadHandler = new DownloadHandlerBuffer();

        req.SetRequestHeader("Content-Type", "application/sdp");
        req.SetRequestHeader("Accept", "application/sdp");

        if (!string.IsNullOrWhiteSpace(bearerToken))
            req.SetRequestHeader("Authorization", "Bearer " + bearerToken);

        // Логируем все заголовки
        Debug.Log($"Request Headers:");
        Debug.Log($"- Content-Type: application/sdp");
        Debug.Log($"- Accept: application/sdp");
        Debug.Log($"- Authorization: {(string.IsNullOrWhiteSpace(bearerToken) ? "none" : "Bearer ***")}");

        yield return req.SendWebRequest();

        // Подробный вывод результата
        Debug.Log($"Request result: {req.result}");
        Debug.Log($"Response code: {req.responseCode}");
        Debug.Log($"Error: {req.error}");

        if (req.downloadHandler != null && !string.IsNullOrEmpty(req.downloadHandler.text))
        {
            Debug.Log($"Response body (first 500 chars): {req.downloadHandler.text.Substring(0, Math.Min(500, req.downloadHandler.text.Length))}");
        }

        if (req.result != UnityWebRequest.Result.Success)
        {
            string detailedError = $"HTTP {req.responseCode}: {req.error}";
            if (req.downloadHandler != null && !string.IsNullOrEmpty(req.downloadHandler.text))
            {
                detailedError += $"\nServer response: {req.downloadHandler.text}";
            }
            onFail?.Invoke(detailedError);
            yield break;
        }

        var text = req.downloadHandler?.text ?? "";
        if (string.IsNullOrWhiteSpace(text))
        {
            onFail?.Invoke("empty response body");
            yield break;
        }

        if (!text.Contains("v=0"))
        {
            onFail?.Invoke($"response is not SDP (first 80 chars): {text.Substring(0, Math.Min(80, text.Length))}");
            yield break;
        }

        onSuccess?.Invoke(text);
    }

    private IEnumerator ApplyAnswer(string answerSdp)
    {
        var answer = new RTCSessionDescription { type = RTCSdpType.Answer, sdp = answerSdp };
        var op = _pc.SetRemoteDescription(ref answer);
        yield return op;

        if (op.IsError)
            Debug.LogError($"SetRemoteDescription error: {op.Error.message}");
    }

    private void Cleanup()
    {
        try
        {
            if (_stream != null)
            {
                foreach (var t in _stream.GetTracks())
                    t.Dispose();
                _stream.Dispose();
                _stream = null;
            }
        }
        catch { }

        try
        {
            if (_pc != null)
            {
                _pc.Close();
                _pc.Dispose();
                _pc = null;
            }
        }
        catch { }
    }
}
