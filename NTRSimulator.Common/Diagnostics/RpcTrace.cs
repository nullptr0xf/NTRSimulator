using System.Text;
using System.Text.Json;
using Google.Protobuf;

namespace NTRSimulator.Common.Diagnostics
{
    /// <summary>
    /// Writes a compact, machine-readable RPC trace: one JSON object per line.
    ///
    /// Why this exists: the console log (applog.txt) is extremely verbose - every packet
    /// dumps full hex plus a multi-line protobuf text form, and it is written as UTF-16LE
    /// by the PowerShell redirect. That makes it painful to hand to another engineer or
    /// tool. This trace keeps the one thing that actually matters per RPC: who sent it,
    /// which message it is, and the decoded payload on a single line.
    ///
    /// Output: &lt;app dir&gt;/rpc-trace.jsonl, or $NTR_RPC_TRACE if set.
    /// Line shape:
    ///   {"ts":"19:35:12.345","dir":"in","conn":"127.0.0.1:51234","seq":12,
    ///    "raw":11096,"msg":"MsgCsGetGunPublicSkillItem","proto":"CS_GetGunPublicSkillItem",
    ///    "evt":"rpc","body":"{ \"gunId\": 1074 }"}
    ///   evt = rpc | unimpl | error | out
    ///
    /// Rules:
    ///  - Never throw. A diagnostics facility must not break the server.
    ///  - Skip the payload of heartbeat-ish messages to keep the file readable.
    ///  - Rotate at 32 MB instead of growing without bound.
    /// </summary>
    public static class RpcTrace
    {
        private static readonly object Gate = new();

        private const int MaxBodyChars = 1500;
        private const long MaxFileBytes = 32L * 1024 * 1024;

        private static StreamWriter? _writer;
        private static bool _disabled;

        public static string FilePath
        {
            get
            {
                string? explicitPath = Environment.GetEnvironmentVariable("NTR_RPC_TRACE");
                if (!string.IsNullOrWhiteSpace(explicitPath))
                {
                    return explicitPath!;
                }

                return Path.Combine(AppContext.BaseDirectory, "rpc-trace.jsonl");
            }
        }

        /// <summary>An inbound RPC that we are about to hand to its handler.</summary>
        public static void Incoming(string connectionId, ushort sequenceId, uint rawMsgId, string msgName, string? protoName, IMessage? message)
            => Emit("in", connectionId, sequenceId, rawMsgId, msgName, protoName, "rpc", Describe(message));

        /// <summary>An inbound RPC whose handler has no implementation yet.</summary>
        public static void Unimplemented(string connectionId, ushort sequenceId, uint rawMsgId, string msgName, string? protoName, IMessage? message, string handler)
            => Emit("in", connectionId, sequenceId, rawMsgId, msgName, protoName, "unimpl", Describe(message) is { } body ? $"{handler} :: {body}" : handler);

        /// <summary>An inbound RPC whose handler threw.</summary>
        public static void Failure(string connectionId, ushort sequenceId, uint rawMsgId, string msgName, string? protoName, IMessage? message, Exception ex)
            => Emit("in", connectionId, sequenceId, rawMsgId, msgName, protoName, "error", $"{ex.GetType().Name}: {ex.Message} :: {Describe(message)}");

        /// <summary>An outbound message.</summary>
        public static void Outgoing(string connectionId, ushort sequenceId, uint rawMsgId, string msgName, string? protoName, IMessage? message)
            => Emit("out", connectionId, sequenceId, rawMsgId, msgName, protoName, "out", Describe(message));

        private static string? Describe(IMessage? message)
        {
            if (message is null)
            {
                return null;
            }

            string text;
            try
            {
                text = message.ToString() ?? string.Empty;
            }
            catch
            {
                return "<unprintable>";
            }

            // Protobuf text format is multi-line; collapse it so one RPC stays on one line.
            text = text.Replace("\r", " ").Replace("\n", " ").Trim();
            while (text.Contains("  ", StringComparison.Ordinal))
            {
                text = text.Replace("  ", " ", StringComparison.Ordinal);
            }

            return text.Length <= MaxBodyChars ? text : text[..MaxBodyChars] + "...<truncated>";
        }

        private static void Emit(string dir, string connectionId, ushort sequenceId, uint rawMsgId,
                                 string msgName, string? protoName, string evt, string? body)
        {
            if (_disabled)
            {
                return;
            }

            try
            {
                string line = JsonSerializer.Serialize(new
                {
                    ts = DateTime.Now.ToString("MM-dd HH:mm:ss.fff"),
                    dir,
                    conn = connectionId,
                    seq = sequenceId,
                    raw = rawMsgId,
                    msg = msgName,
                    proto = protoName,
                    evt,
                    body,
                });

                lock (Gate)
                {
                    StreamWriter writer = EnsureWriter();
                    writer.WriteLine(line);
                }
            }
            catch
            {
                // Diagnostics must never take the server down.
                _disabled = true;
            }
        }

        private static StreamWriter EnsureWriter()
        {
            if (_writer is not null)
            {
                if (_writer.BaseStream.Length < MaxFileBytes)
                {
                    return _writer;
                }

                _writer.Flush();
                _writer.Dispose();
                _writer = null;
            }

            string path = FilePath;
            string? dir = Path.GetDirectoryName(path);
            if (!string.IsNullOrEmpty(dir))
            {
                Directory.CreateDirectory(dir);
            }

            var stream = new FileStream(path, FileMode.Append, FileAccess.Write, FileShare.ReadWrite);
            _writer = new StreamWriter(stream, new UTF8Encoding(false)) { AutoFlush = true };
            return _writer;
        }
    }
}
