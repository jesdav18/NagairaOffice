using System.Security.Claims;
using System.Text.Encodings.Web;
using Microsoft.AspNetCore.Authentication;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
namespace Nagaira.Office.Tests.Integration;
public sealed class TestAuthenticationHandler(IOptionsMonitor<AuthenticationSchemeOptions> options,ILoggerFactory logger,UrlEncoder encoder):AuthenticationHandler<AuthenticationSchemeOptions>(options,logger,encoder)
{
    protected override Task<AuthenticateResult> HandleAuthenticateAsync()
    {
        if(Request.Headers.ContainsKey("X-Test-Anonymous"))return Task.FromResult(AuthenticateResult.NoResult());
        var role=Request.Headers["X-Test-Role"].FirstOrDefault()??"ADMIN";
        var identity=new ClaimsIdentity([new Claim(ClaimTypes.NameIdentifier,Request.Headers["X-Test-User"].FirstOrDefault()??"00000000-0000-4000-8000-000000000001"),new Claim(ClaimTypes.Role,role)],Scheme.Name);
        return Task.FromResult(AuthenticateResult.Success(new AuthenticationTicket(new ClaimsPrincipal(identity),Scheme.Name)));
    }
}
