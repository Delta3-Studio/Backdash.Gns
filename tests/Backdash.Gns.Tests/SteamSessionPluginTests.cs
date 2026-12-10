using System.Net;
using GnsSharp;

namespace Backdash.Gns.Tests;

public class SteamSessionPluginTests
{
    const int Channel = 1;

    static readonly SteamNetworkingIdentity peer = Identities.SteamId(76561198000000001);
    static readonly SteamNetworkingIdentity stranger = Identities.SteamId(76561198000000099);

    FakeSteamMessages steam = null!;
    INetcodeSession session = null!;
    readonly List<SteamSessionPlugin> plugins = [];

    [SetUp]
    public void SetUp()
    {
        steam = new();
        session = A.Fake<INetcodeSession>();
        A.CallTo(() => session.LocalPort).Returns(Channel);
    }

    // plugins register themselves in a static list while active
    [TearDown]
    public void TearDown()
    {
        foreach (var plugin in plugins)
            plugin.Dispose();

        plugins.Clear();
        session.Dispose();
    }

    SteamSessionPlugin NewPlugin(Func<ISteamMessagesApi?>? api = null)
    {
        SteamSessionPlugin plugin = new(autoAcceptSessions: true, api ?? (() => steam));
        plugins.Add(plugin);
        return plugin;
    }

    void Add(SteamSessionPlugin plugin, SteamNetworkingIdentity identity, int channel = Channel)
    {
        SteamEndPoint endPoint = new(identity, channel);
        plugin.OnEndpointAdded(session, endPoint, NetcodePlayer.CreateRemote(endPoint));
    }

    void Close(SteamSessionPlugin plugin, SteamNetworkingIdentity identity)
    {
        SteamEndPoint endPoint = new(identity, Channel);
        plugin.OnEndpointClosed(session, endPoint, NetcodePlayer.CreateRemote(endPoint));
    }

    [Test]
    public void AcceptsOnlyTheSessionEndpoints()
    {
        var plugin = NewPlugin();
        Add(plugin, peer);
        plugin.Activate();

        Assert.Multiple(() =>
        {
            Assert.That(SteamSessionPlugin.ShouldAccept(Identities.WithGarbage(peer)), Is.True);
            Assert.That(SteamSessionPlugin.ShouldAccept(stranger), Is.False);
        });
    }

    [Test]
    public void DoesNotAcceptBeforeStartOrAfterClose()
    {
        var plugin = NewPlugin();
        Add(plugin, peer);

        Assert.That(SteamSessionPlugin.ShouldAccept(peer), Is.False);

        plugin.Activate();
        plugin.OnSessionClose(session);

        Assert.That(SteamSessionPlugin.ShouldAccept(peer), Is.False);
    }

    [Test]
    public void KeepsAcceptingWhileAnotherEndpointUsesTheSameIdentity()
    {
        var plugin = NewPlugin();
        Add(plugin, peer);
        Add(plugin, peer);
        plugin.Activate();

        Close(plugin, peer);
        Assert.That(SteamSessionPlugin.ShouldAccept(peer), Is.True);

        Close(plugin, peer);
        Assert.That(SteamSessionPlugin.ShouldAccept(peer), Is.False);
    }

    [Test]
    public void DisposeClosesOnlyTheSessionChannelOncePerPeer()
    {
        var plugin = NewPlugin();
        Add(plugin, peer);
        Add(plugin, peer);
        Add(plugin, stranger);
        Close(plugin, stranger);

        plugin.Dispose();
        plugin.Dispose();

        Assert.That(
            steam.ClosedChannels.Select(x => (Identities.ReadSteamId(x.Identity), x.Channel)),
            Is.EquivalentTo(new[]
            {
                (Identities.ReadSteamId(peer), Channel),
                (Identities.ReadSteamId(stranger), Channel),
            }));
    }

    [Test]
    public void DisposeWithoutSteamDoesNothing()
    {
        var plugin = NewPlugin(() => null);
        Add(plugin, peer);

        Assert.That(plugin.Dispose, Throws.Nothing);
    }

    [Test]
    public void ReadsTheChannelFromTheSessionPort()
    {
        var plugin = NewPlugin();
        Add(plugin, peer);

        Assert.That(plugin.Channel, Is.EqualTo(Channel));
    }

    [Test]
    public void RejectsEndpointsOnAnotherChannel() =>
        Assert.That(() => Add(NewPlugin(), peer, Channel + 1), Throws.ArgumentException);

    [Test]
    public void RejectsNonSteamEndpoints()
    {
        var plugin = NewPlugin();
        IPEndPoint endPoint = new(IPAddress.Loopback, 9000);

        Assert.That(
            () => plugin.OnEndpointAdded(session, endPoint, NetcodePlayer.CreateRemote(endPoint)),
            Throws.ArgumentException);
    }

    [Test]
    public void CannotStartAfterDispose()
    {
        var plugin = NewPlugin();
        plugin.Dispose();

        Assert.That(plugin.Activate, Throws.InstanceOf<ObjectDisposedException>());
    }
}
