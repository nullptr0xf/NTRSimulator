using System.Reflection;
using Google.Protobuf;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using NTRSimulator.Common.Diagnostics;
using NTRSimulator.Common.Networking;
using NTRSimulator.Common.Protocol;

namespace NTRSimulator.Common.Packets
{
    public sealed class PacketDispatcher(
            IServiceProvider rootProvider,
            PacketHandlerRegistry registry,
            ILogger<PacketDispatcher> logger,
            IEnumerable<PacketFallbackReply> fallbackReplies)
    {
        private readonly Dictionary<MsgId, PacketFallbackReply> _fallbackReplies =
            fallbackReplies.ToDictionary(reply => reply.RequestId);

        /// <summary>
        /// Reviewed schema gaps: the client sends a request whose msg id this build has no
        /// protobuf mapping for, so the packet is dropped and the UI waits forever. Each
        /// entry acknowledges with the client's own CS/SC pair (even request -> odd reply,
        /// the layout every other lobby pair follows) and an empty payload.
        /// Evidence: docs/ai-handoff/evidence/2026-12-12-1532.
        /// </summary>
        private static readonly Dictionary<ushort, ushort> SchemaGapAcks = new()
        {
            [29054] = 29055,
            [29760] = 29761,
            [29780] = 29781,
        };

        public void Dispatch(Connection connection, MainMessage message)
        {
            foreach (BasePacket packet in message.Packets)
            {
                this.Dispatch(connection, message.SequenceId, packet);
            }
        }

        public void Dispatch(Connection connection, ushort sequenceId, BasePacket packet)
        {
            if (!packet.IsResolved)
            {
                if (SchemaGapAcks.TryGetValue(packet.RawMsgId, out ushort ackRawMsgId))
                {
                    connection.SendRawReply(sequenceId, ackRawMsgId, []);
                    logger.LogWarning(
                        "Raw msg id {RawMsgId} has no protobuf mapping; acknowledged with empty {AckRawMsgId} on seq {SequenceId}",
                        packet.RawMsgId, ackRawMsgId, sequenceId);
                    return;
                }

                logger.LogWarning(
                    "Raw msg id {RawMsgId} has no protobuf mapping in this build; packet dropped",
                    packet.RawMsgId);
                return;
            }

            if (!registry.TryGet(packet.Header.MsgId, out var entry))
            {
                logger.LogWarning("No handler for {MsgId}; packet dropped", packet.Header.MsgId);
                return;
            }

            using var scope = rootProvider.CreateScope();
            var handler = scope.ServiceProvider.GetRequiredService(entry.Type);

            try
            {
                IMessage? request = packet.Message;
                RpcTrace.Incoming(
                    connection.Id, sequenceId, packet.RawMsgId,
                    packet.MsgId.ToString(), packet.Message?.Descriptor.Name, request);

                entry.Method.Invoke(handler, new object?[] { request, connection });
            }
            catch (Exception ex) when (ex is NotImplementedException
                || ex is TargetInvocationException { InnerException: NotImplementedException })
            {
                var actual = (ex as TargetInvocationException)?.InnerException ?? ex;
                RpcTrace.Unimplemented(
                    connection.Id, sequenceId, packet.RawMsgId, packet.MsgId.ToString(),
                    packet.Message?.Descriptor.Name, packet.Message,
                    $"{entry.Type.Name}.{entry.Method.Name}");

                logger.LogWarning(actual,
                    "Handler {Type}.{Method} was called for {MsgId} but is not implemented",
                    entry.Type.Name, entry.Method.Name, packet.MsgId);

                // Do not mask a failure thrown by an implemented override after it has
                // already sent a packet or changed state. Only generated base stubs opt in.
                if (entry.Method.DeclaringType is { IsAbstract: true }
                    && entry.RequestType is { } requestType
                    && entry.Method.DeclaringType.Assembly == requestType.Assembly
                    && packet.Message is { } request)
                {
                    TrySendFallback(connection, sequenceId, packet.MsgId, entry.ReplyMsgId, request);
                }
            }
            catch (Exception ex)
            {
                var actual = (ex as TargetInvocationException)?.InnerException ?? ex;

                RpcTrace.Failure(
                    connection.Id, sequenceId, packet.RawMsgId, packet.MsgId.ToString(),
                    packet.Message?.Descriptor.Name, packet.Message, actual);

                logger.LogError(actual, "Handler {Type}.{Method} failed for {MsgId}",
                    entry.Type.Name, entry.Method.Name, packet.MsgId);
            }
        }

        private void TrySendFallback(Connection connection, ushort sequenceId, MsgId requestId,
            MsgId declaredResponseId, IMessage request)
        {
            if (!_fallbackReplies.TryGetValue(requestId, out var fallback))
                return;

            try
            {
                var reply = fallback.CreateResponse(request);
                if ((declaredResponseId != MsgId.MsgNone && declaredResponseId != fallback.ResponseId)
                    || !MsgIdResolver.TryGetRawMsgId(reply, out ushort rawReplyId)
                    || MsgIdResolver.GetMsgId(rawReplyId) != fallback.ResponseId)
                {
                    logger.LogWarning("Rejected mismatched fallback mapping for {RequestId}", requestId);
                    return;
                }

                connection.SendFallbackReply(sequenceId, reply);
                logger.LogInformation("Fallback reply {RequestId} -> {ResponseId}, seq {SequenceId}",
                    requestId, fallback.ResponseId, sequenceId);
            }
            catch (Exception ex)
            {
                logger.LogError(ex, "Fallback reply failed for {RequestId}, seq {SequenceId}", requestId, sequenceId);
            }
        }
    }
}
