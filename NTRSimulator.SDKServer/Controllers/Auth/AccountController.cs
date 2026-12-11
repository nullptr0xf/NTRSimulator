using Microsoft.AspNetCore.Mvc;
using NTRSimulator.SDKServer.Models;
using NTRSimulator.SDKServer.Services;
using Serilog;

namespace NTRSimulator.SDKServer.Controllers.Auth
{
    [ApiController]
    [Route("/account")]
    public class AccountController(IAuthService authService) : ControllerBase
    {
        [HttpPost("auto_login")]
        public IResult PostAutoLogin()
        {
            var accessToken = ExtractToken();

            if (string.IsNullOrWhiteSpace(accessToken))
            {
                // Helpful when the client stores the token under a non-standard header.
                Log.Warning("auto_login without token. Headers: {Headers}",
                    string.Join(", ", Request.Headers.Keys));

                return LoginFailureDto.Result(10004, "Invalid access token");
            }

            var result = authService.AutoLogin(accessToken);
            if (result is null)
            {
                Log.Warning("auto_login rejected token (len={Length}, prefix={Prefix}).",
                    accessToken.Length, accessToken.Length > 24 ? accessToken[..24] : accessToken);

                return LoginFailureDto.Result(10004, "Invalid access token");
            }

            Log.Information("auto_login ok (uid={Uid}).", result.Data.Uid);
            return Results.Json(result);
        }

        [HttpPost("info")]
        public IResult PostAccountInfo()
        {
            var accessToken = ExtractToken();

            if (string.IsNullOrWhiteSpace(accessToken))
            {
                return LoginFailureDto.Result(10004, "Invalid access token");
            }

            var result = authService.GetAccountInfo(accessToken);
            if (result is null)
            {
                return LoginFailureDto.Result(10004, "Invalid access token");
            }

            return Results.Json(result);
        }

        /// <summary>
        /// Pulls the access token out of wherever the SDK put it: the standard
        /// Authorization header, a couple of vendor-specific headers, or the query string.
        /// </summary>
        private string ExtractToken()
        {
            var token = Request.Headers.Authorization.FirstOrDefault();
            if (!string.IsNullOrWhiteSpace(token))
                return token;

            foreach (var name in new[] { "X-Access-Token", "Access-Token", "Token", "X-Token" })
            {
                token = Request.Headers[name].FirstOrDefault();
                if (!string.IsNullOrWhiteSpace(token))
                    return token;
            }

            token = Request.Query["access_token"].FirstOrDefault()
                 ?? Request.Query["token"].FirstOrDefault();

            return token ?? string.Empty;
        }
    }
}
