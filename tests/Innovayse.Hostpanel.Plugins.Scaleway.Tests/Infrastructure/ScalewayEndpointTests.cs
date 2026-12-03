using Innovayse.Hostpanel.Plugins.Scaleway.Infrastructure.Configuration;
using Innovayse.Hostpanel.Plugins.Scaleway.Tests.Support;

namespace Innovayse.Hostpanel.Plugins.Scaleway.Tests.Infrastructure;

/// <summary>
/// The endpoint: the one address the secret key may go to, and the project it works in.
/// </summary>
public sealed class ScalewayEndpointTests
{
    /// <summary>
    /// A record of the API's host with SSL, a key and a project id gives an endpoint on HTTPS and port 443.
    /// </summary>
    [Fact]
    public void TryCreate_ServerWithSslKeyAndProject_UsesHttpsOnTheStandardPort()
    {
        var endpoint = ScalewayEndpoint.TryCreate(ProviderHarness.Server());

        Assert.NotNull(endpoint);
        Assert.Equal(new Uri("https://api.scaleway.com/"), endpoint.BaseAddress);
        Assert.Equal(FakeScaleway.ProjectId, endpoint.ProjectId);
    }

    /// <summary>
    /// The host name is compared without case, and the standard port may be named.
    /// </summary>
    [Fact]
    public void TryCreate_HostInUpperCaseWithPort443_IsTheApi()
    {
        var server = ProviderHarness.Server() with { Hostname = "API.SCALEWAY.COM", Port = 443 };

        Assert.NotNull(ScalewayEndpoint.TryCreate(server));
    }

    /// <summary>
    /// A record that names another host, another port or no SSL gets no endpoint, so the key never goes elsewhere.
    /// </summary>
    /// <param name="host">The host name.</param>
    /// <param name="port">The port.</param>
    /// <param name="useSsl">The SSL setting.</param>
    [Theory]
    [InlineData("api.example.test", null, true)]
    [InlineData("api.scaleway.com.example.test", null, true)]
    [InlineData("api.scaleway.com", 8443, true)]
    [InlineData("api.scaleway.com", null, false)]
    public void TryCreate_NotTheApi_IsNull(string host, int? port, bool useSsl)
    {
        var server = ProviderHarness.Server(useSsl: useSsl) with { Hostname = host, Port = port };

        Assert.Null(ScalewayEndpoint.TryCreate(server));
    }

    /// <summary>
    /// A key that is missing or would break a header gets no endpoint.
    /// </summary>
    /// <param name="key">The key.</param>
    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("key with space")]
    [InlineData("key\r\nX-Other: 1")]
    public void TryCreate_UnusableKey_IsNull(string? key)
    {
        Assert.Null(ScalewayEndpoint.TryCreate(ProviderHarness.Server(key: key)));
    }

    /// <summary>
    /// A project id that is missing or not a canonical UUID gets no endpoint.
    /// </summary>
    /// <param name="project">The project id.</param>
    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("my-project")]
    [InlineData("5F5F5F5F-6A6A-4B7B-8C8C-9D9D9D9D9D9D")]
    public void TryCreate_UnusableProject_IsNull(string? project)
    {
        Assert.Null(ScalewayEndpoint.TryCreate(ProviderHarness.Server(project: project)));
    }

    /// <summary>
    /// An address carries the path and the escaped query, and never the key.
    /// </summary>
    [Fact]
    public void Resolve_BuildsTheAddressWithAnEscapedQueryAndNoKey()
    {
        var endpoint = ScalewayEndpoint.TryCreate(ProviderHarness.Server())!;

        var address = endpoint.Resolve(
            "/instance/v1/zones/fr-par-1/servers",
            [new KeyValuePair<string, string>("name", "a b&c=d")]);

        Assert.Equal("/instance/v1/zones/fr-par-1/servers", address.AbsolutePath);
        Assert.Equal("?name=a%20b%26c%3Dd", address.Query);
        Assert.DoesNotContain(FakeScaleway.SecretKey, address.ToString(), StringComparison.Ordinal);
    }

    /// <summary>
    /// The description masks the key.
    /// </summary>
    [Fact]
    public void ToString_MasksTheKey()
    {
        var text = ScalewayEndpoint.TryCreate(ProviderHarness.Server())!.ToString();

        Assert.DoesNotContain(FakeScaleway.SecretKey, text, StringComparison.Ordinal);
        Assert.Contains("***", text, StringComparison.Ordinal);
    }
}
