// SPDX-FileCopyrightText: Copyright 2025 Guyeon Yu <copyrat90@gmail.com>
// SPDX-License-Identifier: 0BSD

namespace Backdash.Gns;

using System;
using System.Net;
using System.Net.Sockets;
using System.Runtime.CompilerServices;
using System.Threading;
using System.Threading.Tasks;
using Backdash.Network.Client;
using GnsSharp;

/// <summary>
/// <a href="https://partner.steamgames.com/doc/api/ISteamNetworkingMessages">Steam Networking Messages</a> socket interface.
/// </summary>
/// <remarks>
/// Steam Networking Messages has no blocking/awaitable receive, so this socket polls Steam.
/// The session wakes the receiver on every frame through <see cref="Update"/>, and the receiver
/// also polls on its own every <see cref="PollInterval"/>, so it never busy-waits.
/// </remarks>
public sealed class SteamSocket : IPeerSocket
{
    /// <summary>
    /// Default value of <see cref="PollInterval"/>.
    /// </summary>
    public static readonly TimeSpan DefaultPollInterval = TimeSpan.FromMilliseconds(1);

    readonly ISteamMessagesApi steamNetMsgs;
    readonly int channel;

    // Not disposed on purpose: a receive may still be waiting on it while the socket is being disposed.
    // SemaphoreSlim only holds unmanaged resources when AvailableWaitHandle is used.
    readonly SemaphoreSlim receiveSignal = new(0, 1);

    long droppedReceivedMessages;
    long droppedSentMessages;
    volatile bool closed;

    /// <summary>
    /// Initializes a new instance of the <see cref="SteamSocket"/> class.
    /// </summary>
    /// <param name="channel">Channel number to use for <see cref="ISteamNetworkingMessages.SendMessageToUser"/>.</param>
    /// <param name="steamNetMsgs">Steam networking messages interface to use.</param>
    /// <param name="pollInterval">
    /// Maximum time to wait between Steam polls when no message is available.
    /// Defaults to <see cref="DefaultPollInterval"/>.
    /// </param>
    public SteamSocket(int channel, ISteamNetworkingMessages steamNetMsgs, TimeSpan? pollInterval = null)
        : this(
            channel,
            new SteamMessagesApi(steamNetMsgs ?? throw new ArgumentNullException(nameof(steamNetMsgs))),
            pollInterval)
    {
    }

    /// <summary>
    /// Initializes a new instance of the <see cref="SteamSocket"/> class.
    /// </summary>
    /// <param name="channel">Channel number.</param>
    /// <param name="steamNetMsgs">Steam networking messages API to use.</param>
    /// <param name="pollInterval">Maximum time to wait between Steam polls when no message is available.</param>
    internal SteamSocket(int channel, ISteamMessagesApi steamNetMsgs, TimeSpan? pollInterval = null)
    {
        ArgumentNullException.ThrowIfNull(steamNetMsgs);
        ArgumentOutOfRangeException.ThrowIfNegative(channel);

        var interval = pollInterval ?? DefaultPollInterval;
        ArgumentOutOfRangeException.ThrowIfLessThanOrEqual(interval, TimeSpan.Zero, nameof(pollInterval));

        this.channel = channel;
        this.steamNetMsgs = steamNetMsgs;
        PollInterval = interval;
    }

    /// <summary>
    /// Gets the channel number to use for <a href="https://partner.steamgames.com/doc/api/ISteamNetworkingMessages">Steam Networking Messages</a>.
    /// </summary>
    public int Port => channel;

    /// <inheritdoc cref="Socket.AddressFamily"/>
    public AddressFamily AddressFamily => AddressFamily.Unspecified;

    /// <summary>
    /// Gets the maximum time to wait between Steam polls when no message is available.
    /// </summary>
    public TimeSpan PollInterval { get; }

    /// <summary>
    /// Gets the number of received messages that were dropped because they did not fit in the receive buffer.
    /// </summary>
    public long DroppedReceivedMessages => Interlocked.Read(ref droppedReceivedMessages);

    /// <summary>
    /// Gets the number of messages that Steam refused to send for a transient reason
    /// (no connection yet, send queue full, etc.), and were dropped like a lost UDP datagram.
    /// </summary>
    public long DroppedSentMessages => Interlocked.Read(ref droppedSentMessages);

    /// <summary>
    /// Receives a datagram into the data buffer, and stores the endpoint.
    /// </summary>
    /// <param name="buffer">The buffer for the received data.</param>
    /// <param name="address">
    /// A <see cref="SocketAddress "/> instance that gets updated with the value of the remote peer
    /// when this method returns.
    /// The internal representation of <see cref="SocketAddress.Buffer"/> is <see cref="SteamNetworkingIdentity"/>.
    /// </param>
    /// <param name="cancellationToken">Cancellation token to cancel the operation.</param>
    /// <returns><see cref="ValueTask"/> containing receive task.</returns>
    [AsyncMethodBuilder(typeof(PoolingAsyncValueTaskMethodBuilder<>))]
    public async ValueTask<int> ReceiveFromAsync(
        Memory<byte> buffer, SocketAddress address, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(address);
        SpinWait spin = default;

        while (true)
        {
            cancellationToken.ThrowIfCancellationRequested();

            if (TryReceiveMessageOnChannel(buffer.Span, address, out var size))
                return size;

            // Spin briefly first: a message is likely to arrive soon while the game is running.
            if (!spin.NextSpinWillYield)
            {
                spin.SpinOnce();
                continue;
            }

            // Then wait to be woken by Update() (once per frame) or by the poll interval.
            await receiveSignal.WaitAsync(PollInterval, cancellationToken).ConfigureAwait(false);
        }
    }

