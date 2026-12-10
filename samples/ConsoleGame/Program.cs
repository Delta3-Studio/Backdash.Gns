// ReSharper disable AccessToDisposedClosure

using Backdash;
using Backdash.Gns;
using ConsoleGame;

AppArgs appArgs;
try
{
    appArgs = AppArgs.Parse(args);
}
catch (ArgumentException e)
{
    Console.Error.WriteLine(e.Message);
    Console.Error.WriteLine(AppArgs.Usage);
    return 1;
}

using CancellationTokenSource cts = new();

// Stops the game with ctrl+c
Console.CancelKeyPress += (_, eventArgs) =>
{
    if (cts.IsCancellationRequested) return;
    eventArgs.Cancel = true;
    cts.Cancel();
    Console.WriteLine("Stopping...");
};

// Steamworks SDK setup: the Steam client must be running and logged in
Steam steam;
try
{
    steam = new(appArgs.AppId, appArgs.Channel);
}
catch (InvalidOperationException e)
{
    Console.Error.WriteLine(e.Message);
    return 1;
}

using var steamScope = steam;
Console.WriteLine($"Your Steam identity: {Steam.LocalIdentity}");

if (appArgs.Mode is AppMode.WhoAmI)
    return 0;

// Steam callbacks (including the session requests handled by Backdash.Gns) are dispatched by RunCallbacks
var callbackRunner = SteamCallbackRunner.Run(cts.Token);
await Steam.WaitRelayNetwork(cts.Token);

// Configure and create the netcode session
var session = CreateNetcodeSession();

// Create the actual game logic / netcode handler
Game game = new(session, cts);

// set the session callbacks (like save state, load state, network events, etc..)
session.SetHandler(game);

// start background worker, like network IO, async messaging
session.Start(cts.Token);

// timer based game loop
await game.Run(cts.Token);

// finishing the session
await session.WaitUntilFinish();
session.Dispose();
await cts.CancelAsync();
await callbackRunner.ContinueWith(_ => { }, TaskScheduler.Default);

return 0;

INetcodeSession<GameInput> CreateNetcodeSession()
{
    var builder = RollbackNetcode
        .WithInputType<GameInput>()
        .WithPlayerCount(2)
        // The port is the Steam Networking Messages channel: it must be the same on every peer
        .WithPort(appArgs.Channel)
        .WithInputDelayFrames(2)
        .WithLogLevel(LogLevel.Information)
        .WithPackageStats()
        // Use Steam Networking Messages instead of UDP sockets
        .UseGameNetworkingSockets();

    var logId = Steam.LocalIdentity.Replace(':', '_');

    if (appArgs.Mode is AppMode.Spectate)
    {
        var host = steam.ParseEndPoint(appArgs.Endpoints[0]);
        return builder
            .WithFileLogWriter($"logs/log_spectator_{logId}.log", append: false)
            .ForSpectator(host)
            .Build();
    }

    return builder
        .WithFileLogWriter($"logs/log_player_{logId}.log", append: false)
        .WithPlayers(steam.ParsePlayers(appArgs.Endpoints))
        .ForRemote()
        .Build();
}
