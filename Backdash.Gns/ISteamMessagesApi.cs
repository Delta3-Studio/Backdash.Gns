// SPDX-FileCopyrightText: Copyright 2025 Guyeon Yu <copyrat90@gmail.com>
// SPDX-License-Identifier: 0BSD

namespace Backdash.Gns;

using GnsSharp;

/// <summary>
/// The subset of <see cref="ISteamNetworkingMessages"/> used by Backdash.Gns.
/// </summary>
/// <remarks>
/// <see cref="ISteamNetworkingMessages"/> is not mockable (non-virtual native calls),
/// so this seam lets the socket and the plugin be tested without a running Steam client.
/// </remarks>
interface ISteamMessagesApi
{
    /// <inheritdoc cref="ISteamNetworkingMessages.SendMessageToUser"/>
    EResult SendMessageToUser(
        in SteamNetworkingIdentity identityRemote,
        ReadOnlySpan<byte> data,
        ESteamNetworkingSendType sendFlags,
        int remoteChannel);

    /// <inheritdoc cref="ISteamNetworkingMessages.ReceiveMessagesOnChannel"/>
    int ReceiveMessagesOnChannel(int localChannel, Span<nint> outMessages);

    /// <inheritdoc cref="SteamNetworkingMessage_t.Release"/>
    void ReleaseMessage(nint message);

    /// <inheritdoc cref="ISteamNetworkingMessages.CloseChannelWithUser"/>
    bool CloseChannelWithUser(in SteamNetworkingIdentity identityRemote, int localChannel);
}

/// <summary>
/// <see cref="ISteamMessagesApi"/> implemented with GnsSharp.
/// </summary>
/// <param name="messages">Steam networking messages interface.</param>
sealed class SteamMessagesApi(ISteamNetworkingMessages messages) : ISteamMessagesApi
{
    /// <summary>
    /// Gets the API for <see cref="ISteamNetworkingMessages.User"/>, or <see langword="null"/> if Steam is not initialized.
    /// </summary>
    public static ISteamMessagesApi? User =>
        ISteamNetworkingMessages.User is { } user ? new SteamMessagesApi(user) : null;

    /// <inheritdoc/>
    public EResult SendMessageToUser(
        in SteamNetworkingIdentity identityRemote,
        ReadOnlySpan<byte> data,
        ESteamNetworkingSendType sendFlags,
        int remoteChannel) =>
        messages.SendMessageToUser(identityRemote, data, sendFlags, remoteChannel);

    /// <inheritdoc/>
    public int ReceiveMessagesOnChannel(int localChannel, Span<nint> outMessages) =>
        messages.ReceiveMessagesOnChannel(localChannel, outMessages);

    /// <inheritdoc/>
    public void ReleaseMessage(nint message) => SteamNetworkingMessage_t.Release(message);

    /// <inheritdoc/>
    public bool CloseChannelWithUser(in SteamNetworkingIdentity identityRemote, int localChannel)
    {
        var identity = identityRemote;
        return messages.CloseChannelWithUser(identity, localChannel);
    }
}
