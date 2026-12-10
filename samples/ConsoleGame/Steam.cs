using Backdash;
using Backdash.Gns;
using GnsSharp;

namespace ConsoleGame;

/// <summary>
/// Steamworks SDK setup for the sample.
/// </summary>
public sealed class Steam : IDisposable
{
    readonly int channel;

    public Steam(uint appId, int channel)
    {
        this.channel = channel;

        // Same effect as a steam_appid.txt file, without depending on the working directory.
        Environment.SetEnvironmentVariable("SteamAppId", appId.ToString());
        Environment.SetEnvironmentVariable("SteamGameId", appId.ToString());

        if (SteamAPI.InitEx(out var errMsg) is not ESteamAPIInitResult.OK)
            throw new InvalidOperationException(
                $"Failed to initialize SteamAPI: {errMsg?.TrimEnd('.')}. Is the Steam client running and logged in?");
    }

    /// <summary>
    /// The local Steam networking identity, e.g. <c>steamid:76561198000000000</c>.
    /// </summary>
    public static string LocalIdentity
    {
        get
        {
            return ISteamNetworkingSockets.User?.GetIdentity(out var identity) is true
                ? identity.ToString()
                : "unknown";
        }
    }

    /// <summary>
    /// Waits for the Steam Datagram Relay network to be available.
    /// Steam Networking Messages are routed through it.
    /// </summary>
    public static async Task WaitRelayNetwork(CancellationToken cancellationToken)
    {
        var utils = ISteamNetworkingUtils.User
                    ?? throw new InvalidOperationException("ISteamNetworkingUtils.User is null");

        utils.InitRelayNetworkAccess();

        using PeriodicTimer timer = new(TimeSpan.FromMilliseconds(100));
        do
        {
            var sockets = ISteamNetworkingSockets.User
                          ?? throw new InvalidOperationException("ISteamNetworkingSockets.User is null");

            switch (sockets.GetAuthenticationStatus(out var auth))
            {
                case ESteamNetworkingAvailability.Current:
                    Console.WriteLine("Steam network: OK");
                    return;

                case ESteamNetworkingAvailability.Waiting
                    or ESteamNetworkingAvailability.Attempting
                    or ESteamNetworkingAvailability.Retrying:
                    Console.WriteLine($"Steam network: {auth.DebugMsg}");
                    break;

                case var availability:
                    Console.WriteLine($"Steam network: {availability}, retrying...");
                    utils.InitRelayNetworkAccess();
                    break;
            }
        } while (await timer.WaitForNextTickAsync(cancellationToken));
    }

    /// <summary>
    /// Parses <c>steamid:76561198000000000</c> (or any Steam networking identity) or just <c>76561198000000000</c>.
    /// </summary>
    public SteamEndPoint ParseEndPoint(string value)
    {
        if (ulong.TryParse(value, out _))
            value = $"steamid:{value}";

        return SteamEndPoint.Parse(channel, value);
    }

    public NetcodePlayer ParsePlayer(string value)
    {
        if (value.Equals("local", StringComparison.OrdinalIgnoreCase))
            return NetcodePlayer.CreateLocal();

        if (value.StartsWith("s:", StringComparison.OrdinalIgnoreCase))
            return NetcodePlayer.CreateSpectator(ParseEndPoint(value[2..]));

        return NetcodePlayer.CreateRemote(ParseEndPoint(value));
    }

    public NetcodePlayer[] ParsePlayers(IEnumerable<string> values)
    {
        var players = values.Select(ParsePlayer).ToArray();

        if (players.Count(x => x.IsLocal()) is not 1)
            throw new ArgumentException("There must be exactly one `local` player.");

        if (players.Count(x => !x.IsSpectator()) is not 2)
            throw new ArgumentException("This sample needs exactly two players (plus optional spectators).");

        return players;
    }

    public void Dispose() => SteamAPI.Shutdown();
}
