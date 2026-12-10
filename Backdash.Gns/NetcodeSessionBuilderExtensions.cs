// SPDX-FileCopyrightText: Copyright 2025 Guyeon Yu <copyrat90@gmail.com>
// SPDX-License-Identifier: 0BSD

namespace Backdash.Gns;

using System;
using Backdash;

/// <summary>
/// <see cref="NetcodeSessionBuilder{TInput}"/> extensions.
/// </summary>
public static class NetcodeSessionBuilderExtensions
{
    /// <summary>
    /// <para>
    /// Use GameNetworkingSockets for communication.
    /// </para>
    /// <para>
    /// You can use this method for both the Steamworks SDK and the open-source standalone GameNetworkingSockets.
    /// </para>
    /// <para>
    /// The session port (<c>WithPort</c>) is used as the Steam Networking Messages channel, and must be
    /// set explicitly to the same value on every peer (port <c>0</c> would pick a random value).
    /// </para>
    /// </summary>
    /// <remarks>
    /// NOTE: Open-source standalone GameNetworkingSockets is <b>unsupported</b> at the moment.<br/>
    /// See <a href="https://github.com/nalchi-net/Backdash.Gns/issues/1">Backdash.Gns#1</a> for the reasons.
    /// </remarks>
    /// <typeparam name="TInput">Input type.</typeparam>
    /// <param name="builder">Session builder.</param>
    /// <param name="autoAcceptSessions">
    /// Whether to accept the Steam message session requests from the session endpoints automatically.
    /// See <see cref="SteamSessionPlugin"/>.
    /// </param>
    /// <param name="pollInterval">
    /// Maximum time to wait between Steam polls when no message is available.
    /// Defaults to <see cref="SteamSocket.DefaultPollInterval"/>.
    /// </param>
    /// <returns>The same session <paramref name="builder"/> passed in the parameter.</returns>
    public static NetcodeSessionBuilder<TInput> UseSteamNetworking<TInput>(
        this NetcodeSessionBuilder<TInput> builder,
        bool autoAcceptSessions = true,
        TimeSpan? pollInterval = null)
        where TInput : unmanaged
    {
        ArgumentNullException.ThrowIfNull(builder);
        SteamSessionPlugin plugin = new(autoAcceptSessions);

        return builder
            .WithSocketFactory(new SteamSocketFactory(pollInterval))
            .ConfigureProtocol(protocol =>
                protocol.ReceiveSocketAddressSize = SteamNetworkingIdentityExtensions.SocketAddressSize)
            .UsePlugin(plugin);
    }

    /// <inheritdoc cref="UseSteamNetworking{TInput}"/>
    [Obsolete("Use UseSteamNetworking instead.")]
    public static NetcodeSessionBuilder<TInput> UseGameNetworkingSockets<TInput>(
        this NetcodeSessionBuilder<TInput> builder,
        bool autoAcceptSessions = true,
        TimeSpan? pollInterval = null)
        where TInput : unmanaged =>
        builder.UseSteamNetworking(autoAcceptSessions, pollInterval);
}
