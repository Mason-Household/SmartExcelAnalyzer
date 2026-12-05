using System.Net;
using System.Security.Claims;
using System.IdentityModel.Tokens.Jwt;
using API.Extensions;
using FluentAssertions;
using Persistence.Hubs;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.TestHost;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.IdentityModel.Protocols.OpenIdConnect;
using Microsoft.IdentityModel.Tokens;

namespace SmartExcelAnalyzer.Tests.API.Extensions;

public class AuthenticationTests
{
    private const string Issuer = "http://localhost:8090/default";
    private const string ClientId = "smart-excel-analyzer";
    private static readonly SymmetricSecurityKey SigningKey = new(new byte[32].Select((_, i) => (byte)(i + 1)).ToArray());

    [Fact]
    public void ConfigureAuthentication_WithoutAuthority_Throws()
    {
        var builder = WebApplication.CreateBuilder();
        builder.Configuration.AddInMemoryCollection(new Dictionary<string, string?> { ["Auth:Authority"] = "", ["Auth:ClientId"] = ClientId });

        var act = () => builder.ConfigureAuthentication();

        act.Should().Throw<InvalidOperationException>().WithMessage("*Auth__Authority*");
    }

    [Theory]
    [InlineData("client_id", ClientId, true)]   // Cognito access token
    [InlineData("azp", ClientId, true)]         // mock server access token
    [InlineData("aud", ClientId, true)]
    [InlineData("client_id", "another-app", false)]
    public void IsTokenForClient_ChecksClientClaims(string claim, string value, bool expected)
    {
        var principal = new ClaimsPrincipal(new ClaimsIdentity([new Claim(claim, value)]));

        ProgramExtensions.IsTokenForClient(principal, ClientId).Should().Be(expected);
    }

    [Fact]
    public void IsTokenForClient_RejectsOtherClientEvenWhenAudienceMatches()
    {
        var principal = new ClaimsPrincipal(new ClaimsIdentity([
            new Claim("azp", "another-app"),
            new Claim("aud", ClientId),
        ]));

        ProgramExtensions.IsTokenForClient(principal, ClientId).Should().BeFalse();
    }

    [Fact]
    public async Task ConfigureAuthentication_FallbackPolicy_ProtectsEndpointsWithoutMetadata()
    {
        await using var app = await StartAppWithConfigureAuthenticationAsync();
        var client = app.GetTestClient();

        (await client.GetAsync("/plain")).StatusCode.Should().Be(HttpStatusCode.Unauthorized);
        (await client.GetAsync("/health")).StatusCode.Should().Be(HttpStatusCode.OK);

        client.DefaultRequestHeaders.Authorization = new("Bearer", CreateToken(sub: "alice", azp: ClientId));
        var response = await client.GetAsync("/plain");
        response.StatusCode.Should().Be(HttpStatusCode.OK);
        (await response.Content.ReadAsStringAsync()).Should().Be("alice");
    }

