using System.ComponentModel;
using System.ComponentModel.DataAnnotations;

namespace Netum.Suovi.MessageRelay.Definitions;

/// <summary>Connection parameters.</summary>
public class Connection
{
    private AuthenticationMethod? authentication;

    /// <summary>Base URL of the Suovi API.</summary>
    /// <example>https://api.example.fi</example>
    [Required]
    [DefaultValue("https://api.example.fi")]
    [DisplayFormat(DataFormatString = "Text")]
    public string BaseUrl { get; set; } = "https://api.example.fi";

    /// <summary>Select ClientCredentials for GetAccessToken and AccessToken for all other operations.</summary>
    /// <example>AccessToken</example>
    [DefaultValue(AuthenticationMethod.AccessToken)]
    public AuthenticationMethod Authentication
    {
        get => authentication ?? AuthenticationMethod.AccessToken;
        set => authentication = value;
    }

    /// <summary>JWT access token used by all operations except GetAccessToken.</summary>
    /// <example>eyJhbGciOi...</example>
    [PasswordPropertyText]
    [DisplayFormat(DataFormatString = "Text")]
    [UIHint(nameof(Authentication), "", AuthenticationMethod.AccessToken)]
    public string AccessToken { get; set; } = string.Empty;

    /// <summary>OAuth client ID used by GetAccessToken.</summary>
    /// <example>client-id</example>
    [DisplayFormat(DataFormatString = "Text")]
    [UIHint(nameof(Authentication), "", AuthenticationMethod.ClientCredentials)]
    public string ClientId { get; set; } = string.Empty;

    /// <summary>OAuth client secret used by GetAccessToken.</summary>
    /// <example>client-secret</example>
    [PasswordPropertyText]
    [DisplayFormat(DataFormatString = "Text")]
    [UIHint(nameof(Authentication), "", AuthenticationMethod.ClientCredentials)]
    public string ClientSecret { get; set; } = string.Empty;

    internal void ValidateAuthentication(Operation operation)
    {
        // Existing callers without a selector use the operation's original authentication method.
        var expected = operation == Operation.GetAccessToken
            ? AuthenticationMethod.ClientCredentials
            : AuthenticationMethod.AccessToken;

        if (authentication.HasValue && authentication.Value != expected)
            throw new System.ArgumentException($"Select {expected} in Connection > Authentication for {operation}.");
    }
}
