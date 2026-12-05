namespace API.Extensions;

/// <summary>
/// Sign-in settings (config section "Auth"). Works with any OpenID Connect issuer:
/// Amazon Cognito in AWS, or the mock sign-in server in local docker compose.
/// </summary>
public class AuthOptions
{
    public const string SectionName = "Auth";

    /// <summary>
    /// The token issuer as the browser sees it, e.g.
    /// https://cognito-idp.us-east-1.amazonaws.com/us-east-1_AbC123 or http://localhost:8090/default.
    /// </summary>
    public string Authority { get; set; } = string.Empty;

    /// <summary>
    /// Optional discovery document URL the backend fetches signing keys from, when it must
    /// reach the issuer by a different address than the browser (e.g. inside docker compose).
    /// </summary>
    public string? MetadataAddress { get; set; }

    /// <summary>
    /// The app client id. Tokens must name it in "client_id" (Cognito access tokens),
    /// "azp" or "aud"; tokens issued to any other client are rejected.
    /// </summary>
    public string ClientId { get; set; } = string.Empty;
}
