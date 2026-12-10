using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using GnsSharp;

namespace Backdash.Gns.Tests;

public class SteamNetworkingIdentityTests
{
    const ulong SteamId = 76561198000000001;

    [Test]
    public void SocketAddressSizeIsTheIdentitySize() =>
        Assert.That(SteamNetworkingIdentityExtensions.SocketAddressSize,
            Is.EqualTo(Unsafe.SizeOf<SteamNetworkingIdentity>()));

    [Test]
    public void ToSocketAddressKeepsTheIdentity()
    {
        var identity = Identities.SteamId(SteamId);

        var address = identity.ToSocketAddress();
        var stored = address.AsSteamNetworkingIdentity();

        Assert.Multiple(() =>
        {
            Assert.That(address.Size, Is.EqualTo(SteamNetworkingIdentityExtensions.SocketAddressSize));
            Assert.That(stored.Type, Is.EqualTo(ESteamNetworkingIdentityType.SteamID));
            Assert.That(stored.Size, Is.EqualTo(sizeof(ulong)));
            Assert.That(MemoryMarshal.Read<ulong>(address.Buffer.Span[8..]), Is.EqualTo(SteamId));
        });
    }

    [Test]
    public void ToSocketAddressIgnoresUnusedBytes()
    {
        var clean = Identities.SteamId(SteamId);
        var dirty = Identities.WithGarbage(clean);

        Assert.That(dirty.ToSocketAddress(), Is.EqualTo(clean.ToSocketAddress()));
    }

    [Test]
    public void ToSocketAddressOfDifferentIdentitiesAreDifferent() =>
        Assert.That(
            Identities.SteamId(SteamId).ToSocketAddress(),
            Is.Not.EqualTo(Identities.SteamId(SteamId + 1).ToSocketAddress()));

    [Test]
    public void ComparerIgnoresUnusedBytes()
    {
        var comparer = SteamNetworkingIdentityComparer.Instance;
        var clean = Identities.SteamId(SteamId);
        var dirty = Identities.WithGarbage(clean);

        Assert.Multiple(() =>
        {
            Assert.That(comparer.Equals(clean, dirty), Is.True);
            Assert.That(comparer.GetHashCode(clean), Is.EqualTo(comparer.GetHashCode(dirty)));
        });
    }

    [Test]
    public void ComparerDistinguishesIdentities() =>
        Assert.That(
            SteamNetworkingIdentityComparer.Instance.Equals(
                Identities.SteamId(SteamId),
                Identities.SteamId(SteamId + 1)),
            Is.False);
}
