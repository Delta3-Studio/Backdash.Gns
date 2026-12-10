using System.Runtime.InteropServices;
using GnsSharp;

namespace Backdash.Gns.Tests;

/// <summary>
/// Builds <see cref="SteamNetworkingIdentity"/> values without calling the Steam native library.
/// </summary>
static class Identities
{
    const int DataOffset = sizeof(int) * 2;

    public static SteamNetworkingIdentity SteamId(ulong steamId)
    {
        SteamNetworkingIdentity identity = default;
        identity.Type = ESteamNetworkingIdentityType.SteamID;
        identity.Size = sizeof(ulong);
        MemoryMarshal.Write(Bytes(ref identity)[DataOffset..], steamId);
        return identity;
    }

    /// <summary>
    /// Same identity, with garbage in the unused bytes of the identity data.
    /// </summary>
    public static SteamNetworkingIdentity WithGarbage(SteamNetworkingIdentity identity)
    {
        var bytes = Bytes(ref identity);
        for (var i = DataOffset + identity.Size; i < bytes.Length; i++)
            bytes[i] = 0xAB;

        return identity;
    }

    public static ulong ReadSteamId(SteamNetworkingIdentity identity) =>
        MemoryMarshal.Read<ulong>(Bytes(ref identity)[DataOffset..]);

    public static Span<byte> Bytes(ref SteamNetworkingIdentity identity) =>
        MemoryMarshal.AsBytes(MemoryMarshal.CreateSpan(ref identity, 1));
}
