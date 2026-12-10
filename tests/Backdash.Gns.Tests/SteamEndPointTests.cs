using System.Net.Sockets;

namespace Backdash.Gns.Tests;

public class SteamEndPointTests
{
    const ulong SteamId = 76561198000000001;
    const int Channel = 1;

    [Test]
    public void EqualForTheSameIdentityAndChannel()
    {
        SteamEndPoint endPoint = new(Identities.SteamId(SteamId), Channel);
        SteamEndPoint other = new(Identities.WithGarbage(Identities.SteamId(SteamId)), Channel);

        Assert.Multiple(() =>
        {
            Assert.That(endPoint, Is.EqualTo(other));
            Assert.That(endPoint.GetHashCode(), Is.EqualTo(other.GetHashCode()));
        });
    }

    [Test]
    public void DifferentForAnotherChannel() =>
        Assert.That(
            new SteamEndPoint(Identities.SteamId(SteamId), 1),
            Is.Not.EqualTo(new SteamEndPoint(Identities.SteamId(SteamId), 2)));

    [Test]
    public void DifferentForAnotherIdentity() =>
        Assert.That(
            new SteamEndPoint(Identities.SteamId(SteamId), Channel),
            Is.Not.EqualTo(new SteamEndPoint(Identities.SteamId(SteamId + 1), Channel)));

    [Test]
    public void SerializeMatchesTheIdentityAddress()
    {
        var identity = Identities.SteamId(SteamId);
        SteamEndPoint endPoint = new(Identities.WithGarbage(identity), Channel);

        Assert.That(endPoint.Serialize(), Is.EqualTo(identity.ToSocketAddress()));
    }

    [Test]
    public void CreateRoundTrips()
    {
        SteamEndPoint endPoint = new(Identities.SteamId(SteamId), Channel);

        var created = endPoint.Create(endPoint.Serialize());

        Assert.That(created, Is.EqualTo(endPoint));
    }

    [Test]
    public void HasNoAddressFamily() =>
        Assert.That(
            new SteamEndPoint(Identities.SteamId(SteamId), Channel).AddressFamily,
            Is.EqualTo(AddressFamily.Unspecified));

    [Test]
    public void FormatsSteamIds() =>
        Assert.That(
            new SteamEndPoint(Identities.SteamId(SteamId), Channel).ToString(),
            Is.EqualTo($"steamid:{SteamId}:ch{Channel}"));
}
