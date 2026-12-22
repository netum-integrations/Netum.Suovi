namespace Netum.Suovi.MessageRelay.Definitions;

/// <summary>Credentials used by the selected Suovi operation.</summary>
public enum AuthenticationMethod
{
    /// <summary>Use a bearer token for Message Relay requests.</summary>
    AccessToken,

    /// <summary>Use a client ID and secret to obtain an access token.</summary>
    ClientCredentials,
}
