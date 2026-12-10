using System.Net;
using System.Net.Sockets;
using GnsSharp;

namespace Backdash.Gns.Tests;

public class SteamSocketTests
{
    const int Channel = 1;
    const int BufferSize = 64;
    static readonly TimeSpan timeout = TimeSpan.FromSeconds(5);

    static readonly SteamNetworkingIdentity peer = Identities.SteamId(76561198000000001);

    FakeSteamMessages steam = null!;
    SteamSocket socket = null!;

    [SetUp]
    public void SetUp()
    {
        steam = new();
        socket = new(Channel, steam, TimeSpan.FromSeconds(30));
    }

    [TearDown]
    public void TearDown() => socket.Dispose();

    static SocketAddress NewReceiveAddress() =>
        new(AddressFamily.Unspecified, SteamNetworkingIdentityExtensions.SocketAddressSize);

    [Test]
    public async Task ReceiveCopiesThePayloadAndTheSender()
    {
        steam.Enqueue(Identities.WithGarbage(peer), [1, 2, 3]);
        var buffer = new byte[BufferSize];
        var address = NewReceiveAddress();

        var size = await socket.ReceiveFromAsync(buffer, address, CancellationToken.None);

        Assert.Multiple(() =>
        {
            Assert.That(buffer[..size], Is.EqualTo(new byte[] { 1, 2, 3 }));

            // Backdash matches the received address against the endpoint serialized address
            Assert.That(address, Is.EqualTo(new SteamEndPoint(peer, Channel).Serialize()));
            Assert.That(steam.Released, Is.EqualTo(steam.Allocated));
        });
    }

    [Test]
    public async Task ReceiveDropsOversizedMessages()
    {
        steam.Enqueue(peer, new byte[BufferSize + 1]);
        steam.Enqueue(peer, [42]);
        var buffer = new byte[BufferSize];

        var size = await socket.ReceiveFromAsync(buffer, NewReceiveAddress(), CancellationToken.None);

        Assert.Multiple(() =>
        {
            Assert.That(buffer[..size], Is.EqualTo(new byte[] { 42 }));
            Assert.That(socket.DroppedReceivedMessages, Is.EqualTo(1));
            Assert.That(steam.Released, Is.EqualTo(2));
        });
    }

    [Test]
    public async Task ReceiveIgnoresOtherChannels()
    {
        steam.Enqueue(peer, [1], channel: Channel + 1);

        using CancellationTokenSource cts = new(TimeSpan.FromMilliseconds(100));
        var receive = socket.ReceiveFromAsync(new byte[BufferSize], NewReceiveAddress(), cts.Token);

        Assert.That(async () => await receive, Throws.InstanceOf<OperationCanceledException>());
        Assert.That(steam.Allocated, Is.Zero);
    }

    [Test]
    public async Task UpdateWakesAPendingReceive()
    {
        var receive = socket.ReceiveFromAsync(new byte[BufferSize], NewReceiveAddress(), CancellationToken.None)
            .AsTask();
        await Task.Delay(50);
        Assert.That(receive.IsCompleted, Is.False);

        steam.Enqueue(peer, [7]);
        socket.Update();

        Assert.That(await receive.WaitAsync(timeout), Is.EqualTo(1));
    }

    [Test]
    public async Task ReceivePollsWithoutUpdate()
    {
        using var polling = new SteamSocket(Channel, steam, TimeSpan.FromMilliseconds(1));
        var receive = polling.ReceiveFromAsync(new byte[BufferSize], NewReceiveAddress(), CancellationToken.None)
            .AsTask();

        steam.Enqueue(peer, [7]);

        Assert.That(await receive.WaitAsync(timeout), Is.EqualTo(1));
    }

    [Test]
    public void ReceiveStopsOnCancellation()
    {
        using CancellationTokenSource cts = new();
        var receive = socket.ReceiveFromAsync(new byte[BufferSize], NewReceiveAddress(), cts.Token);

        cts.Cancel();

        Assert.That(async () => await receive.AsTask().WaitAsync(timeout),
            Throws.InstanceOf<OperationCanceledException>());
    }

    [Test]
    public async Task ReceiveAsyncReturnsTheSenderEndPoint()
    {
        steam.Enqueue(peer, [1, 2]);

        var result = await socket.ReceiveAsync(new byte[BufferSize], CancellationToken.None);

        Assert.Multiple(() =>
        {
            Assert.That(result.ReceivedBytes, Is.EqualTo(2));
            Assert.That(result.RemoteEndPoint, Is.EqualTo(new SteamEndPoint(peer, Channel)));
        });
    }

    [Test]
    public async Task SendUsesTheSessionChannelAndUnreliableNoNagle()
    {
        var sent = await socket.SendToAsync(new byte[] { 1, 2, 3 }, peer.ToSocketAddress(), CancellationToken.None);

        Assert.That(sent, Is.EqualTo(3));
        var (to, data, flags, channel) = steam.Sent.Single();
        Assert.Multiple(() =>
        {
            Assert.That(SteamNetworkingIdentityComparer.Instance.Equals(to, peer), Is.True);
            Assert.That(data, Is.EqualTo(new byte[] { 1, 2, 3 }));
            Assert.That(flags,
                Is.EqualTo(ESteamNetworkingSendType.UnreliableNoNagle
                           | ESteamNetworkingSendType.AutoRestartBrokenSession));
            Assert.That(channel, Is.EqualTo(Channel));
        });
    }

    [TestCase(EResult.NoConnection)]
    [TestCase(EResult.ConnectFailed)]
    [TestCase(EResult.LimitExceeded)]
    [TestCase(EResult.Timeout)]
    [TestCase(EResult.Busy)]
    [TestCase(EResult.Ignored)]
    public async Task TransientSendErrorsDropThePacket(EResult result)
    {
        steam.SendResult = result;

        var sent = await socket.SendToAsync(new byte[] { 1, 2 }, peer.ToSocketAddress(), CancellationToken.None);

        Assert.Multiple(() =>
        {
            Assert.That(sent, Is.EqualTo(2));
            Assert.That(socket.DroppedSentMessages, Is.EqualTo(1));
        });
    }

    [Test]
    public async Task OtherSendErrorsFail()
    {
        steam.SendResult = EResult.InvalidParam;

        var error = await Assert.ThrowsAsync<SteamEResultException>(async () =>
            await socket.SendToAsync(new byte[] { 1 }, peer.ToSocketAddress(), CancellationToken.None));

        Assert.That(error.Result, Is.EqualTo(EResult.InvalidParam));
    }

    [Test]
    public async Task SendAfterCloseFails()
    {
        socket.Close();

        await Assert.ThrowsAsync<ObjectDisposedException>(async () =>
            await socket.SendToAsync(new byte[] { 1 }, peer.ToSocketAddress(), CancellationToken.None));
        Assert.That(steam.Sent, Is.Empty);
    }

    [Test]
    public async Task SendToSteamEndPoint()
    {
        await socket.SendToAsync(new byte[] { 1 }, new SteamEndPoint(peer, Channel), CancellationToken.None);

        Assert.That(steam.Sent, Has.Count.EqualTo(1));
    }

    [Test]
    public void SendToOtherEndPointsFails() =>
        Assert.That(
            () => socket.SendToAsync(new byte[] { 1 }, new IPEndPoint(IPAddress.Loopback, 9000), CancellationToken.None),
            Throws.ArgumentException);
}
