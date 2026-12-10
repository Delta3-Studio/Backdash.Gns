using System.Runtime.InteropServices;
using GnsSharp;

namespace Backdash.Gns.Tests;

/// <summary>
/// In-memory <see cref="ISteamMessagesApi"/>. Received messages are real <see cref="SteamNetworkingMessage_t"/>
/// allocated in native memory, so the socket goes through the same pointer path as with Steam.
/// </summary>
sealed unsafe class FakeSteamMessages : ISteamMessagesApi
{
    readonly Lock gate = new();
    readonly Queue<(SteamNetworkingIdentity From, byte[] Data, int Channel)> incoming = new();
    int allocated;
    int released;

    public List<(SteamNetworkingIdentity To, byte[] Data, ESteamNetworkingSendType Flags, int Channel)> Sent { get; } = [];
    public List<(SteamNetworkingIdentity Identity, int Channel)> ClosedChannels { get; } = [];
    public EResult SendResult { get; set; } = EResult.OK;

    public int Allocated
    {
        get
        {
            lock (gate) return allocated;
        }
    }

    public int Released
    {
        get
        {
            lock (gate) return released;
        }
    }

    public void Enqueue(SteamNetworkingIdentity from, byte[] data, int channel = 1)
    {
        lock (gate) incoming.Enqueue((from, data, channel));
    }

    public EResult SendMessageToUser(
        in SteamNetworkingIdentity identityRemote,
        ReadOnlySpan<byte> data,
        ESteamNetworkingSendType sendFlags,
        int remoteChannel)
    {
        lock (gate) Sent.Add((identityRemote, data.ToArray(), sendFlags, remoteChannel));
        return SendResult;
    }

    public int ReceiveMessagesOnChannel(int localChannel, Span<nint> outMessages)
    {
        lock (gate)
        {
            if (outMessages.IsEmpty || !incoming.TryPeek(out var next) || next.Channel != localChannel)
                return 0;

            incoming.Dequeue();
            var message = (SteamNetworkingMessage_t*)NativeMemory.AllocZeroed((nuint)sizeof(SteamNetworkingMessage_t));
            var data = NativeMemory.Alloc((nuint)Math.Max(next.Data.Length, 1));
            next.Data.CopyTo(new Span<byte>(data, next.Data.Length));

            message->Data = (nint)data;
            message->Size = next.Data.Length;
            message->IdentityPeer = next.From;
            message->Channel = next.Channel;

            outMessages[0] = (nint)message;
            allocated++;
            return 1;
        }
    }

    public void ReleaseMessage(nint message)
    {
        var msg = (SteamNetworkingMessage_t*)message;
        NativeMemory.Free(msg->Data.ToPointer());
        NativeMemory.Free(msg);
        lock (gate) released++;
    }

    public bool CloseChannelWithUser(in SteamNetworkingIdentity identityRemote, int localChannel)
    {
        lock (gate) ClosedChannels.Add((identityRemote, localChannel));
        return true;
    }
}
