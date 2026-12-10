namespace ConsoleGame;

/// <summary>
/// Command line arguments.
/// <code>
/// ConsoleGame play &lt;player1&gt; &lt;player2&gt; [s:&lt;spectator&gt; ...] [--channel N] [--app-id N]
/// ConsoleGame spectate &lt;host&gt; [--channel N] [--app-id N]
/// ConsoleGame whoami [--app-id N]
/// </code>
/// A player is <c>local</c> or a Steam identity: <c>steamid:76561198000000000</c> or just <c>76561198000000000</c>.
/// </summary>
public sealed class AppArgs
{
    public const int DefaultChannel = 1;
    public const uint SpacewarAppId = 480;

    public required AppMode Mode { get; init; }

    /// <summary>
    /// Players (for <see cref="AppMode.Play"/>) or the host (for <see cref="AppMode.Spectate"/>).
    /// </summary>
    public required IReadOnlyList<string> Endpoints { get; init; }

    /// <summary>
    /// Steam Networking Messages channel, used as the session port. Must be the same on every peer.
    /// </summary>
    public int Channel { get; init; } = DefaultChannel;

    /// <summary>
    /// Steam App ID. Defaults to 480 (Spacewar), the Steamworks test app every Steam account can use.
    /// </summary>
    public uint AppId { get; init; } = SpacewarAppId;

    public static string Usage =>
        """
        Usage:
          ConsoleGame play <player1> <player2> [s:<spectator> ...] [--channel N] [--app-id N]
          ConsoleGame spectate <host> [--channel N] [--app-id N]
          ConsoleGame whoami [--app-id N]

        A player is `local` or a Steam identity (`steamid:76561198000000000` or just `76561198000000000`).

        Examples:
          ConsoleGame play local 76561198000000002      # you are player 1
          ConsoleGame play 76561198000000001 local      # you are player 2
          ConsoleGame spectate 76561198000000001        # watch player 1 (who must list you as s:<you>)
        """;

    public static AppArgs Parse(string[] args)
    {
        List<string> positional = [];
        var channel = DefaultChannel;
        var appId = SpacewarAppId;

        for (var i = 0; i < args.Length; i++)
        {
            switch (args[i])
            {
                case "--channel" when i + 1 < args.Length && int.TryParse(args[i + 1], out var value) && value > 0:
                    channel = value;
                    i++;
                    break;
                case "--app-id" when i + 1 < args.Length && uint.TryParse(args[i + 1], out var value):
                    appId = value;
                    i++;
                    break;
                case var arg when arg.StartsWith("--", StringComparison.Ordinal):
                    throw new ArgumentException($"Invalid option: {arg}");
                default:
                    positional.Add(args[i]);
                    break;
            }
        }

        var mode = positional switch
        {
            ["play", _, _, ..] => AppMode.Play,
            ["spectate", _] => AppMode.Spectate,
            ["whoami"] => AppMode.WhoAmI,
            _ => throw new ArgumentException("Invalid arguments."),
        };

        var endpoints = positional[1..];

        return new()
        {
            Mode = mode,
            Endpoints = endpoints,
            Channel = channel,
            AppId = appId,
        };
    }
}

public enum AppMode
{
    Play,
    Spectate,
    WhoAmI,
}
