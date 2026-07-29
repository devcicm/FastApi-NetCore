using System;
using System.Collections.Generic;
using System.Text.RegularExpressions;
using FastApi_NetCore.Core.Interfaces.Streaming;

namespace FastApi_NetCore.Core.Streaming
{
    public class WebSocketProtocolValidator
    {
        private readonly int _maxFrameSize;
        private readonly int _maxMessageSize;
        private readonly HashSet<string> _blockedPatterns;
        private static readonly HashSet<int> ValidCloseCodes = new()
        {
            1000, 1001, 1002, 1003, 1005, 1006, 1007, 1008, 1009, 1010, 1011, 1015,
            3000, 3001, 3002, 3003, 3004, 3005, 3006, 3007, 3008, 3009, 3010
        };

        public WebSocketProtocolValidator(int maxFrameSize = 65536, int maxMessageSize = 1048576)
        {
            _maxFrameSize = maxFrameSize;
            _maxMessageSize = maxMessageSize;
            _blockedPatterns = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
            {
                "<script",
                "javascript:",
                "onerror=",
                "onload=",
                "onclick=",
                "document.cookie",
                "localStorage",
                "sessionStorage"
            };
        }

        public bool ValidatePayloadLength(long payloadLength, out string error)
        {
            error = string.Empty;

            if (payloadLength < 0)
            {
                error = "Payload length cannot be negative";
                return false;
            }

            if (payloadLength > _maxFrameSize)
            {
                error = $"Payload length {payloadLength} exceeds maximum {_maxFrameSize}";
                return false;
            }

            return true;
        }

        public bool ValidateOpCode(WebSocketOpCode opcode, bool isFinal, bool isContinuationFrame, out string error)
        {
            error = string.Empty;

            if (!isFinal && isContinuationFrame && opcode != WebSocketOpCode.Continuation)
            {
                error = "Non-final frame with opcode other than Continuation";
                return false;
            }

            if (isFinal && isContinuationFrame && opcode == WebSocketOpCode.Continuation)
            {
                error = "Final frame cannot have Continuation opcode";
                return false;
            }

            if (!Enum.IsDefined(typeof(WebSocketOpCode), opcode))
            {
                error = $"Invalid opcode: {(int)opcode}";
                return false;
            }

            return true;
        }

        public bool ValidateMaskBit(bool isMasked, bool isServerOriginated, out string error)
        {
            error = string.Empty;

            if (isServerOriginated && isMasked)
            {
                error = "Server-originated frames must not be masked";
                return false;
            }

            if (!isServerOriginated && !isMasked)
            {
                error = "Client-originated frames must be masked";
                return false;
            }

            return true;
        }

        public bool ValidateTextPayload(string text, out string error)
        {
            error = string.Empty;

            if (string.IsNullOrEmpty(text))
                return true;

            foreach (var pattern in _blockedPatterns)
            {
                if (text.Contains(pattern, StringComparison.OrdinalIgnoreCase))
                {
                    error = $"Blocked pattern detected: {pattern}";
                    return false;
                }
            }

            if (text.Length > _maxMessageSize)
            {
                error = $"Message length {text.Length} exceeds maximum {_maxMessageSize}";
                return false;
            }

            return true;
        }

        public bool ValidateCloseFrame(WebSocketFrame frame, out string error)
        {
            error = string.Empty;

            if (frame.OpCode != WebSocketOpCode.Close)
            {
                error = "Frame is not a Close frame";
                return false;
            }

            if (frame.PayloadLength == 1)
            {
                error = "Close frame payload must be at least 2 bytes if status code is present";
                return false;
            }

            if (frame.PayloadLength >= 2)
            {
                var statusCode = (frame.Payload[0] << 8) | frame.Payload[1];
                if (!IsValidCloseCode(statusCode))
                {
                    error = $"Invalid close code: {statusCode}";
                    return false;
                }
            }

            return true;
        }

        public bool IsValidCloseCode(int closeCode)
        {
            return ValidCloseCodes.Contains(closeCode) || (closeCode >= 4000 && closeCode <= 4999);
        }

        public bool ValidateUTF8(byte[] payload, out string error)
        {
            error = string.Empty;

            try
            {
                var text = System.Text.Encoding.UTF8.GetString(payload);
                if (!string.IsNullOrEmpty(text))
                {
                    ValidateTextPayload(text, out error);
                }
                return true;
            }
            catch
            {
                error = "Invalid UTF-8 encoding";
                return false;
            }
        }

        public bool IsRestrictedHeader(string headerName)
        {
            var restrictedHeaders = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
            {
                "Upgrade",
                "Connection",
                "Sec-WebSocket-Key",
                "Sec-WebSocket-Accept",
                "Sec-WebSocket-Version",
                "Sec-WebSocket-Protocol",
                "Sec-WebSocket-Extensions",
                "Sec-WebSocket-Origin"
            };

            return restrictedHeaders.Contains(headerName);
        }
    }
}
