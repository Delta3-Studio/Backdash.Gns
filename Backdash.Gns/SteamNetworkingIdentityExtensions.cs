// SPDX-FileCopyrightText: Copyright 2025 Guyeon Yu <copyrat90@gmail.com>
// SPDX-License-Identifier: 0BSD

namespace Backdash.Gns;

using System;
using System.Net;
using System.Net.Sockets;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using GnsSharp;

/// <summary>
/// <see cref="SteamNetworkingIdentity"/> related extensions.
/// </summary>
public static class SteamNetworkingIdentityExtensions
{
    /// <summary>
    /// Offset of the identity data union inside <see cref="SteamNetworkingIdentity"/>
    /// (after <see cref="SteamNetworkingIdentity.Type"/> and <see cref="SteamNetworkingIdentity.Size"/>).
    /// </summary>
    const int IdentityDataOffset = sizeof(int) * 2;

    /// <summary>
    /// Gets the size, in bytes, of a <see cref="SocketAddress"/> holding a <see cref="SteamNetworkingIdentity"/>.
    /// </summary>
    public static int SocketAddressSize => Unsafe.SizeOf<SteamNetworkingIdentity>();

    /// <summary>
    /// Converts <see cref="SteamNetworkingIdentity"/> to <see cref="SocketAddress"/>.
    /// </summary>
    /// <remarks>
    /// The unused bytes of the identity are zeroed, so two equal identities always produce
    /// byte-equal socket addresses.
    /// </remarks>
    /// <param name="identity">Steam Networking identity.</param>
    /// <returns><see cref="SocketAddress"/> containing <see cref="SteamNetworkingIdentity"/> internally.</returns>
    public static SocketAddress ToSocketAddress(this in SteamNetworkingIdentity identity)
    {
        var addr = new SocketAddress(AddressFamily.Unspecified, SocketAddressSize);
        addr.WriteSteamNetworkingIdentity(in identity);
        return addr;
    }

    /// <summary>
    /// Reinterprets <see cref="SocketAddress"/> as <see cref="SteamNetworkingIdentity"/>.
    /// </summary>
    /// <param name="addr">Socket address containing <see cref="SteamNetworkingIdentity"/> internally.</param>
    /// <returns>Reinterpreted <see cref="SteamNetworkingIdentity"/>.</returns>
    public static ref SteamNetworkingIdentity AsSteamNetworkingIdentity(this SocketAddress addr) =>
        ref MemoryMarshal.AsRef<SteamNetworkingIdentity>(addr.Buffer.Span);

    /// <summary>
    /// Writes a normalized copy of <paramref name="identity"/> into <paramref name="addr"/>.
    /// </summary>
    /// <param name="addr">Socket address with at least <see cref="SocketAddressSize"/> bytes.</param>
    /// <param name="identity">Identity to write.</param>
    internal static void WriteSteamNetworkingIdentity(this SocketAddress addr, in SteamNetworkingIdentity identity)
    {
        ref var target = ref addr.AsSteamNetworkingIdentity();
        target = identity;
        ClearUnusedBytes(ref target);
    }

    /// <summary>
    /// Zeroes the bytes of the identity data union that are past <see cref="SteamNetworkingIdentity.Size"/>.
    /// </summary>
    /// <remarks>
    /// <see cref="SocketAddress"/> equality compares raw bytes, while <see cref="SteamNetworkingIdentity"/>
    /// equality only considers the used bytes. Leftover garbage would make equal identities look different.
    /// </remarks>
    /// <param name="identity">Identity to normalize.</param>
    internal static void ClearUnusedBytes(ref SteamNetworkingIdentity identity)
    {
        var bytes = MemoryMarshal.AsBytes(MemoryMarshal.CreateSpan(ref identity, 1));
        bytes[UsedSize(in identity)..].Clear();
    }

    /// <summary>
    /// Gets the number of meaningful bytes of the identity: type, size and the used part of the identity data.
    /// </summary>
    /// <param name="identity">The identity.</param>
    /// <returns>The number of bytes from the start of the identity that are in use.</returns>
    internal static int UsedSize(in SteamNetworkingIdentity identity)
    {
        var dataCapacity = SocketAddressSize - IdentityDataOffset;
        return IdentityDataOffset + Math.Clamp(identity.Size, 0, dataCapacity);
    }

    /// <summary>
    /// Formats the identity like <c>SteamNetworkingIdentity::ToString</c>, without native calls for Steam IDs.
    /// </summary>
    /// <param name="identity">The identity.</param>
    /// <returns>The identity string, e.g. <c>steamid:76561198000000000</c>.</returns>
    internal static string Format(in SteamNetworkingIdentity identity)
    {
        if (identity.Type is ESteamNetworkingIdentityType.SteamID && identity.Size is sizeof(ulong))
        {
            var bytes = MemoryMarshal.AsBytes(MemoryMarshal.CreateReadOnlySpan(in identity, 1));
            return $"steamid:{MemoryMarshal.Read<ulong>(bytes[IdentityDataOffset..])}";
        }

        return identity.ToString();
    }
}
