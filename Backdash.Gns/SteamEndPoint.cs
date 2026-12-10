// SPDX-FileCopyrightText: Copyright 2025 Guyeon Yu <copyrat90@gmail.com>
// SPDX-License-Identifier: 0BSD

namespace Backdash.Gns;

using System;
using System.Diagnostics.CodeAnalysis;
using System.Net;
using System.Net.Sockets;
using GnsSharp;

/// <summary>
/// Provides a <see cref="GnsSharp.SteamNetworkingIdentity"/> endpoint.
/// </summary>
public class SteamEndPoint : EndPoint, IEquatable<SteamEndPoint>
{
    /// <summary>
    /// Initializes a new instance of the <see cref="SteamEndPoint"/> class.
    /// </summary>
    /// <param name="identity">Steam networking identity that represents the endpoint.</param>
    /// <param name="channel">
    /// Channel number used for <a href="https://partner.steamgames.com/doc/api/ISteamNetworkingMessages">Steam Networking Messages</a>.
    /// It must be the same channel used as the session port (<c>WithPort</c>):
    /// messages are always sent and received on the local session channel.
    /// </param>
    public SteamEndPoint(SteamNetworkingIdentity identity, int channel)
    {
        SteamNetworkingIdentityExtensions.ClearUnusedBytes(ref identity);
        Identity = identity;
        Channel = channel;
    }

    /// <inheritdoc/>
    public override AddressFamily AddressFamily => AddressFamily.Unspecified;

    /// <summary>
    /// Gets the internal <see cref="SteamNetworkingIdentity"/>.
    /// </summary>
    public SteamNetworkingIdentity Identity { get; }

    /// <summary>
    /// Gets the channel.
    /// </summary>
    public int Channel { get; }

    /// <summary>Tries to parse a string into a value.</summary>
    /// <param name="channel">Steam endpoint channel.</param>
    /// <param name="s">The string to parse, e.g. <c>steamid:76561198000000000</c>.</param>
    /// <param name="result">When this method returns, contains the result of successfully parsing <paramref name="s" /> or an undefined value on failure.</param>
    /// <returns>
    /// <see langword="true" /> if <paramref name="s" /> was successfully parsed; otherwise, <see langword="false" />.</returns>
    public static bool TryParse(
        int channel,
        [NotNullWhen(true)] string? s,
        [MaybeNullWhen(false)] out SteamEndPoint result)
    {
        SteamNetworkingIdentity identity = default;

        if (s is not null && identity.ParseString(s))
        {
            result = new SteamEndPoint(identity, channel);
            return true;
        }

        result = null;
        return false;
    }

    /// <summary>Parses a string into a value.</summary>
    /// <param name="channel">Steam endpoint channel.</param>
    /// <param name="s">The string to parse, e.g. <c>steamid:76561198000000000</c>.</param>
    /// <returns>The result of parsing <paramref name="s" />.</returns>
    /// <exception cref="FormatException"><paramref name="s"/> is not a valid Steam networking identity.</exception>
    public static SteamEndPoint Parse(int channel, string s)
    {
        if (!TryParse(channel, s, out var endPoint))
            throw new FormatException($"Invalid Steam endpoint: {s}");

        return endPoint;
    }

    /// <inheritdoc/>
    public override SocketAddress Serialize() => Identity.ToSocketAddress();

    /// <summary>
    /// Creates a <see cref="SteamEndPoint"/> from a <see cref="SocketAddress"/> holding a
    /// <see cref="SteamNetworkingIdentity"/>, using the <see cref="Channel"/> of this instance.
    /// </summary>
    /// <param name="socketAddress">Socket address containing a <see cref="SteamNetworkingIdentity"/>.</param>
    /// <returns>A new <see cref="SteamEndPoint"/>.</returns>
    public override EndPoint Create(SocketAddress socketAddress)
    {
        ArgumentNullException.ThrowIfNull(socketAddress);
        return new SteamEndPoint(socketAddress.AsSteamNetworkingIdentity(), Channel);
    }

    /// <inheritdoc/>
    public bool Equals(SteamEndPoint? other) =>
        other is not null
        && Channel == other.Channel
        && SteamNetworkingIdentityComparer.Instance.Equals(Identity, other.Identity);

    /// <inheritdoc/>
    public override bool Equals(object? obj) => obj is SteamEndPoint other && Equals(other);

    /// <inheritdoc/>
    public override int GetHashCode() =>
        HashCode.Combine(SteamNetworkingIdentityComparer.Instance.GetHashCode(Identity), Channel);

    /// <inheritdoc/>
    public override string ToString() => $"{SteamNetworkingIdentityExtensions.Format(Identity)}:ch{Channel}";
}