    private static async Task<WebApplication> StartAppWithConfigureAuthenticationAsync()
    {
        var builder = WebApplication.CreateBuilder();
        builder.WebHost.UseTestServer();
        builder.Configuration.AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["Auth:Authority"] = Issuer,
            ["Auth:MetadataAddress"] = "",
            ["Auth:ClientId"] = ClientId,
        });
        builder.ConfigureAuthentication();
        builder.Services.AddHealthChecks();
        builder.Services.Configure<JwtBearerOptions>(JwtBearerDefaults.AuthenticationScheme, options =>
        {
            var configuration = new OpenIdConnectConfiguration { Issuer = Issuer };
            configuration.SigningKeys.Add(SigningKey);
            options.Configuration = configuration;
        });
        var app = builder.Build();
        app.UseRouting();
        app.UseAuthentication();
        app.UseAuthorization();
        // No RequireAuthorization here: only the fallback policy protects this endpoint.
        app.MapGet("/plain", (HttpContext context) => UserIdentity.GetUserId(context.User));
        app.MapHealthChecks("/health").AllowAnonymous();
        await app.StartAsync();
        return app;
    }

    [Fact]
    public void IsTokenForClient_RejectsCognitoIdTokens()
    {
        var principal = new ClaimsPrincipal(new ClaimsIdentity([
            new Claim("aud", ClientId),
            new Claim("token_use", "id"),
        ]));

        ProgramExtensions.IsTokenForClient(principal, ClientId).Should().BeFalse();
    }

    [Fact]
    public async Task Request_WithoutToken_IsUnauthorized()
    {
        using var server = await StartServerAsync();

        var response = await server.CreateClient().GetAsync("/whoami");

        response.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
    }

    [Fact]
    public async Task Request_WithValidToken_ExposesSubjectAsUserId()
    {
        using var server = await StartServerAsync();
        var client = server.CreateClient();
        client.DefaultRequestHeaders.Authorization = new("Bearer", CreateToken(sub: "alice", azp: ClientId));

        var response = await client.GetAsync("/whoami");

        response.StatusCode.Should().Be(HttpStatusCode.OK);
        (await response.Content.ReadAsStringAsync()).Should().Be("alice");
    }

    [Fact]
    public async Task Request_WithTokenForAnotherClient_IsUnauthorized()
    {
        using var server = await StartServerAsync();
        var client = server.CreateClient();
        client.DefaultRequestHeaders.Authorization = new("Bearer", CreateToken(sub: "alice", azp: "another-app"));

        var response = await client.GetAsync("/whoami");

        response.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
    }

    [Fact]
    public async Task Request_WithTokenFromAnotherIssuer_IsUnauthorized()
    {
        using var server = await StartServerAsync();
        var client = server.CreateClient();
        client.DefaultRequestHeaders.Authorization = new("Bearer", CreateToken(sub: "alice", azp: ClientId, issuer: "http://evil.example/default"));

        var response = await client.GetAsync("/whoami");

        response.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
    }

    [Fact]
    public async Task ProgressHubRequest_AcceptsTokenFromQueryString()
    {
        using var server = await StartServerAsync();
        var token = CreateToken(sub: "bob", azp: ClientId);

        var response = await server.CreateClient().GetAsync($"/progressHub/whoami?access_token={token}");

        response.StatusCode.Should().Be(HttpStatusCode.OK);
        (await response.Content.ReadAsStringAsync()).Should().Be("bob");
    }

    [Fact]
    public async Task OtherRequest_IgnoresTokenInQueryString()
    {
        using var server = await StartServerAsync();
        var token = CreateToken(sub: "bob", azp: ClientId);

        var response = await server.CreateClient().GetAsync($"/whoami?access_token={token}");

        response.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
    }

    private static string CreateToken(string sub, string azp, string issuer = Issuer)
    {
        var handler = new JwtSecurityTokenHandler();
        var token = handler.CreateJwtSecurityToken(
            issuer: issuer,
            audience: "default",
            subject: new ClaimsIdentity([new Claim("sub", sub), new Claim("azp", azp)]),
            notBefore: DateTime.UtcNow.AddMinutes(-1),
            expires: DateTime.UtcNow.AddMinutes(10),
            issuedAt: DateTime.UtcNow.AddMinutes(-1),
            signingCredentials: new SigningCredentials(SigningKey, SecurityAlgorithms.HmacSha256));
        return handler.WriteToken(token);
    }

    private static async Task<TestServer> StartServerAsync()
    {
        var host = await new HostBuilder()
            .ConfigureWebHost(web =>
            {
                web.UseTestServer();
                web.ConfigureServices(services =>
                {
                    services.AddRouting();
                    services
                        .AddAuthentication(JwtBearerDefaults.AuthenticationScheme)
                        .AddJwtBearer(options =>
                        {
                            ProgramExtensions.ConfigureJwtBearer(options, new AuthOptions { Authority = Issuer, ClientId = ClientId });
                            // Supply the issuer's keys directly instead of fetching its discovery document.
                            var configuration = new OpenIdConnectConfiguration { Issuer = Issuer };
                            configuration.SigningKeys.Add(SigningKey);
                            options.Configuration = configuration;
                        });
                    services.AddAuthorization();
                });
                web.Configure(app =>
                {
                    app.UseRouting();
                    app.UseAuthentication();
                    app.UseAuthorization();
                    app.UseEndpoints(endpoints =>
                    {
                        endpoints.MapGet("/whoami", (HttpContext context) => UserIdentity.GetUserId(context.User)).RequireAuthorization();
                        endpoints.MapGet("/progressHub/whoami", (HttpContext context) => UserIdentity.GetUserId(context.User)).RequireAuthorization();
                    });
                });
            })
            .StartAsync();
        return host.GetTestServer();
    }
}
