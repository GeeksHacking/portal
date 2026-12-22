using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using GeeksHackingPortal.Api.Data;
using GeeksHackingPortal.Tests.Data;
using GeeksHackingPortal.Tests.Models;
using Microsoft.EntityFrameworkCore;
using OpenIddict.Abstractions;
using static OpenIddict.Abstractions.OpenIddictConstants;

namespace GeeksHackingPortal.Tests.Endpoints.Nfc;

public class NfcOwnershipTests
{
    private const string ClientId = "geekykey-service";
    private const string Scope = "nfc.ownership";
    private static readonly string Secret = Guid.NewGuid().ToString("N");

    [Before(Class)]
    public static async Task RegisterClients()
    {
        var connection = await GlobalHooks.App!.GetConnectionStringAsync("openiddict");
        var services = new ServiceCollection();
        services.AddLogging();
        services.AddDbContext<OpenIddictDbContext>(options =>
            options.UseMySql(connection, new MySqlServerVersion(new Version(8, 4, 6))).UseOpenIddict());
        services.AddOpenIddict().AddCore(options =>
            options.UseEntityFrameworkCore().UseDbContext<OpenIddictDbContext>());
        await using var provider = services.BuildServiceProvider();
        await using var scope = provider.CreateAsyncScope();
        var applications = scope.ServiceProvider.GetRequiredService<IOpenIddictApplicationManager>();
        foreach (var client in new[] { ClientId, "unrelated-service" })
        {
            await applications.CreateAsync(new OpenIddictApplicationDescriptor
            {
                ClientId = client,
                ClientSecret = Secret,
                ClientType = ClientTypes.Confidential,
                Permissions =
                {
                    Permissions.Endpoints.Token,
                    Permissions.GrantTypes.ClientCredentials,
                    Permissions.Prefixes.Scope + Scope,
                },
            });
        }
    }

    [ClassDataSource<HttpClientDataClass>]
    public required HttpClientDataClass Client { get; init; }

    private async Task<HttpClient> Machine(string clientId = ClientId, string scope = Scope)
    {
        var http = Client.HttpClient;
        var response = await http.PostAsync("/connect/token", new FormUrlEncodedContent(new Dictionary<string, string>
        {
            ["client_id"] = clientId,
            ["client_secret"] = Secret,
            ["grant_type"] = "client_credentials",
            ["scope"] = scope,
        }));
        response.EnsureSuccessStatusCode();
        var json = await response.Content.ReadFromJsonAsync<JsonElement>();
        http.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", json.GetProperty("access_token").GetString());
        return http;
    }

    private static async Task<Guid> UserId()
    {
        var id = Random.Shared.NextInt64(100000, int.MaxValue);
        await using var user = new AuthenticatedHttpClientDataClass
        {
            GitHubId = id,
            GitHubLogin = $"nfc-{id}",
            Email = $"nfc-{id}@example.com",
        };
        await user.InitializeAsync();
        return (await user.HttpClient.GetFromJsonAsync<WhoAmIResponse>("/auth/whoami"))!.Id;
    }

    private static string Uid() => Guid.NewGuid().ToString("N")[..14].ToUpperInvariant();

    private static async Task<JsonElement> Post(HttpClient http, string path, object body)
    {
        var response = await http.PostAsJsonAsync("/nfc/v1/" + path, body);
        response.EnsureSuccessStatusCode();
        await Assert.That(response.Headers.CacheControl?.NoStore ?? false).IsTrue();
        return await response.Content.ReadFromJsonAsync<JsonElement>();
    }

    [Test]
    public async Task RequiresScopedMachineToken()
    {
        await using var cookie = new AuthenticatedHttpClientDataClass();
        await cookie.InitializeAsync();
        static async Task AssertDenied(HttpClient http)
        {
            var id = Guid.NewGuid();
            var uid = Uid();
            var responses = new[]
            {
                await http.PostAsJsonAsync("/nfc/v1/owners", new { uids = new[] { uid } }),
                await http.PostAsJsonAsync($"/nfc/v1/tokens/{uid}/claim", new { user_id = id }),
                await http.PostAsJsonAsync($"/nfc/v1/tokens/{uid}/release", new { owner_id = id }),
                await http.GetAsync($"/nfc/v1/users/{id}/tokens"),
            };
            foreach (var response in responses)
                await Assert.That(response.StatusCode).IsEqualTo(HttpStatusCode.Unauthorized);
        }

        await AssertDenied(Client.HttpClient);
        await AssertDenied(cookie.HttpClient);
        foreach (var (client, scope) in new[] { ("unrelated-service", Scope), (ClientId, "") })
        {
            await AssertDenied(await Machine(client, scope));
        }

        var machine = await Machine();
        var who = await machine.GetAsync("/auth/whoami");
        await Assert.That(who.StatusCode).IsEqualTo(HttpStatusCode.Unauthorized);
    }

