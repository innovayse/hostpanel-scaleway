using Innovayse.Hostpanel.Plugins.Scaleway.Domain;
using Innovayse.Hostpanel.Plugins.Scaleway.Domain.Enums;
using Innovayse.Hostpanel.Plugins.Scaleway.Domain.Exceptions;
using Innovayse.Hostpanel.Plugins.Scaleway.Infrastructure.Dtos;

namespace Innovayse.Hostpanel.Plugins.Scaleway.Infrastructure;

/// <summary>
/// Turns the platform's JSON shapes into the plugin's own types. An id that is not a canonical UUID is not taken for
/// one: the answer is thrown, so nothing the platform did not mean can reach a path or the host.
/// </summary>
internal static class ScalewayWireMapper
{
    /// <summary>
    /// The family word of an IPv4 address.
    /// </summary>
    private const string Ipv4Family = "inet";

    /// <summary>
    /// The family word of an IPv6 address.
    /// </summary>
    private const string Ipv6Family = "inet6";

    /// <summary>
    /// The state word of an image that can be installed.
    /// </summary>
    private const string AvailableImage = "available";

    /// <summary>
    /// The capacity word of a server type the zone has plenty of.
    /// </summary>
    private const string Available = "available";

    /// <summary>
    /// The capacity word of a server type the zone has little of, but some.
    /// </summary>
    private const string Scarce = "scarce";

    /// <summary>
    /// Maps a server.
    /// </summary>
    /// <param name="wire">The server as the platform answered it.</param>
    /// <param name="zone">The zone the server was read from.</param>
    /// <returns>The server.</returns>
    /// <exception cref="ScalewayApiException">The answer has no valid id, name or type.</exception>
    public static ScalewayServer ToServer(ScalewayServerWire? wire, string zone)
    {
        if (wire is null || !ScalewayIds.IsValid(wire.Id))
        {
            throw Unexpected("the server has no valid id");
        }

        if (string.IsNullOrEmpty(wire.Name) || string.IsNullOrEmpty(wire.CommercialType))
        {
            throw Unexpected("the server has no name or type");
        }

        var addresses = wire.PublicIps ?? [];
        return new ScalewayServer(
            new ScalewayServerRef(zone, wire.Id),
            wire.Name,
            wire.CommercialType,
            ScalewayServerStates.Parse(wire.State),
            wire.Tags ?? [],
            addresses.FirstOrDefault(ip => ip.Family == Ipv4Family && !string.IsNullOrEmpty(ip.Address))?.Address,
            addresses.FirstOrDefault(ip => ip.Family == Ipv6Family && !string.IsNullOrEmpty(ip.Address))?.Address,
            ToVolumes(wire.Volumes));
    }

    /// <summary>
    /// Maps a server type when the zone offers it.
    /// </summary>
    /// <param name="name">The type name.</param>
    /// <param name="wire">The type as the platform answered it.</param>
    /// <param name="capacity">The capacity of every type of the zone, by name.</param>
    /// <returns>
    /// The plan, or <see langword="null"/> for a type at its end of service, in shortage, or without a capacity entry.
    /// </returns>
    public static ScalewayPlan? ToPlan(
        string name,
        ScalewayServerTypeWire wire,
        IReadOnlyDictionary<string, string?> capacity)
    {
        var offered = capacity.TryGetValue(name, out var word) && word is Available or Scarce;
        if (wire.EndOfService || !offered || string.IsNullOrEmpty(wire.Arch))
        {
            return null;
        }

        var localDisk = wire.VolumesConstraint is { MaxSize: > 0 } constraint ? constraint.MaxSize : (long?)null;
        return new ScalewayPlan(name, wire.Ncpus, wire.Ram, localDisk, wire.Arch);
    }

    /// <summary>
    /// Maps an image.
    /// </summary>
    /// <param name="wire">The image as the platform answered it.</param>
    /// <returns>The image.</returns>
    /// <exception cref="ScalewayApiException">The answer has no valid id or no name.</exception>
    public static ScalewayImage ToImage(ScalewayImageWire? wire)
    {
        if (wire is null || !ScalewayIds.IsValid(wire.Id) || string.IsNullOrEmpty(wire.Name))
        {
            throw Unexpected("the image has no valid id or name");
        }

        return new ScalewayImage(
            wire.Id,
            wire.Name,
            wire.Arch ?? string.Empty,
            wire.RootVolume?.VolumeType ?? string.Empty,
            wire.State == AvailableImage);
    }

    /// <summary>
    /// Maps the volumes of a server.
    /// </summary>
    /// <param name="volumes">The volumes as the platform answered them.</param>
    /// <returns>
    /// The volumes, or <see langword="null"/> when one has an id that is not a canonical UUID or a type the plugin
    /// cannot delete.
    /// </returns>
    private static IReadOnlyList<ScalewayVolume>? ToVolumes(Dictionary<string, ScalewayServerVolumeWire>? volumes)
    {
        var mapped = new List<ScalewayVolume>();
        foreach (var volume in (volumes ?? new()).Values)
        {
            var kind = ScalewayVolumes.KindOf(volume.VolumeType);
            if (kind is not { } known || !ScalewayIds.IsValid(volume.Id))
            {
                return null;
            }

            mapped.Add(new ScalewayVolume(volume.Id, known));
        }

        return mapped;
    }

    /// <summary>
    /// Builds the exception for an answer the plugin cannot read.
    /// </summary>
    /// <param name="problem">The short problem.</param>
    /// <returns>The exception.</returns>
    private static ScalewayApiException Unexpected(string problem)
    {
        return new ScalewayApiException(ScalewayApiFailureKind.Unexpected, problem);
    }
}
