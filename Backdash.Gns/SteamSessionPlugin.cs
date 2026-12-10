// SPDX-FileCopyrightText: Copyright 2025 Guyeon Yu <copyrat90@gmail.com>
// SPDX-License-Identifier: 0BSD

namespace Backdash.Gns;

using System;
using System.Collections.Generic;
using System.Net;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using System.Threading;
using Backdash;
using Backdash.Options;
using GnsSharp;

/// <summary>
/// Plugin to manage the lifecycle of the <a href="https://partner.steamgames.com/doc/api/ISteamNetworkingMessages#functions_manage_sessions">Steam Networking Messages sessions</a>.
/// </summary>
/// <remarks>
/// <para>
/// While a session is running, incoming Steam message session requests from the session endpoints are
/// accepted automatically, through the global <c>MessagesSessionRequest</c> callback.
/// If the game already installed its own callback, it is left untouched and the game is responsible for
/// accepting the requests (sending a message to a peer also accepts its session implicitly).
/// </para>
/// <para>
/// When an endpoint is closed, only the session channel is closed (<c>CloseChannelWithUser</c>), so other
/// channels the game uses with the same user (lobby, chat, etc.) keep working.
/// </para>
/// </remarks>
public sealed class SteamSessionPlugin : INetcodePlugin
{
    // Guards every static and instance state below: the session request callback runs on the
    // thread calling RunCallbacks(), which may not be the game thread.
    static readonly Lock stateLock = new();
    static readonly List<SteamSessionPlugin> activePlugins = [];
    static bool callbackInstalled;

    readonly Dictionary<SteamNetworkingIdentity, int> endpoints = new(SteamNetworkingIdentityComparer.Instance);
    readonly HashSet<SteamNetworkingIdentity> channelsToClose = new(SteamNetworkingIdentityComparer.Instance);
    readonly Func<ISteamMessagesApi?> getMessagesApi;
    bool active;
    bool disposed;

    /// <summary>
    /// Initializes a new instance of the <see cref="SteamSessionPlugin"/> class.
    /// </summary>
    /// <param name="autoAcceptSessions">
    /// Whether to accept the Steam message session requests from the session endpoints automatically.
    /// </param>
    public SteamSessionPlugin(bool autoAcceptSessions = true)
        : this(autoAcceptSessions, static () => SteamMessagesApi.User)
    {
    }

    /// <summary>
    /// Initializes a new instance of the <see cref="SteamSessionPlugin"/> class.
    /// </summary>
    /// <param name="autoAcceptSessions">Whether to accept the session requests automatically.</param>
    /// <param name="getMessagesApi">Gets the Steam messages API, or <see langword="null"/> when Steam is not running.</param>
    internal SteamSessionPlugin(bool autoAcceptSessions, Func<ISteamMessagesApi?> getMessagesApi)
    {
        AutoAcceptSessions = autoAcceptSessions;
        this.getMessagesApi = getMessagesApi;
    }

    /// <summary>
    /// Gets a value indicating whether the plugin accepts the session requests from the endpoints automatically.
    /// </summary>
    public bool AutoAcceptSessions { get; }

    /// <summary>
    /// Gets a value indicating whether this plugin is currently accepting session requests.
    /// It is <see langword="false"/> when another <c>MessagesSessionRequest</c> callback was already installed.
    /// </summary>
    public bool IsAcceptingSessions
    {
        get
        {
            lock (stateLock)
                return active && callbackInstalled;
        }
    }

    /// <summary>
    /// Gets the local Steam Networking Messages channel, which is the session port.
    /// </summary>
    public int? Channel { get; private set; }

    /// <inheritdoc/>
    public void OnSessionStart(INetcodeSession session)
    {
        Channel = session.LocalPort;
        ThrowIfSteamInterfacesNull();

        if (AutoAcceptSessions)
            Activate();
    }

    /// <inheritdoc/>
    public void OnSessionClose(INetcodeSession session) => Deactivate();

    /// <inheritdoc/>
    public void OnEndpointAdded(INetcodeSession session, EndPoint endPoint, NetcodePlayer player)
    {
        var steamEndPoint = AsSteamEndPoint(endPoint);
        var channel = Channel = session.LocalPort;

        lock (stateLock)
        {
            ref var count = ref CollectionsMarshal.GetValueRefOrAddDefault(
                endpoints, steamEndPoint.Identity, out _);
            count++;
            channelsToClose.Remove(steamEndPoint.Identity);
        }

        if (steamEndPoint.Channel != channel)
            throw new ArgumentException(
                $"{steamEndPoint} uses channel {steamEndPoint.Channel}, but the session channel (port) is {channel}. " +
                "Steam messages are always sent and received on the session channel: " +
                "use the same value on SteamEndPoint and WithPort.",
                nameof(endPoint));
    }

    /// <inheritdoc/>
    public void OnEndpointClosed(INetcodeSession session, EndPoint endPoint, NetcodePlayer player)
    {
        var steamEndPoint = AsSteamEndPoint(endPoint);

        lock (stateLock)
        {
            if (!endpoints.TryGetValue(steamEndPoint.Identity, out var count))
                return;

            if (count > 1)
            {
                endpoints[steamEndPoint.Identity] = count - 1;
                return;
            }

            endpoints.Remove(steamEndPoint.Identity);

            // The channel is closed on Dispose, after the session stops sending
            // (closing it now would be reopened by the remaining messages being flushed).
            channelsToClose.Add(steamEndPoint.Identity);
        }
    }

