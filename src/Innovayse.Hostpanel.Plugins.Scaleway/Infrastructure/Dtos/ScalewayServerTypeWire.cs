using System.Text.Json.Serialization;

namespace Innovayse.Hostpanel.Plugins.Scaleway.Infrastructure.Dtos;

/// <summary>
/// One server type of a zone, with the members the plugin reads.
/// </summary>
/// <param name="Ncpus">The number of virtual processors.</param>
/// <param name="Ram">The memory in bytes.</param>
/// <param name="Arch">The processor architecture.</param>
/// <param name="EndOfService">Whether the type has reached its end of service.</param>
/// <param name="VolumesConstraint">The bounds of the local storage of the type.</param>
internal sealed record ScalewayServerTypeWire(
    [property: JsonPropertyName("ncpus")] int Ncpus,
    [property: JsonPropertyName("ram")] long Ram,
    [property: JsonPropertyName("arch")] string? Arch,
    [property: JsonPropertyName("end_of_service")] bool EndOfService,
    [property: JsonPropertyName("volumes_constraint")] ScalewayVolumeConstraintWire? VolumesConstraint);
