using Google.Protobuf;
using NTRSimulator.Common.Protocol;

namespace NTRSimulator.Common.Packets;

/// <summary>A reviewed, state-free response to an inherited unimplemented handler.</summary>
public sealed record PacketFallbackReply(
    MsgId RequestId, MsgId ResponseId, Func<IMessage, IMessage> CreateResponse);