    /// <inheritdoc/>
    public void Dispose()
    {
        SteamNetworkingIdentity[] identities;

        lock (stateLock)
        {
            if (disposed)
                return;

            disposed = true;
            Deactivate();

            identities = [.. channelsToClose, .. endpoints.Keys];
            channelsToClose.Clear();
            endpoints.Clear();
        }

        if (Channel is not { } channel || getMessagesApi() is not { } steamNetMsgs)
            return;

        foreach (var identity in identities)
            steamNetMsgs.CloseChannelWithUser(in identity, channel);
    }

    /// <summary>
    /// Checks if a session request from <paramref name="identity"/> must be accepted:
    /// it is an endpoint of an active plugin.
    /// </summary>
    /// <param name="identity">The identity requesting a session.</param>
    /// <returns><see langword="true"/> if the session must be accepted.</returns>
    internal static bool ShouldAccept(SteamNetworkingIdentity identity)
    {
        lock (stateLock)
            return activePlugins.Exists(plugin => plugin.endpoints.ContainsKey(identity));
    }

    /// <summary>
    /// Starts accepting the session requests of this plugin endpoints, installing the global callback if possible.
    /// </summary>
    internal void Activate()
    {
        lock (stateLock)
        {
            ObjectDisposedException.ThrowIf(disposed, this);
            if (active)
                return;

            InstallCallbackIfFree();
            activePlugins.Add(this);
            active = true;
        }
    }

    static SteamEndPoint AsSteamEndPoint(EndPoint endPoint) =>
        endPoint as SteamEndPoint
        ?? throw new ArgumentException($"endpoint was not a {nameof(SteamEndPoint)}: {endPoint}", nameof(endPoint));

    static void ThrowIfSteamInterfacesNull()
    {
        if (ISteamNetworkingUtils.User is null)
            throw new InvalidOperationException(
                "ISteamNetworkingUtils.User is null. Call SteamAPI.Init() or SteamAPI.InitEx() beforehand.");

        if (ISteamNetworkingMessages.User is null)
            throw new InvalidOperationException(
                "ISteamNetworkingMessages.User is null. Call SteamAPI.Init() or SteamAPI.InitEx() beforehand.");
    }

    /// <summary>
    /// Installs <see cref="OnMessagesSessionRequest"/> as the global callback, unless the game already has one.
    /// Must be called holding <see cref="stateLock"/>.
    /// </summary>
    static unsafe void InstallCallbackIfFree()
    {
        if (callbackInstalled || ISteamNetworkingUtils.User is not { } utils)
            return;

        // Another callback is registered by the game: do not overwrite it.
        var current = ReadCurrentCallback(utils);
        if (current != nint.Zero && current != GetOwnCallbackPointer())
            return;

        delegate* unmanaged[Cdecl]<SteamNetworkingMessagesSessionRequest_t*, void> callback = &OnMessagesSessionRequest;
        callbackInstalled = utils.SetGlobalCallback_MessagesSessionRequest(callback);
    }

    /// <summary>
    /// Removes <see cref="OnMessagesSessionRequest"/> from the global callback, if it is still the installed one.
    /// Must be called holding <see cref="stateLock"/>.
    /// </summary>
    static unsafe void UninstallCallback()
    {
        if (!callbackInstalled)
            return;

        callbackInstalled = false;

        // Replaced by someone else in the meantime: keep theirs.
        if (ISteamNetworkingUtils.User is not { } utils || ReadCurrentCallback(utils) != GetOwnCallbackPointer())
            return;

        delegate* unmanaged[Cdecl]<SteamNetworkingMessagesSessionRequest_t*, void> nullCallback = null;
        utils.SetGlobalCallback_MessagesSessionRequest(nullCallback);
    }

    static unsafe nint GetOwnCallbackPointer()
    {
        delegate* unmanaged[Cdecl]<SteamNetworkingMessagesSessionRequest_t*, void> callback = &OnMessagesSessionRequest;
        return (nint)callback;
    }

    static unsafe nint ReadCurrentCallback(ISteamNetworkingUtils utils)
    {
        nint callbackPtr = 0;
        var callbackPtrSize = (ulong)sizeof(nint);
        Span<byte> callbackPtrSpan = new(&callbackPtr, sizeof(nint));

        var result = utils.GetConfigValue(
            ESteamNetworkingConfigValue.Callback_MessagesSessionRequest,
            ESteamNetworkingConfigScope.Global,
            nint.Zero,
            callbackPtrSpan,
            ref callbackPtrSize);

        return result is ESteamNetworkingGetConfigValueResult.OK or ESteamNetworkingGetConfigValueResult.OKInherited
            ? callbackPtr
            : nint.Zero;
    }

    [UnmanagedCallersOnly(CallConvs = [typeof(CallConvCdecl)])]
    static unsafe void OnMessagesSessionRequest(SteamNetworkingMessagesSessionRequest_t* request)
    {
        // Exceptions must never cross the native boundary.
        try
        {
            var identity = request->IdentityRemote;
            if (ShouldAccept(identity))
                ISteamNetworkingMessages.User?.AcceptSessionWithUser(identity);
        }
        catch
        {
            // ignored: an unknown request is simply not accepted
        }
    }

    void Deactivate()
    {
        lock (stateLock)
        {
            if (!active)
                return;

            active = false;
            activePlugins.Remove(this);

            if (activePlugins.Count is 0)
                UninstallCallback();
        }
    }
}
