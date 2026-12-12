using System.Net;
using System.Net.Sockets;
using Google.Protobuf;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using NTRSimulator.Common.Networking;
using NTRSimulator.Common.Packets;
using NTRSimulator.Common.Proto;
using NTRSimulator.Common.Protocol;
using NTRSimulator.Common.Table;
using NTRSimulator.GameServer;

// Uses an ephemeral loopback port and synthetic IDs; no client, database, or game accounts.
using var services = new ServiceCollection()
    .AddLogging()
    .AddSingleton<ITableService, TableService>()
    .AddGameServer()
    .BuildServiceProvider();
using var listener = new TcpListener(IPAddress.Loopback, 0);
listener.Start();
using var client = new TcpClient();
client.Connect((IPEndPoint)listener.LocalEndpoint);
client.ReceiveTimeout = 3000;
using var server = listener.AcceptTcpClient();
var connection = new Connection(server, services.GetRequiredService<PacketDispatcher>(),
    services.GetRequiredService<ConnectionManager>(), NullLogger.Instance);
Task connectionLoop = Task.Run(connection.Run);

try
{
    for (ushort seq = 41; seq <= 42; seq++)
    {
        uint eventId = (uint)(1000 + seq);
        var reply = Exchange<SC_LobbyFinishEvent>(seq, new CS_LobbyFinishEvent { EventId = eventId });
        Check(reply.EventId == eventId, "The fallback must echo the same event ID.");
    }

    var unknownPlan = Exchange<SC_PlanActivity>(43, new CS_PlanActivity { Type = 77 });
    Check(unknownPlan.Type == 77 && unknownPlan.ActiveIds.Count == 0
        && unknownPlan.NextIds.Count == 0 && unknownPlan.ActivityPlan.Count == 0,
        "The unknown activity type must receive only its own type and no activity data.");

    var existingPlan = Exchange<SC_PlanActivity>(44, new CS_PlanActivity { Type = 5 });
    Check(existingPlan.Type == 5 && existingPlan.ActiveIds.SequenceEqual(new uint[] { 50063, 500261, 50064 }),
        "The already implemented homepage activity response must not change.");
    Check(!client.GetStream().DataAvailable, "No additional response should follow.");

    Console.WriteLine("4 loopback reply checks passed.");
}
finally
{
    client.Close();
    await connectionLoop.WaitAsync(TimeSpan.FromSeconds(5));
}

T Exchange<T>(ushort seq, IMessage request) where T : class, IMessage
{
    NetworkStream stream = client.GetStream();
    byte[] bytes = new MainMessage(seq, 0, BasePacket.FromIMessage(request)).ToRawMessageData();
    stream.Write(bytes);
    var frame = PacketFramer.Read(stream) ?? throw new Exception("Connection closed without a reply.");
    Check(frame.SequenceId == seq, $"Expected sequence {seq}, got {frame.SequenceId}.");
    return frame.Packets.Single().Message as T
        ?? throw new Exception($"Expected {typeof(T).Name} for sequence {seq}.");
}

static void Check(bool passed, string message)
{
    if (!passed) throw new InvalidOperationException(message);
}
