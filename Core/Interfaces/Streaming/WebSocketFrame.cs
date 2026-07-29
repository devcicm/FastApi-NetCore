using System;

namespace FastApi_NetCore.Core.Interfaces.Streaming
{
    public readonly struct WebSocketFrame
    {
        public bool IsFinal { get; }
        public WebSocketOpCode OpCode { get; }
        public bool IsMasked { get; }
        public long PayloadLength { get; }
        public byte[]? MaskingKey { get; }
        public byte[] Payload { get; }
        
        public bool IsControlFrame => OpCode >= WebSocketOpCode.Close;
        public bool IsDataFrame => OpCode == WebSocketOpCode.Text || OpCode == WebSocketOpCode.Binary;
        public bool IsContinuation => OpCode == WebSocketOpCode.Continuation;

        public WebSocketFrame(
            bool isFinal,
            WebSocketOpCode opCode,
            bool isMasked,
            long payloadLength,
            byte[]? maskingKey,
            byte[] payload)
        {
            IsFinal = isFinal;
            OpCode = opCode;
            IsMasked = isMasked;
            PayloadLength = payloadLength;
            MaskingKey = maskingKey;
            Payload = payload;
        }

        public string GetTextPayload()
        {
            if (Payload == null || Payload.Length == 0)
                return string.Empty;
            return System.Text.Encoding.UTF8.GetString(Payload);
        }

        public static WebSocketFrame CreateTextFrame(string text, bool isMasked = false, byte[]? maskingKey = null)
        {
            var payload = System.Text.Encoding.UTF8.GetBytes(text);
            return new WebSocketFrame(true, WebSocketOpCode.Text, isMasked, payload.Length, maskingKey, payload);
        }

        public static WebSocketFrame CreateBinaryFrame(byte[] data, bool isMasked = false, byte[]? maskingKey = null)
        {
            return new WebSocketFrame(true, WebSocketOpCode.Binary, isMasked, data.Length, maskingKey, data);
        }

        public static WebSocketFrame CreateCloseFrame(int closeCode, string reason = "")
        {
            var reasonBytes = System.Text.Encoding.UTF8.GetBytes(reason);
            var payload = new byte[2 + reasonBytes.Length];
            payload[0] = (byte)((closeCode >> 8) & 0xFF);
            payload[1] = (byte)(closeCode & 0xFF);
            Array.Copy(reasonBytes, 0, payload, 2, reasonBytes.Length);
            return new WebSocketFrame(true, WebSocketOpCode.Close, false, payload.Length, null, payload);
        }

        public static WebSocketFrame CreatePingFrame(byte[]? data = null)
        {
            return new WebSocketFrame(true, WebSocketOpCode.Ping, false, data?.Length ?? 0, null, data ?? Array.Empty<byte>());
        }

        public static WebSocketFrame CreatePongFrame(byte[]? data = null)
        {
            return new WebSocketFrame(true, WebSocketOpCode.Pong, false, data?.Length ?? 0, null, data ?? Array.Empty<byte>());
        }
    }
}