using System.ComponentModel;
using System.Diagnostics;

namespace Ersm.Core;

public enum GameState { Unknown, Running, Closed }

public static class GameProcess
{
    public static GameState Check()
    {
        try
        {
            var processes = Process.GetProcessesByName("eldenring");
            foreach (var process in processes) process.Dispose();
            return processes.Length == 0 ? GameState.Closed : GameState.Running;
        }
        catch (Exception ex) when (ex is Win32Exception or InvalidOperationException)
        {
            return GameState.Unknown;
        }
    }
}
