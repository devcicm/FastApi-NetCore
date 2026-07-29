namespace FastApi_NetCore.Core.Interfaces.Streaming
{
    public enum StreamingConnectionState
    {
        Connecting,
        Connected,
        Closing,
        Closed,
        Aborted
    }

    public enum WebSocketOpCode
    {
        Continuation = 0x0,
        Text = 0x1,
        Binary = 0x2,
        Close = 0x8,
        Ping = 0x9,
        Pong = 0xA
    }

    public enum WebSocketCloseCode
    {
        NormalClosure = 1000,
        GoingAway = 1001,
        ProtocolError = 1002,
        UnsupportedData = 1003,
        NoStatus = 1005,
        AbnormalClosure = 1006,
        InvalidPayloadData = 1007,
        PolicyViolation = 1008,
        MessageTooBig = 1009,
        MandatoryExtension = 1010,
        InternalServerError = 1011,
        TLSHandshake = 1015
    }

    public enum SseStreamState
    {
        Idle,
        Sending,
        WaitingForClient,
        Closed
    }

    public enum StreamingEventType
    {
        None,
        ConnectionEstablished,
        ConnectionClosed,
        MessageReceived,
        MessageSent,
        Error,
        Ping,
        Pong,
        KeepAlive,
        Subscribed,
        Unsubscribed,
        Broadcast
    }

    public enum StreamingMachineState
    {
        Initial,
        HandshakeRequest,
        HandshakeResponse,
        Open,
        FramesExchanging,
        CloseInitiated,
        CloseCompleted,
        Error
    }
}