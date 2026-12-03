using Hostpanel.Sdk.Plugins.Provisioning;
using Hostpanel.Sdk.Plugins.Store;
using Hostpanel.Sdk.Plugins.VirtualServers;
using Innovayse.Hostpanel.Plugins.Scaleway.Application;
using Innovayse.Hostpanel.Plugins.Scaleway.Domain;
using Innovayse.Hostpanel.Plugins.Scaleway.Domain.Enums;
using Microsoft.Extensions.Configuration;

namespace Innovayse.Hostpanel.Plugins.Scaleway.Tests.Support;

/// <summary>
/// The provider wired the way the host wires it, with the real classes and only the outside faked: a fake Scaleway
/// behind a fake transport, a recording logger and a clock whose pauses take no time. It is the one place a provider is
/// built in the tests, and it also builds the contexts the tests send. The host name is the real one of the API, as the
/// plugin sends nothing anywhere else; the fake platform answers in its place.
/// </summary>
internal sealed class ProviderHarness
{
    /// <summary>
    /// The root password every sample create asks for; synthetic. Scaleway cannot apply it.
    /// </summary>
    public const string SamplePassword = "Sample-pass-9154";

    /// <summary>
    /// A synthetic SSH public key in OpenSSH form, with a comment.
    /// </summary>
    public const string SampleKey =
        "ssh-ed25519 AAAAC3NzaC1lZDI1NTE5AAAAISampleKeyBodyOnlyForTests0123456789 owner@example.test";

    /// <summary>
    /// The host name of the saved server: the API's own, which the fake platform answers.
    /// </summary>
    public const string Host = "api.scaleway.com";

    /// <summary>
    /// The moment the clock starts at.
    /// </summary>
    public static readonly DateTimeOffset Now = new(2026, 11, 11, 9, 30, 0, TimeSpan.Zero);

    /// <summary>
    /// Initializes the harness with an empty project and the zone set.
    /// </summary>
    public ProviderHarness()
        : this(FakeScaleway.Zone)
    {
    }

    /// <summary>
    /// Initializes the harness with an empty project.
    /// </summary>
    /// <param name="zone">The value of the zone setting, or <see langword="null"/> to leave the setting out.</param>
    public ProviderHarness(string? zone)
    {
        Cloud = new FakeScaleway();
        Transport = new FakePanelTransport(Cloud);
        Log = new RecordingLogger<ScalewayProvisioningProvider>();
        Clock = new SteppingClock(Now);
        Store = new InMemoryPluginStore();
        var settings = new Dictionary<string, string?>();
        if (zone is not null)
        {
            settings["integration:scaleway:zone"] = zone;
        }

        Provider = new ScalewayProvisioningProvider(
            new ConfigurationBuilder().AddInMemoryCollection(settings).Build(),
            Log,
            Transport,
            Store,
            Clock);
    }

    /// <summary>
    /// Gets the fake Scaleway.
    /// </summary>
    public FakeScaleway Cloud { get; }

    /// <summary>
    /// Gets the fake transport.
    /// </summary>
    public FakePanelTransport Transport { get; }

    /// <summary>
    /// Gets the logger the provider writes to.
    /// </summary>
    public RecordingLogger<ScalewayProvisioningProvider> Log { get; }

    /// <summary>
    /// Gets the plugin store the provider keeps its marks in.
    /// </summary>
    public InMemoryPluginStore Store { get; }

    /// <summary>
    /// Gets the clock, which counts the pauses and shows how long the plugin waited.
    /// </summary>
    public SteppingClock Clock { get; }

    /// <summary>
    /// Gets the provider under test.
    /// </summary>
    public ScalewayProvisioningProvider Provider { get; }

    /// <summary>
    /// Builds the saved server of the fake, reached over HTTPS on the default port.
    /// </summary>
    /// <param name="key">The secret key to use; the fake accepts <see cref="FakeScaleway.SecretKey"/>.</param>
    /// <param name="project">The project id the operator entered.</param>
    /// <param name="useSsl">The server's SSL setting.</param>
    /// <returns>The server.</returns>
    public static PanelServerConnection Server(
        string? key = FakeScaleway.SecretKey,
        string? project = FakeScaleway.ProjectId,
        bool useSsl = true)
    {
        return new PanelServerConnection(7, "cloud-one", Host, null, null, useSsl, null, null, key, project);
    }

    /// <summary>
    /// Builds the service of a reference.
    /// </summary>
    /// <param name="reference">The server's reference, or <see langword="null"/> for a create.</param>
    /// <returns>The service.</returns>
    public static PanelService Service(string? reference)
    {
        return new PanelService(42, reference);
    }

    /// <summary>
    /// Writes the reference of a server as the host keeps it.
    /// </summary>
    /// <param name="server">The server.</param>
    /// <returns>The reference.</returns>
    public static string Reference(FakeServer server)
    {
        return FakeScaleway.Zone + "/" + server.Id;
    }

    /// <summary>
    /// Builds the context of an operation on one server.
    /// </summary>
    /// <param name="server">The server the context is for.</param>
    /// <returns>The context.</returns>
    public static PanelAccountContext On(FakeServer server)
    {
        return new PanelAccountContext(Server(), Service(Reference(server)));
    }

    /// <summary>
    /// Builds the context of an operation on a reference the platform does not hold.
    /// </summary>
    /// <returns>The context.</returns>
    public static PanelAccountContext OnUnknown()
    {
        return new PanelAccountContext(Server(), Service(FakeScaleway.Zone + "/99999999-0000-4000-8000-000000000000"));
    }

    /// <summary>
    /// Tells whether the provider has a mark set on a server, by reading the store the way the provider does.
    /// </summary>
    /// <param name="server">The server.</param>
    /// <param name="mark">The mark.</param>
    /// <returns><see langword="true"/> when the mark is set.</returns>
    public async Task<bool> IsMarkedAsync(FakeServer server, ScalewayMark mark)
    {
        return await Store.GetAsync(ScalewayMarkKeys.For(server.Id, mark), CancellationToken.None) is not null;
    }

    /// <summary>
    /// Sets a mark on a server, as if the provider had set it earlier.
    /// </summary>
    /// <param name="server">The server.</param>
    /// <param name="mark">The mark.</param>
    /// <returns>A task that completes when the mark is in the store.</returns>
    public Task MarkAsync(FakeServer server, ScalewayMark mark)
    {
        return Store.SetAsync(ScalewayMarkKeys.For(server.Id, mark), ScalewayMarkKeys.SetValue, CancellationToken.None);
    }

    /// <summary>
    /// Builds a create for the sample client.
    /// </summary>
    /// <param name="name">The server name the host chose.</param>
    /// <param name="plan">The server type.</param>
    /// <param name="image">The image id.</param>
    /// <param name="sshKey">An SSH public key; the sample key by default, <see langword="null"/> for none.</param>
    /// <returns>The context.</returns>
    public static VirtualServerCreateContext Create(
        string name = "web-0142",
        string plan = "DEV1-S",
        string image = FakeScaleway.UbuntuLocalImage,
        string? sshKey = SampleKey)
    {
        return new VirtualServerCreateContext(
            Server(),
            Service(null),
            new PanelClientRef("client-1", "owner@example.test", "Sample Client"),
            new PanelPackage(plan),
            image,
            name,
            SamplePassword,
            sshKey);
    }
}
