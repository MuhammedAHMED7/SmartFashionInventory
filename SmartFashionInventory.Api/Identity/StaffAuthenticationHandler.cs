using System.Security.Claims;
using System.Text.Encodings.Web;
using Microsoft.AspNetCore.Authentication;
using Microsoft.Extensions.Options;

namespace SmartFashionInventory.Api.Identity;

internal sealed class StaffAuthenticationHandler(
    IOptionsMonitor<AuthenticationSchemeOptions> options, ILoggerFactory logger, UrlEncoder encoder,
    StaffIdentity identity) : AuthenticationHandler<AuthenticationSchemeOptions>(options, logger, encoder)
{
    internal const string SchemeName = "StaffSession";
    internal const string AccessClaim = "staff_access_hash";

    protected override async Task<AuthenticateResult> HandleAuthenticateAsync()
    {
        var header = Request.Headers.Authorization.ToString();
        if (!header.StartsWith("Bearer ", StringComparison.OrdinalIgnoreCase) || !StaffToken.IsValid(header[7..]))
            return AuthenticateResult.NoResult();

        var hash = StaffToken.Hash(header[7..]);
        if (!await identity.ValidAccessAsync(hash, Context.RequestAborted))
            return AuthenticateResult.Fail("The staff session is invalid.");

        var claims = new ClaimsIdentity([new Claim(AccessClaim, hash)], SchemeName);
        return AuthenticateResult.Success(new AuthenticationTicket(new ClaimsPrincipal(claims), SchemeName));
    }
}
