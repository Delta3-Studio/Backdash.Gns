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
        var dataCapacity = bytes.Length - IdentityDataOffset;
        var usedSize = Math.Clamp(identity.Size, 0, dataCapacity);
        bytes[(IdentityDataOffset + usedSize)..].Clear();
    }
}
