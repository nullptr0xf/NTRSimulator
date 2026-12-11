using System.Net;
using System.Security.Cryptography;
using System.Text;
using Microsoft.AspNetCore.Mvc;
using Serilog;

namespace NTRSimulator.SDKServer.Controllers
{
    [ApiController]
    [Route("/")]
    public class SDKController : ControllerBase
    {
        // Resource packs are tens of MB. The client aborts a download if the server
        // stays silent for too long, so everything here must be streamed through
        // immediately instead of being buffered first.
        private static readonly HttpClient Http = new HttpClient(
            new SocketsHttpHandler
            {
                UseProxy = false,
                AutomaticDecompression = DecompressionMethods.None,
                AllowAutoRedirect = true,
            })
        {
            Timeout = TimeSpan.FromMinutes(30),
        };

        private const string CdnBase = "https://gf2-cn.cdn.sunborngame.com";

        private static readonly string CacheDir =
            Path.Join(AppContext.BaseDirectory, "rescache");

        [HttpGet("{*catchAll}")]
        public async Task CatchAllGet(string catchAll)
        {
            Log.Information($"HttpGet: {catchAll}");

            // The patcher rewrites every *.sunborngame.com host to 127.0.0.1, so the
            // client's hot-update requests for resource packs land here. Proxy them
            // back to the real CDN; anything else keeps the historical empty 200.
            if (!string.IsNullOrEmpty(catchAll) &&
                catchAll.StartsWith("game_resources/", StringComparison.OrdinalIgnoreCase))
            {
                await ProxyResourceAsync(catchAll);
            }
        }

        [HttpPost("{*catchAll}")]
        public IResult CatchAllPost(string catchAll)
        {
            Log.Information($"HttpPost: {catchAll}");
            return Results.Empty;
        }

        private async Task ProxyResourceAsync(string catchAll)
        {
            Directory.CreateDirectory(CacheDir);

            string key = Convert.ToHexString(
                SHA256.HashData(Encoding.UTF8.GetBytes(catchAll))).ToLowerInvariant();
            string cacheFile = Path.Join(CacheDir, key + ".zip");
            string typeFile = cacheFile + ".type";

            if (System.IO.File.Exists(cacheFile))
            {
                string cachedType = "application/zip";
                if (System.IO.File.Exists(typeFile))
                {
                    string t = (await System.IO.File.ReadAllTextAsync(typeFile)).Trim();
                    if (t.Length > 0)
                    {
                        cachedType = t;
                    }
                }

                Log.Information($"Resource cache hit {catchAll} -> {new FileInfo(cacheFile).Length} bytes");
                await Results.File(cacheFile, cachedType, enableRangeProcessing: true)
                    .ExecuteAsync(HttpContext);
                return;
            }

            using var request = new HttpRequestMessage(HttpMethod.Get, $"{CdnBase}/{catchAll}");

            string? rangeHeader = Request.Headers.Range;
            if (!string.IsNullOrEmpty(rangeHeader))
            {
                request.Headers.TryAddWithoutValidation("Range", rangeHeader);
            }

            using HttpResponseMessage resp = await Http.SendAsync(
                request, HttpCompletionOption.ResponseHeadersRead, HttpContext.RequestAborted);

            Response.StatusCode = (int)resp.StatusCode;
            string contentType = resp.Content.Headers.ContentType?.ToString() ?? "application/zip";
            Response.ContentType = contentType;

            long? length = resp.Content.Headers.ContentLength;
            if (length is long knownLength)
            {
                Response.ContentLength = knownLength;
            }

            if (resp.Content.Headers.ContentRange is not null)
            {
                Response.Headers["Content-Range"] = resp.Content.Headers.ContentRange.ToString();
            }

            if (!resp.IsSuccessStatusCode && resp.StatusCode != HttpStatusCode.PartialContent)
            {
                Log.Warning($"Resource proxy {catchAll} -> {(int)resp.StatusCode}");
                return;
            }

            bool cacheable = resp.StatusCode == HttpStatusCode.OK;
            string tempFile = $"{cacheFile}.{Guid.NewGuid():N}.part";
            FileStream? sink = null;
            long sent = 0;
            bool completed = false;

            try
            {
                await using Stream upstream = await resp.Content
                    .ReadAsStreamAsync(HttpContext.RequestAborted);

                // Push headers out now; the client starts receiving bytes immediately.
                await Response.StartAsync(HttpContext.RequestAborted);

                if (cacheable)
                {
                    sink = new FileStream(
                        tempFile, FileMode.Create, FileAccess.Write, FileShare.None,
                        bufferSize: 1 << 16, useAsync: true);
                }

                byte[] buffer = new byte[1 << 16];
                int read;
                while ((read = await upstream.ReadAsync(buffer, HttpContext.RequestAborted)) > 0)
                {
                    await Response.Body.WriteAsync(buffer.AsMemory(0, read), HttpContext.RequestAborted);
                    if (sink is not null)
                    {
                        await sink.WriteAsync(buffer.AsMemory(0, read), HttpContext.RequestAborted);
                    }
                    sent += read;
                }

                await Response.Body.FlushAsync(HttpContext.RequestAborted);
                completed = true;
            }
            catch (OperationCanceledException)
            {
                Log.Warning($"Resource proxy cancelled by client: {catchAll} after {sent} bytes");
            }
            catch (Exception ex)
            {
                Log.Error(ex, $"Resource proxy failed while streaming: {catchAll} after {sent} bytes");
            }
            finally
            {
                if (sink is not null)
                {
                    await sink.DisposeAsync();
                }
            }

            if (completed && cacheable && sink is not null && (length is null || sent == length))
            {
                System.IO.File.Move(tempFile, cacheFile, overwrite: true);
                await System.IO.File.WriteAllTextAsync(typeFile, contentType);
                Log.Information($"Resource proxy {catchAll} -> {sent} bytes (streamed + cached)");
            }
            else
            {
                if (System.IO.File.Exists(tempFile))
                {
                    System.IO.File.Delete(tempFile);
                }
                Log.Information($"Resource proxy {catchAll} -> {sent} bytes (streamed)");
            }
        }
    }
}
