# Backdash.Gns samples

## ConsoleGame

A tiny two-player console game (move to the `*` to score) using Backdash rollback netcode over
[Steam Networking Messages](https://partner.steamgames.com/doc/api/ISteamNetworkingMessages) with Backdash.Gns.
It references the local `Backdash.Gns` projects, so it always runs your working copy of the plugin.

No IP addresses or open ports are needed: peers are addressed by their Steam ID, and traffic goes through the
Steam Datagram Relay network.

### Requirements

- [.NET 10 SDK](https://dotnet.microsoft.com/download).
- On every machine: the **Steam client running and logged in**.
- **One Steam account per player** (and per spectator). Steam only allows an account to be logged in on one
  machine at a time, so you need two machines (or a VM) with two different accounts.
  The accounts do not need to be friends.
- No Steam app is needed: the sample uses App ID `480` (*Spacewar*), Valve's public test app that every account can use.
  Steam will show you as "playing Spacewar" while the sample runs.

The Steamworks SDK redistributables (`steam_api64.dll`, `libsteam_api.so`, `libsteam_api.dylib`) are in
[`ConsoleGame/SteamSdk`](ConsoleGame/SteamSdk), and the build copies the one for your OS next to the executable.

### Running

All commands are run from the repository root.

**1. Get each player's Steam ID.** Run this on every machine and share the printed identity:

```sh
dotnet run --project samples/ConsoleGame -- whoami
# Your Steam identity: steamid:76561198000000001
```

**2. Start the game on both machines**, each one listing the players in the same order
(`local` is yourself, the other one is the opponent's Steam ID):

```sh
# machine A (player 1)
dotnet run --project samples/ConsoleGame -- play local 76561198000000002

# machine B (player 2)
dotnet run --project samples/ConsoleGame -- play 76561198000000001 local
```

Wait for `Steam network: OK`, then both screens go through *Connecting* → *Synchronizing* → *Connected*.

**3. (Optional) Add a spectator** from a third account. The host lists it with the `s:` prefix,
and the spectator points to the host:

```sh
# machine A (player 1, host of the spectator)
dotnet run --project samples/ConsoleGame -- play local 76561198000000002 s:76561198000000003

# machine C (spectator)
dotnet run --project samples/ConsoleGame -- spectate 76561198000000001
```

Spectators must be connected before the match starts.

### Arguments

```text
ConsoleGame play <player1> <player2> [s:<spectator> ...] [--channel N] [--app-id N]
ConsoleGame spectate <host> [--channel N] [--app-id N]
ConsoleGame whoami [--app-id N]
```

| Argument       | Description                                                                                                  |
|----------------|--------------------------------------------------------------------------------------------------------------|
| `<player>`     | `local`, or a Steam identity: `steamid:76561198000000000` or just the SteamID64 `76561198000000000`.          |
| `s:<identity>` | A spectator connected to this host.                                                                          |
| `--channel N`  | Steam Networking Messages channel, used as the session port. Default `1`. **Must be the same on every peer.** |
| `--app-id N`   | Steam App ID. Default `480` (Spacewar).                                                                      |

### Controls

| Key            | Action                                            |
|----------------|---------------------------------------------------|
| Arrows / WASD  | Move                                              |
| Space (hold)   | Force a frame delay (to see rollbacks happening)  |
| Esc / Ctrl+C   | Quit                                              |

Logs are written to `logs/` in the working directory.

### Troubleshooting

- **`Failed to initialize SteamAPI: Cannot create IPC pipe to Steam client process`**:
  the Steam client is not running, or is not logged in.
- **Stuck on `Steam network: ...`**: Steam is still connecting to the relay network. It usually takes a few seconds.
- **Stuck on `Connecting`**:
  - check that each side uses the other one's Steam ID, and that players are in the same order on both sides;
  - check that both sides use the same `--channel`;
  - check the log in `logs/`: endpoint or channel errors from Backdash.Gns are reported there.
- **Same account on both sides**: not supported by Steam. Use two accounts.

### Linux / macOS

On Linux and macOS the sample references the `Steamworks.Posix64` project and copies `libsteam_api.so` /
`libsteam_api.dylib`. It has only been tested on Windows so far.
