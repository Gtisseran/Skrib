using System;
using System.IO;

namespace Skrib;

/// <summary>
/// Realtime subscription to the file being edited, so a change made by another program (an
/// editor, a sync client, a script) is noticed while the document is open. Records only the
/// last time the file was seen changed: deciding what to do with it is the window's job.
/// Deliberately free of any WinUI dependency so the rules stay verifiable headlessly (same
/// contract as SafeFileWriter / DraftFile).
/// </summary>
public sealed class FileWatcher : IDisposable
{
    private FileSystemWatcher? _watcher;

    /// <summary>When another program last touched a watched file; null while nothing changed.</summary>
    public DateTime? LastExternalChange { get; private set; }

    /// <summary>
    /// The version now on screen has been read back: forgets the pending change without
    /// restarting the watch (a rewrite that lands during the reload is still reported).
    /// </summary>
    public void ClearPendingChange()
    {
        LastExternalChange = null;
    }

    /// <summary>
    /// Starts watching <paramref name="path"/>. Anything that stops a watch from starting
    /// (an untitled document, a network path the system cannot watch) leaves it inactive:
    /// the reload feature simply never reports anything.
    /// </summary>
    public void Watch(string? path)
    {
        Stop();
        if (string.IsNullOrWhiteSpace(path)) return;
        try
        {
            string directory = Path.GetDirectoryName(path)!;
            _watcher = new FileSystemWatcher(directory, Path.GetFileName(path))
            {
                // NotifyFilter defaults cover the size and timestamp a save rewrites.
                NotifyFilter = NotifyFilters.LastWrite | NotifyFilters.Size | NotifyFilters.FileName,
                IncludeSubdirectories = false,
                // The window compares timestamps itself; the buffer only has to not overflow.
                EnableRaisingEvents = true,
            };
            _watcher.Changed += OnChanged;
            _watcher.Created += OnChanged;
            _watcher.Renamed += OnChanged;
        }
        catch (Exception)
        {
            // No watch: the document opens normally, it simply cannot report outside edits.
            Stop();
        }
    }

    private void OnChanged(object sender, FileSystemEventArgs e)
    {
        LastExternalChange = DateTime.UtcNow;
    }

    /// <summary>Stops the watch and forgets the pending change (a document was replaced).</summary>
    public void Stop()
    {
        if (_watcher is not null)
        {
            _watcher.EnableRaisingEvents = false;
            _watcher.Changed -= OnChanged;
            _watcher.Created -= OnChanged;
            _watcher.Renamed -= OnChanged;
            _watcher.Dispose();
            _watcher = null;
        }
        LastExternalChange = null;
    }

    public bool IsWatching => _watcher is not null;

    public void Dispose() => Stop();
}
