using Backdash;

namespace ConsoleGame;

using System;
using System.Threading;
using System.Threading.Tasks;
using GnsSharp;

public static class SteamCallbackRunner
{
    public static Task Run(CancellationToken cancellationToken, TimeSpan? timerInterval = null) =>
        Task.Run(() => Start(cancellationToken, timerInterval), cancellationToken);

    public static async Task Start(CancellationToken cancellationToken, TimeSpan? timerInterval = null)
    {
        var interval = timerInterval ?? FrameTime.ToDuration(1, 120);
        while (!cancellationToken.IsCancellationRequested)
        {
            SteamAPI.RunCallbacks();
            await Task.Delay(interval, cancellationToken);
        }
    }
}
