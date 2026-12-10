// SPDX-FileCopyrightText: Copyright 2025 Guyeon Yu <copyrat90@gmail.com>
// SPDX-License-Identifier: 0BSD

namespace Backdash.Gns;

using System.Runtime.InteropServices;
using GnsSharp;

/// <summary>
/// Compares <see cref="SteamNetworkingIdentity"/> values by their used bytes (type, size and data),
/// ignoring the unused bytes of the identity data.
/// </summary>
/// <remarks>
/// Same result as <see cref="SteamNetworkingIdentity.Equals(SteamNetworkingIdentity)"/>, but in managed code:
/// no native call per comparison, and it works before the Steam API is loaded.
/// </remarks>
public sealed class SteamNetworkingIdentityComparer : IEqualityComparer<SteamNetworkingIdentity>
{
    SteamNetworkingIdentityComparer()
    {
    }

    /// <summary>
    /// Gets the comparer instance.
    /// </summary>
    public static SteamNetworkingIdentityComparer Instance { get; } = new();

    /// <inheritdoc/>
    public bool Equals(SteamNetworkingIdentity x, SteamNetworkingIdentity y) =>
        UsedBytes(ref x).SequenceEqual(UsedBytes(ref y));

    /// <inheritdoc/>
    public int GetHashCode(SteamNetworkingIdentity obj)
    {
        var hash = default(HashCode);
        hash.AddBytes(UsedBytes(ref obj));
        return hash.ToHashCode();
    }

    /// <summary>
    /// Gets the type, size and the used part of the identity data.
    /// </summary>
    static ReadOnlySpan<byte> UsedBytes(ref SteamNetworkingIdentity identity)
    {
        var bytes = MemoryMarshal.AsBytes(MemoryMarshal.CreateSpan(ref identity, 1));
        return bytes[..SteamNetworkingIdentityExtensions.UsedSize(in identity)];
    }
}
