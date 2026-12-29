using ConsoleAppFramework;
using GeeksHackingPortal.Api.Endpoints.Nfc;
using OpenIddict.Abstractions;
using static OpenIddict.Abstractions.OpenIddictConstants;

namespace GeeksHackingPortal.DbMigrator.Commands.OpenIddict;

public class RegisterGeekyKeyCommand(IOpenIddictApplicationManager applications)
{
    /// <summary>Create the dedicated NFC client once. Never adopt an existing OAuth app.</summary>
    [Command("openiddict register-geekykey")]
    public async Task Register(CancellationToken cancellationToken = default)
    {
        var secret = Environment.GetEnvironmentVariable("GEEKYKEY_CLIENT_SECRET");
        if (string.IsNullOrWhiteSpace(secret) || secret.Length < 32)
            throw new InvalidOperationException("Supply GEEKYKEY_CLIENT_SECRET with at least 32 characters.");

        if (await applications.FindByClientIdAsync(NfcOwnership.ClientId, cancellationToken) is not null)
            throw new InvalidOperationException("Client ID already registered. Review it before proceeding.");

        await applications.CreateAsync(new OpenIddictApplicationDescriptor
        {
            ClientId = NfcOwnership.ClientId,
            ClientSecret = secret,
            ClientType = ClientTypes.Confidential,
            DisplayName = "GeekyKey ownership service",
            Permissions =
            {
                Permissions.Endpoints.Token,
                Permissions.GrantTypes.ClientCredentials,
                Permissions.Prefixes.Scope + NfcOwnership.Scope,
            },
        }, cancellationToken);
    }
}
