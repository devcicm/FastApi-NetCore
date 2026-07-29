using System;
using System.IO;
using System.Text;
using System.Threading.Tasks;
using FastApi_NetCore.Core.Interfaces.Streaming;

namespace FastApi_NetCore.Core.Streaming
{
    public class SseEventFormatter
    {
        private const string CRLF = "\r\n";

        public void FormatEvent(string eventId, string eventType, string data, TextWriter writer)
        {
            if (!string.IsNullOrEmpty(eventId))
            {
                writer.Write($"id: {eventId}{CRLF}");
            }

            if (!string.IsNullOrEmpty(eventType))
            {
                writer.Write($"event: {eventType}{CRLF}");
            }

            var lines = data.Split('\n');
            foreach (var line in lines)
            {
                if (line.Length > 0)
                {
                    writer.Write($"data: {line}{CRLF}");
                }
                else
                {
                    writer.Write($"data:{CRLF}");
                }
            }

            writer.Write(CRLF);
        }

        public void FormatComment(string comment, TextWriter writer)
        {
            writer.Write($": {comment}{CRLF}{CRLF}");
        }

        public void FormatRetry(int milliseconds, TextWriter writer)
        {
            writer.Write($"retry: {milliseconds}{CRLF}{CRLF}");
        }

        public async Task FormatEventAsync(string eventId, string eventType, string data, TextWriter writer)
        {
            await writer.WriteAsync($"id: {eventId ?? Guid.NewGuid().ToString()}{CRLF}");
            
            if (!string.IsNullOrEmpty(eventType))
            {
                await writer.WriteAsync($"event: {eventType}{CRLF}");
            }

            var lines = data.Split('\n');
            foreach (var line in lines)
            {
                if (line.Length > 0)
                {
                    await writer.WriteAsync($"data: {line}{CRLF}");
                }
                else
                {
                    await writer.WriteAsync($"data:{CRLF}");
                }
            }

            await writer.WriteAsync(CRLF);
            await writer.FlushAsync();
        }

        public async Task FormatCommentAsync(string comment, TextWriter writer)
        {
            await writer.WriteAsync($": {comment}{CRLF}{CRLF}");
            await writer.FlushAsync();
        }

        public async Task FormatRetryAsync(int milliseconds, TextWriter writer)
        {
            await writer.WriteAsync($"retry: {milliseconds}{CRLF}{CRLF}");
            await writer.FlushAsync();
        }

        public string BuildSseHeaders(string? contentType = null)
        {
            var headers = new StringBuilder();
            headers.Append("Content-Type: ");
            headers.Append(contentType ?? "text/event-stream");
            headers.Append(CRLF);
            headers.Append("Cache-Control: no-cache");
            headers.Append(CRLF);
            headers.Append("Connection: keep-alive");
            headers.Append(CRLF);
            headers.Append("Access-Control-Allow-Credentials: true");
            headers.Append(CRLF);
            headers.Append("Access-Control-Allow-Origin: *");
            headers.Append(CRLF);
            headers.Append("X-Accel-Buffering: no");
            headers.Append(CRLF);
            return headers.ToString();
        }
    }
}