    [Test]
    public async Task ConcurrentClaimsAndConditionalRelease()
    {
        var http = await Machine();
        var uid = Uid();
        var users = new[] { await UserId(), await UserId() };
        var results = await Task.WhenAll(Enumerable.Range(0, 8).Select(i =>
            Post(http, $"tokens/{uid}/claim", new { user_id = users[i % 2] })));
        var winner = Array.FindIndex(results, r => r.GetProperty("result").GetString() == "claimed");
        await Assert.That(winner).IsGreaterThanOrEqualTo(0);
        var time = results[winner].GetProperty("claimed_at").GetString();
        await Assert.That(time!).EndsWith("Z");
        for (var i = 0; i < results.Length; i++)
        {
            var ours = i % 2 == winner % 2;
            await Assert.That(results[i].GetProperty("result").GetString())
                .IsEqualTo(i == winner ? "claimed" : ours ? "already_yours" : "taken");
            await Assert.That(results[i].GetProperty("claimed_at").GetString()).IsEqualTo(ours ? time : null);
        }

        var owner = users[winner % 2];
        var other = users[1 - winner % 2];
        var batch = await Post(http, "owners", new { uids = new[] { uid, uid, Uid() } });
        var row = batch.GetProperty("owners").EnumerateArray().Single();
        await Assert.That(row.GetProperty("uid").GetString()).IsEqualTo(uid);
        await Assert.That(row.GetProperty("user_id").GetGuid()).IsEqualTo(owner);
        var second = Uid();
        await Post(http, $"tokens/{second}/claim", new { user_id = owner });
        var list = await http.GetFromJsonAsync<JsonElement>($"/nfc/v1/users/{owner}/tokens");
        var tokens = list.GetProperty("tokens");
        await Assert.That(tokens.GetArrayLength()).IsEqualTo(2);
        await Assert.That(tokens[0].GetProperty("claimed_at").GetString()).IsEqualTo(time);
        await Assert.That(tokens[1].GetProperty("uid").GetString()).IsEqualTo(second);

        async Task<string?> Release(Guid ownerId) =>
            (await Post(http, $"tokens/{uid}/release", new { owner_id = ownerId })).GetProperty("result").GetString();
        await Assert.That(await Release(other)).IsEqualTo("not_owner");
        var releases = await Task.WhenAll(Release(owner), Release(owner));
        await Assert.That(releases.Count(r => r == "released")).IsEqualTo(1);
        await Assert.That(releases.Count(r => r == "not_owner")).IsEqualTo(1);
        var released = await Post(http, "owners", new { uids = new[] { uid } });
        await Assert.That(released.GetProperty("owners").GetArrayLength()).IsEqualTo(0);
        await Post(http, $"tokens/{uid}/claim", new { user_id = other });
        await Assert.That(await Release(owner)).IsEqualTo("not_owner");
        var reassigned = await Post(http, "owners", new { uids = new[] { uid } });
        await Assert.That(reassigned.GetProperty("owners")[0].GetProperty("user_id").GetGuid()).IsEqualTo(other);
        var response = await http.GetAsync($"/nfc/v1/users/{other}/tokens");
        response.EnsureSuccessStatusCode();
        await Assert.That(response.Headers.CacheControl?.NoStore ?? false).IsTrue();
        var remaining = await response.Content.ReadFromJsonAsync<JsonElement>();
        await Assert.That(remaining.GetProperty("tokens").EnumerateArray().Single().GetProperty("uid").GetString()).IsEqualTo(uid);
    }

    [Test]
    public async Task ValidatesWholeBatchAndPortalIdentity()
    {
        var http = await Machine();
        var empty = await Post(http, "owners", new { uids = Array.Empty<string>() });
        await Assert.That(empty.GetProperty("owners").GetArrayLength()).IsEqualTo(0);
        var uids = Enumerable.Range(0, 500).Select(_ => Uid()).ToArray();
        var batch = await Post(http, "owners", new { uids });
        await Assert.That(batch.GetProperty("owners").GetArrayLength()).IsEqualTo(0);
        foreach (var invalid in new[] { "abcd1234", "1234567", "123456789", "0000000000000000000000", "ABCDEF0G" })
        {
            var response = await http.PostAsJsonAsync("/nfc/v1/owners", new { uids = new[] { Uid(), invalid } });
            await Assert.That(response.StatusCode).IsEqualTo(HttpStatusCode.BadRequest);
        }
        var oversized = await http.PostAsJsonAsync("/nfc/v1/owners", new { uids = uids.Append(uids[0]) });
        await Assert.That(oversized.StatusCode).IsEqualTo(HttpStatusCode.BadRequest);
        var unknown = await http.PostAsJsonAsync($"/nfc/v1/tokens/{Uid()}/claim", new { user_id = Guid.NewGuid() });
        await Assert.That(unknown.StatusCode).IsEqualTo(HttpStatusCode.NotFound);
    }
}
