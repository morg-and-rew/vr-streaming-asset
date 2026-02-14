# VR Streaming Asset

Unity project: WHEP video stream + cAGATe slot control (Start button, touch).

- **WebRtcHttpAutoReceiver** — WHEP H.264 playback to RawImage
- **CagateSlotController** — WebSocket to play endpoint (setbutton, settouch)
- **CagateTouchPad** — touch over video area, sends settouch 0–10000 (or 0x7FFF)
