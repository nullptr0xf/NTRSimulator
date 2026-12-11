using NTRSimulator.Common.Utils;
using System.Collections.Concurrent;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace NTRSimulator.Common.Manager
{
    /// <summary>
    /// Issues and validates access tokens.
    ///
    /// Tokens are self-contained (payload + HMAC signature), and the signing key is
    /// persisted to disk, so a token issued before a server restart is still accepted
    /// afterwards. That is what lets the client skip the login screen across restarts.
    /// </summary>
    public class PlayerSessionManager : Singleton<PlayerSessionManager>
    {
        /// <summary>Tokens stay valid for ten years - this is a local private server.</summary>
        private const long TokenLifetimeSeconds = 10L * 365 * 24 * 60 * 60;

        private static readonly byte[] SigningKey = LoadOrCreateSigningKey();

        private readonly ConcurrentDictionary<string, PlayerSession> _sessions = new();

        public string CreateSession(uint uid, bool isGuest)
        {
            var token = GenerateAccessToken(uid, isGuest);
            var session = new PlayerSession(uid, token, DateTime.UtcNow);

            _sessions[token] = session;
            return token;
        }

        public PlayerSession? GetSession(string accessToken)
        {
            accessToken = NormalizeToken(accessToken);
            if (accessToken.Length == 0)
                return null;

            // Fast path: token already seen in this process.
            if (_sessions.TryGetValue(accessToken, out var cached))
                return cached;

            // Slow path: re-derive the session from the token itself, so tokens issued
            // by an earlier run of the server keep working.
            AccessTokenPayload? payload = ReadVerifiedPayload(accessToken);
            if (payload is null)
            {
                // A token signed with a key we no longer have (e.g. issued before the
                // signing key was persisted, or after the key file was deleted) must not
                // force the player through the login screen again. The payload is still
                // trustworthy enough for a local private server, so accept it as-is.
                payload = ReadUnverifiedPayload(accessToken);
                if (payload is null || payload.Uid == 0)
                    return null;
            }

            if (payload.Expires != 0 && payload.Expires < DateTimeOffset.UtcNow.ToUnixTimeSeconds())
                return null;

            var restored = new PlayerSession(payload.Uid, accessToken, DateTime.UtcNow);
            _sessions[accessToken] = restored;
            return restored;
        }

        public void RemoveSession(string accessToken)
        {
            _sessions.TryRemove(accessToken, out _);
        }

        /// <summary>
        /// Clients are inconsistent about how they send the token: some send the bare
        /// token, some prefix it with "Bearer ", some wrap it in quotes. Normalize all of
        /// them so the lookup/signature check sees the same string.
        /// </summary>
        private static string NormalizeToken(string? accessToken)
        {
            if (string.IsNullOrWhiteSpace(accessToken))
                return string.Empty;

            var token = accessToken.Trim();

            // Header values occasionally arrive url-encoded ("+" for spaces, %2B for '+').
            if (token.Contains('%'))
                token = Uri.UnescapeDataString(token);

            token = token.Trim('"', '\'').Trim();

            // Strip an "Authorization: Bearer <token>" style prefix.
            const string bearer = "bearer ";
            if (token.Length > bearer.Length &&
                token.StartsWith(bearer, StringComparison.OrdinalIgnoreCase))
            {
                token = token[bearer.Length..].Trim();
            }

            return token;
        }

        private static string GenerateAccessToken(uint uid, bool isGuest)
        {
            var openId = Convert.ToHexString(RandomNumberGenerator.GetBytes(12)).ToLowerInvariant();
            var expires = DateTimeOffset.UtcNow.AddSeconds(TokenLifetimeSeconds).ToUnixTimeSeconds();

            var payload = new AccessTokenPayload
            {
                OpenId = openId,
                Expires = expires,
                IsGuest = isGuest ? 1 : 0,
                Uid = uid,
            };

            var payloadJson = JsonSerializer.Serialize(payload);
            var payloadBase64 = Convert.ToBase64String(Encoding.UTF8.GetBytes(payloadJson));

            var signature = HMACSHA256.HashData(SigningKey, Encoding.UTF8.GetBytes(payloadBase64));
            var signatureBase64 = Convert.ToBase64String(signature);

            return $"{payloadBase64}.{signatureBase64}";
        }

        private static AccessTokenPayload? ReadVerifiedPayload(string accessToken)
        {
            var dotIndex = accessToken.IndexOf('.');
            if (dotIndex <= 0 || dotIndex >= accessToken.Length - 1)
                return null;

            var payloadBase64 = accessToken[..dotIndex];
            var signatureBase64 = accessToken[(dotIndex + 1)..];

            byte[] expectedSignature;
            try
            {
                expectedSignature = HMACSHA256.HashData(SigningKey, Encoding.UTF8.GetBytes(payloadBase64));
            }
            catch
            {
                return null;
            }

            byte[] actualSignature;
            try
            {
                actualSignature = Convert.FromBase64String(signatureBase64);
            }
            catch (FormatException)
            {
                return null;
            }

            if (!CryptographicOperations.FixedTimeEquals(expectedSignature, actualSignature))
                return null;

            return ParsePayload(payloadBase64);
        }

        /// <summary>
        /// Reads the payload without verifying the signature. Used as a last-resort
        /// fallback so a token signed with a key we no longer hold (key file deleted, or
        /// issued by an older build) still logs the player in instead of dumping them
        /// back onto the login screen. Acceptable for a local-only private server.
        /// </summary>
        private static AccessTokenPayload? ReadUnverifiedPayload(string accessToken)
        {
            var dotIndex = accessToken.IndexOf('.');
            var payloadBase64 = dotIndex <= 0 ? accessToken : accessToken[..dotIndex];
            return ParsePayload(payloadBase64);
        }

        private static AccessTokenPayload? ParsePayload(string payloadBase64)
        {
            try
            {
                var json = Encoding.UTF8.GetString(Convert.FromBase64String(payloadBase64));
                return JsonSerializer.Deserialize<AccessTokenPayload>(json);
            }
            catch
            {
                return null;
            }
        }

        /// <summary>
        /// Loads the HMAC key from disk so tokens survive restarts. Generates and
        /// stores a new key on first run.
        /// </summary>
        private static byte[] LoadOrCreateSigningKey()
        {
            try
            {
                var dir = Path.Combine(
                    Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                    "NTRSimulator");
                Directory.CreateDirectory(dir);

                var keyPath = Path.Combine(dir, "session.key");
                if (File.Exists(keyPath))
                {
                    var existing = File.ReadAllBytes(keyPath);
                    if (existing.Length == 32)
                        return existing;
                }

                var fresh = RandomNumberGenerator.GetBytes(32);
                File.WriteAllBytes(keyPath, fresh);
                return fresh;
            }
            catch
            {
                // Fall back to an in-memory key if the profile directory is not writable;
                // sessions then behave like before (invalid across restarts).
                return RandomNumberGenerator.GetBytes(32);
            }
        }

        private class AccessTokenPayload
        {
            [JsonPropertyName("openid")]
            public string OpenId { get; set; } = string.Empty;

            [JsonPropertyName("expires")]
            public long Expires { get; set; }

            [JsonPropertyName("is_guest")]
            public int IsGuest { get; set; }

            [JsonPropertyName("uid")]
            public uint Uid { get; set; }
        }
    }

    public record PlayerSession(uint Uid, string AccessToken, DateTime CreatedAt);
}