    /// <summary>
    /// Receives a datagram into the data buffer, returning the <see cref="SteamEndPoint"/> of the sender.
    /// </summary>
    /// <param name="buffer">The buffer for the received data.</param>
    /// <param name="cancellationToken">Cancellation token to cancel the operation.</param>
    /// <returns>The received size and the remote <see cref="SteamEndPoint"/>.</returns>
    public async ValueTask<SocketReceiveFromResult> ReceiveAsync(
        Memory<byte> buffer, CancellationToken cancellationToken)
    {
        SocketAddress address = new(AddressFamily.Unspecified, SteamNetworkingIdentityExtensions.SocketAddressSize);
        var size = await ReceiveFromAsync(buffer, address, cancellationToken).ConfigureAwait(false);

        return new SocketReceiveFromResult
        {
            ReceivedBytes = size,
            RemoteEndPoint = new SteamEndPoint(address.AsSteamNetworkingIdentity(), channel),
        };
    }

    /// <summary>
    /// Sends data to the specified steam networking identity host.
    /// </summary>
    /// <param name="buffer">The buffer for the data to send.</param>
    /// <param name="socketAddress">
    /// The remote host to which to send the data.
    /// The internal representation of <see cref="SocketAddress.Buffer"/> must be <see cref="SteamNetworkingIdentity"/>.
    /// </param>
    /// <param name="cancellationToken">A cancellation token that can be used to cancel the asynchronous operation.</param>
    /// <returns><see cref="ValueTask"/> containing send task.</returns>
    public ValueTask<int> SendToAsync(
        ReadOnlyMemory<byte> buffer, SocketAddress socketAddress, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(socketAddress);
        return SendToIdentity(buffer, in socketAddress.AsSteamNetworkingIdentity());
    }

    /// <summary>
    /// Sends data to the specified <see cref="SteamEndPoint"/>.
    /// </summary>
    /// <param name="buffer">The buffer for the data to send.</param>
    /// <param name="remoteEndPoint">The remote host, must be a <see cref="SteamEndPoint"/>.</param>
    /// <param name="cancellationToken">A cancellation token that can be used to cancel the asynchronous operation.</param>
    /// <returns><see cref="ValueTask"/> containing send task.</returns>
    public ValueTask<int> SendToAsync(
        ReadOnlyMemory<byte> buffer, EndPoint remoteEndPoint, CancellationToken cancellationToken)
    {
        if (remoteEndPoint is not SteamEndPoint steamEndPoint)
            throw new ArgumentException($"endpoint must be a {nameof(SteamEndPoint)}", nameof(remoteEndPoint));

        var identity = steamEndPoint.Identity;
        return SendToIdentity(buffer, in identity);
    }

    /// <summary>
    /// Wakes up a pending receive so it polls Steam right away.
    /// Called by the session at the beginning of every frame.
    /// </summary>
    public void Update()
    {
        if (closed || receiveSignal.CurrentCount > 0)
            return;

        try
        {
            receiveSignal.Release();
        }
        catch (SemaphoreFullException)
        {
            // already signaled by a concurrent call
        }
    }

    /// <inheritdoc/>
    public void Dispose() => Close();

    /// <inheritdoc/>
    public void Close() => closed = true;

    static bool IsTransientSendError(EResult result) => result is
        EResult.NoConnection or
        EResult.ConnectFailed or
        EResult.LimitExceeded or
        EResult.Timeout or
        EResult.Busy or
        EResult.Ignored;

    ValueTask<int> SendToIdentity(ReadOnlyMemory<byte> buffer, in SteamNetworkingIdentity identity)
    {
        if (closed)
            return ValueTask.FromException<int>(new ObjectDisposedException(nameof(SteamSocket)));

        var result = steamNetMsgs.SendMessageToUser(
            identity,
            buffer.Span,
            ESteamNetworkingSendType.UnreliableNoNagle | ESteamNetworkingSendType.AutoRestartBrokenSession,
            channel);

        if (result is EResult.OK)
            return ValueTask.FromResult(buffer.Length);

        // Like a lost UDP datagram: the protocol already retries and detects disconnections.
        if (IsTransientSendError(result))
        {
            Interlocked.Increment(ref droppedSentMessages);
            return ValueTask.FromResult(buffer.Length);
        }

        return ValueTask.FromException<int>(new SteamEResultException(result));
    }

    unsafe bool TryReceiveMessageOnChannel(Span<byte> buffer, SocketAddress address, out int payloadSize)
    {
        Span<nint> msgPtrs = stackalloc nint[1];

        while (true)
        {
            msgPtrs[0] = nint.Zero;
            if (steamNetMsgs.ReceiveMessagesOnChannel(channel, msgPtrs) <= 0 || msgPtrs[0] == nint.Zero)
            {
                payloadSize = 0;
                return false;
            }

            try
            {
                ref readonly var msg = ref Unsafe.AsRef<SteamNetworkingMessage_t>(msgPtrs[0].ToPointer());

                // Never let an oversized (buggy or malicious) message break the receive loop: drop it.
                if (msg.Size < 0 || msg.Size > buffer.Length)
                {
                    Interlocked.Increment(ref droppedReceivedMessages);
                    continue;
                }

                new ReadOnlySpan<byte>(msg.Data.ToPointer(), msg.Size).CopyTo(buffer);
                address.WriteSteamNetworkingIdentity(in msg.IdentityPeer);
                payloadSize = msg.Size;
                return true;
            }
            finally
            {
                steamNetMsgs.ReleaseMessage(msgPtrs[0]);
            }
        }
    }
}
