using System.Net;

namespace FastApi_NetCore.Core.Servers
{
    /// <summary>
    /// Request HTTP abstraction for server providers
    /// </summary>
    public class HttpRequestInfo
    {
        public string HttpMethod { get; set; } = string.Empty;
        public string Url { get; set; } = string.Empty;
        public WebHeaderCollection Headers { get; set; } = new();
        public long ContentLength64 { get; set; }
        public string ContentType { get; set; } = string.Empty;
    }

    /// <summary>
    /// Response HTTP abstraction for server providers
    /// </summary>
    public class HttpResponseInfo
    {
        public int StatusCode { get; set; } = 200;
        public string ContentType { get; set; } = "text/html";
        public long ContentLength64 { get; set; }
        public bool KeepAlive { get; set; } = true;
    }

    /// <summary>
    /// Context HTTP abstraction for server providers
    /// </summary>
    public class HttpContextInfo
    {
        public HttpRequestInfo Request { get; set; } = new();
        public HttpResponseInfo Response { get; set; } = new();
        public EndPoint? RemoteEndPoint { get; set; }
        public EndPoint? LocalEndPoint { get; set; }
    }
}
