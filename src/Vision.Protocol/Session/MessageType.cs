namespace Vision.Protocol.Session;

public enum MessageType : byte
{
    PairingKey = 1,
    Frame = 2,
    PhoneStatus = 3,
    RemoteState = 4,
    RemoteCommand = 5,
    Ping = 6,
    Pong = 7,
    Capabilities = 8,
    VideoFrame = 9,
    KeyframeRequest = 10,
}
