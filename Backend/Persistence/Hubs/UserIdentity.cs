using System.Security.Claims;
using Microsoft.AspNetCore.SignalR;

namespace Persistence.Hubs;

/// <summary>
/// The signed-in user's id is the token's "sub" claim, as issued by Cognito
/// (or the local mock sign-in server). Inbound claim mapping is turned off,
/// so the claim keeps its JWT name.
/// </summary>
public static class UserIdentity
{
    public const string SubjectClaim = "sub";

    public static string? GetUserId(ClaimsPrincipal? user) =>
        user?.FindFirst(SubjectClaim)?.Value;
}

/// <summary>
/// Lets SignalR address a user by their "sub" claim, so Clients.User(userId)
/// reaches every open connection of that user and nobody else.
/// </summary>
public class SubjectUserIdProvider : IUserIdProvider
{
    public string? GetUserId(HubConnectionContext connection) =>
        UserIdentity.GetUserId(connection.User);
}
