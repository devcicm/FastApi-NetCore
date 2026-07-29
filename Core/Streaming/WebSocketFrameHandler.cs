using System;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using FastApi_NetCore.Core.Interfaces;
using FastApi_NetCore.Core.Interfaces.Streaming;
using Microsoft.Extensions.Logging;

namespace FastApi_NetCore.Core.Streaming
{
    public class WebSocketFrameHandler
    {
        private readonly ILoggerService _logger;
        private readonly WebSocketProtocolValidator _validator;

        public WebSocketFrameHandler(ILoggerService logger, WebSocketProtocolValidator validator)
        {
            _logger = logger;
            _validator = validator;
        }

        public async Task<WebSocketFrame?> ReadFrameAsync(
            Stream stream,
            CancellationToken ct = default)
        {
            try
            {
                var firstByte = await ReadByteAsync(stream, ct);
                if (firstByte == null)
                    return null;

                var secondByte = await ReadByteAsync(stream, ct);
                if (secondByte == null)
                    return null;

                bool isFinal = (firstByte.Value & 0x80) != 0;
                var opcode = (WebSocketOpCode)(firstByte.Value & 0x0F);
                bool isMasked = (secondByte.Value & 0x80) != 0;

                long payloadLength = secondByte.Value & 0x7F;

                if (payloadLength == 126)
                {
                    var lengthBytes = await ReadBytesAsync(stream, 2, ct);
                    if (lengthBytes == null) return null;
                    payloadLength = (lengthBytes[0] << 8) | lengthBytes[1];
                }
                else if (payloadLength == 127)
                {
                    var lengthBytes = await ReadBytesAsync(stream, 8, ct);
                    if (lengthBytes == null) return null;
                    payloadLength = 0;
                    for (int i = 0; i < 8; i++)
                    {
                        payloadLength = (payloadLength << 8) | lengthBytes[i];
                    }
                }

                if (!_validator.ValidatePayloadLength(payloadLength, out var maxError))
                {
                    _logger.LogWarning($"[WS-FRAME] Payload length exceeds maximum: {payloadLength}");
                    return null;
                }

                byte[]? maskingKey = null;
                if (isMasked)
                {
                    maskingKey = await ReadBytesAsync(stream, 4, ct);
                    if (maskingKey == null) return null;
                }

                byte[] payload = Array.Empty<byte>();
                if (payloadLength > 0)
                {
                    payload = await ReadBytesAsync(stream, (int)payloadLength, ct);
                    if (payload == null) return null;

                    if (isMasked && maskingKey != null)
                    {
                        ApplyMask(payload, maskingKey);
                    }
                }

                return new WebSocketFrame(isFinal, opcode, isMasked, payloadLength, maskingKey, payload);
            }
            catch (OperationCanceledException)
            {
                return null;
            }
            catch (Exception ex)
            {
                _logger.LogError($"[WS-FRAME] Error reading frame: {ex.Message}");
                return null;
            }
        }

        public async Task WriteFrameAsync(
            Stream stream,
            WebSocketFrame frame,
            CancellationToken ct = default)
        {
            using var memoryStream = new MemoryStream();
            using var writer = new BinaryWriter(memoryStream);

            byte firstByte = (byte)((frame.IsFinal ? 0x80 : 0x00) | (byte)frame.OpCode);
            writer.Write(firstByte);

            byte secondByte = frame.IsMasked ? (byte)(0x80 | (byte)frame.PayloadLength) : (byte)frame.PayloadLength;
            writer.Write(secondByte);

            if (frame.PayloadLength > 65535)
            {
                writer.Write((byte)0x00);
                writer.Write((byte)0x00);
                writer.Write((byte)0x00);
                writer.Write((byte)0x00);
                writer.Write((byte)0x00);
                writer.Write((byte)0x00);
                writer.Write((byte)0x00);
                writer.Write((byte)0x00);
                writer.Write((byte)((frame.PayloadLength >> 56) & 0xFF));
                writer.Write((byte)((frame.PayloadLength >> 48) & 0xFF));
                writer.Write((byte)((frame.PayloadLength >> 40) & 0xFF));
                writer.Write((byte)((frame.PayloadLength >> 32) & 0xFF));
                writer.Write((byte)((frame.PayloadLength >> 24) & 0xFF));
                writer.Write((byte)((frame.PayloadLength >> 16) & 0xFF));
                writer.Write((byte)((frame.PayloadLength >> 8) & 0xFF));
                writer.Write((byte)(frame.PayloadLength & 0xFF));
            }
            else if (frame.PayloadLength > 125)
            {
                writer.Write((byte)0x00);
                writer.Write((byte)0x00);
                writer.Write((byte)((frame.PayloadLength >> 8) & 0xFF));
                writer.Write((byte)(frame.PayloadLength & 0xFF));
            }

            if (frame.IsMasked && frame.MaskingKey != null)
            {
                writer.Write(frame.MaskingKey);
            }

            if (frame.Payload != null && frame.Payload.Length > 0)
            {
                writer.Write(frame.Payload);
            }

            var data = memoryStream.ToArray();
            await stream.WriteAsync(data, 0, data.Length, ct);
            await stream.FlushAsync(ct);
        }

        private void ApplyMask(byte[] payload, byte[] maskingKey)
        {
            for (int i = 0; i < payload.Length; i++)
            {
                payload[i] ^= maskingKey[i % 4];
            }
        }

        private async Task<byte?> ReadByteAsync(Stream stream, CancellationToken ct)
        {
            var buffer = new byte[1];
            var bytesRead = await stream.ReadAsync(buffer, 0, 1, ct);
            return bytesRead == 0 ? null : buffer[0];
        }

        private async Task<byte[]?> ReadBytesAsync(Stream stream, int count, CancellationToken ct)
        {
            if (count == 0)
                return Array.Empty<byte>();

            var buffer = new byte[count];
            var totalRead = 0;

            while (totalRead < count)
            {
                var bytesRead = await stream.ReadAsync(buffer, totalRead, count - totalRead, ct);
                if (bytesRead == 0)
                    return null;
                totalRead += bytesRead;
            }

            return buffer;
        }
    }
}
