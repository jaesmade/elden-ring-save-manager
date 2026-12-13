using System.ComponentModel;
using System.Diagnostics;
using static Ersm.Core.BackupFiles;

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

public sealed record BackupStatus(BackupSettings Settings, DateTime? LastBackupUtc, string? Error);

/// <summary>Poll on a worker thread. Each account has independent timing and serialized work.</summary>
public sealed class BackupMonitor(BackupStore store, TimeProvider? clock = null)
{
    private readonly Lock _gate = new();
    private readonly TimeProvider _clock = clock ?? TimeProvider.System;
    private GameState _lastKnown;
    private DateTimeOffset _next;
    private DateTimeOffset? _exitCheck;
    private int _exitChecks;
    private bool _started;
    private volatile BackupStatus _status = new(new(), null, null);

    public BackupStatus Status => _status;
    public BackupStore Store => store;
    public RecoveryState Recovery { get; private set; }

    public void Configure(BackupSettings settings)
    {
        lock (_gate)
        {
            store.Configure(settings);
            _started = false;
            Poll(GameState.Unknown);
        }
    }

    public BackupRecord Manual()
    {
        lock (_gate)
        {
            try
            {
                var record = store.Capture();
                _status = _status with { LastBackupUtc = record.CapturedUtc, Error = null };
                return record;
            }
            catch (Exception ex) when (IsFileError(ex))
            {
                _status = _status with { Error = ex.Message };
                throw;
            }
        }
    }

    public void Poll(GameState game, bool retry = false)
    {
        lock (_gate)
        {
            try
            {
                var now = _clock.GetUtcNow();
                var settings = store.Settings();
                bool start = !_started || settings != _status.Settings;
                if (start)
                {
                    _exitCheck = null;
                    _status = new(settings, _status.LastBackupUtc, null);
                    Recovery = store.InspectRecovery();
                    _started = true;
                    if (!settings.Enabled)
                        _status = _status with { LastBackupUtc = store.Latest()?.CapturedUtc };
                }
                if (!settings.Enabled) return;

                if (game == GameState.Running) _exitCheck = null;
                if (_lastKnown == GameState.Running && game == GameState.Closed)
                {
                    _exitCheck = now.AddSeconds(5);
                    _exitChecks = 0;
                }
                if (game != GameState.Unknown) _lastKnown = game;

                BackupTrigger reason;
                if (start || retry) reason = BackupTrigger.Baseline;
                else if (game == GameState.Closed && now >= _exitCheck)
                {
                    // Allow a second pass for delayed Steam synchronization.
                    _exitCheck = ++_exitChecks < 2 ? now.AddSeconds(20) : null;
                    reason = BackupTrigger.GameExit;
                }
                else if (game == GameState.Running && now >= _next) reason = BackupTrigger.Interval;
                else return;

                _next = now.AddMinutes(settings.Minutes);
                var result = store.Automatic(reason);
                _status = new(settings, result.Latest?.CapturedUtc, result.Warning);
            }
            catch (Exception ex) when (IsFileError(ex))
            {
                _status = _status with { Error = ex.Message };
            }
        }
    }
}
