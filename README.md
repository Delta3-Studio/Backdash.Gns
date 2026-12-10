# Backdash.Gns

Backdash.Gns adds [GnsSharp](https://github.com/nalchi-net/GnsSharp) extension to [Backdash](https://github.com/lucasteles/Backdash).

With this integration, you can use Backdash with [Steam Networking Messages](https://partner.steamgames.com/doc/api/ISteamNetworkingMessages).

## State of integration

Currently, only the Steamworks SDK integration is supported.

Open-source standalone [GameNetworkingSockets](https://github.com/ValveSoftware/GameNetworkingSockets) is **not** supported yet, because of some upstream issues.\
See [Issue #1](https://github.com/Delta3-Studio/Backdash.Gns/issues/1) for details.

## Nuget package

Pick the package for your platform. Only 64-bit platforms are supported.

```powershell
dotnet add package Backdash.Gns.Steamworks.Win64 --prerelease    # Steamworks SDK for Windows 64-bit
dotnet add package Backdash.Gns.Steamworks.Posix64 --prerelease  # Steamworks SDK for Linux/macOS 64-bit
```

If you build for several platforms, reference the package conditionally by OS or runtime identifier,
like the [sample](samples/ConsoleGame/ConsoleGame.csproj) does.

Requires .NET 10 and [Backdash](https://www.nuget.org/packages/Backdash) `0.8.11-preview` or later.

## Usage

You first need to initialize GnsSharp (`SteamAPI.InitEx()`) and call `SteamAPI.RunCallbacks()` periodically somewhere:
the Steam message session requests are dispatched from there.\
See [GnsSharp repo](https://github.com/nalchi-net/GnsSharp) for more info about this.

After that, you can build the GameNetworkingSockets session something like this:
```cs
// Port number is used as the "Channel" number for `ISteamNetworkingMessages`.
// It must be set explicitly, to the same value on every peer
// (Backdash picks a random port for `0`, so we're using `1` here).
int channel = 1;

// Set the peer identity (assuming we're using Steamworks SDK for this example)
var peer = SteamEndPoint.Parse(channel, "steamid:76561198951047696");

// one local player + one `SteamEndPoint` remote player
NetcodePlayer[] players =
[
    NetcodePlayer.CreateLocal(),
    NetcodePlayer.CreateRemote(peer),
];

NetcodeSessionBuilder<MyGameInput> builder = RollbackNetcode
    .WithInputType<MyGameInput>()
    .UseGameNetworkingSockets()    // Use GnsSharp integration (extension method)
    .WithPort(channel)             // Set the "Channel" number for `ISteamNetworkingMessages`
    .WithPlayerCount(players.Length)
    .WithPlayers(players)
    .ForRemote();

INetcodeSession<MyGameInput> session = builder.Build();
```

The rest should be the same as the [regular Backdash usage](https://lucasteles.github.io/Backdash/docs/developer_guide.html).

### Steam message sessions

- While the session runs, Backdash.Gns accepts the Steam message session requests coming from the session endpoints
  (players and spectators), through the global `MessagesSessionRequest` callback.
- If your game already installed its own `MessagesSessionRequest` callback, it is left untouched:
  accept the requests from the session peers yourself (sending a message to a peer also accepts its session).
  You can also turn the automatic accept off with `UseGameNetworkingSockets(autoAcceptSessions: false)`.
- When the session ends, only the session channel is closed with each peer (`CloseChannelWithUser`):
  other channels your game uses with the same users (lobby, chat, etc.) keep working.
  Don't use the session channel for anything else while a session is running.
- Messages that Steam refuses to send for a transient reason (no connection yet, queue full, etc.) are dropped like
  a lost UDP datagram, and received messages larger than the Backdash buffer are dropped.
  Both are counted in `SteamSocket.DroppedSentMessages` / `SteamSocket.DroppedReceivedMessages`.

## Sample

[`samples/ConsoleGame`](samples/ConsoleGame) is a playable console game using Steam. See [samples/README.md](samples/README.md)
for how to run it.

## License

This integration *itself* is licensed under the [0BSD](LICENSE), so you can use this freely without including an additional license file.

However, you still need to follow the licenses of the underlying projects:
* [Backdash](https://github.com/lucasteles/Backdash) is licensed under the [MIT License](https://github.com/lucasteles/Backdash/blob/master/LICENCE.md).
* [GnsSharp](https://github.com/nalchi-net/GnsSharp) is licensed under the [MIT License](https://github.com/nalchi-net/GnsSharp/blob/main/LICENSE).

## Development

The build uses [Nuke](https://nuke.build), like Backdash:

```sh
dotnet tool restore
dotnet nuke test      # build and run the tests with coverage
dotnet nuke lint      # check formatting and analyzers
dotnet nuke report    # tests + HTML coverage report
```

The tests in [tests/](tests) run without Steam: they replace the Steam messages API with an in-memory fake.
