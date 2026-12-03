using Hostpanel.Sdk.Plugins.VirtualServers;

namespace Innovayse.Hostpanel.Plugins.Scaleway.Domain;

/// <summary>
/// A server type a zone offers, as far as the plugin needs it.
/// </summary>
/// <param name="Name">The commercial type, such as <c>DEV1-S</c>; the plan name the host sends back.</param>
/// <param name="CpuCores">The number of virtual processors.</param>
/// <param name="MemoryBytes">The memory in bytes.</param>
/// <param name="LocalDiskBytes">
/// The most local storage the type takes, or <see langword="null"/> for a type that uses Block Storage only, whose disk
/// size is not part of the type.
/// </param>
/// <param name="Arch">The processor architecture, such as <c>x86_64</c> or <c>arm64</c>.</param>
public sealed record ScalewayPlan(string Name, int CpuCores, long MemoryBytes, long? LocalDiskBytes, string Arch)
{
    /// <summary>
    /// Describes the plan the way the host lists it.
    /// </summary>
    /// <returns>The plan.</returns>
    public VirtualServerPlan ToVirtualServerPlan()
    {
        return new VirtualServerPlan(Name, CpuCores, MemoryBytes, LocalDiskBytes);
    }
}
