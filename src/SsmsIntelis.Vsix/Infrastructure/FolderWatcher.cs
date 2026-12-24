using System;
using System.Collections.Generic;
using System.IO;
using SsmsIntelis.Host.Snippets;

namespace SsmsIntelis.Vsix.Infrastructure
{
    /// <summary>
    /// <see cref="IFolderWatcher"/> over FileSystemWatcher (SSMS-004). <see cref="Watch"/> is called by SnippetLibrary on a background
    /// thread; a folder that does not exist gets no watcher and no error (we never create folders). Disposed with the package.
    /// </summary>
    internal sealed class FolderWatcher : IFolderWatcher
    {
        private readonly object _sync = new object();
        private readonly List<FileSystemWatcher> _watchers = new List<FileSystemWatcher>();
        private bool _disposed;

        public event Action Changed;

        public void Watch(IReadOnlyList<string> folders)
        {
            lock (_sync)
            {
                if (_disposed) return;
                DisposeWatchers();
                if (folders == null) return;
                foreach (string folder in folders)
                {
                    try
                    {
                        if (string.IsNullOrWhiteSpace(folder) || !Directory.Exists(folder)) continue;
                        var w = new FileSystemWatcher(folder, "*.json")
                        {
                            IncludeSubdirectories = false,
                            NotifyFilter = NotifyFilters.FileName | NotifyFilters.LastWrite | NotifyFilters.Size,
                        };
                        w.Created += OnEvent;
                        w.Changed += OnEvent;
                        w.Deleted += OnEvent;
                        w.Renamed += OnRenamed;
                        w.Error += OnError;
                        w.EnableRaisingEvents = true;
                        _watchers.Add(w);
                    }
                    catch (Exception ex)
                    {
                        // A folder on an unavailable share or without access: no watcher, the next reload still reads what it can.
                        Log.Info("snippets-watch-failed\t" + ex.GetType().Name);
                    }
                }
            }
        }

        private void OnEvent(object sender, FileSystemEventArgs e) => Raise();

        private void OnRenamed(object sender, RenamedEventArgs e) => Raise();

        private void OnError(object sender, ErrorEventArgs e)
        {
            Log.Info("snippets-watch-error\t" + (e.GetException()?.GetType().Name ?? "unknown"));
            Raise();
        }

        private void Raise()
        {
            try { Changed?.Invoke(); }
            catch (Exception ex) { Log.Error("FolderWatcher.Changed", ex); }
        }

        private void DisposeWatchers()
        {
            foreach (var w in _watchers)
            {
                try
                {
                    w.EnableRaisingEvents = false;
                    w.Created -= OnEvent;
                    w.Changed -= OnEvent;
                    w.Deleted -= OnEvent;
                    w.Renamed -= OnRenamed;
                    w.Error -= OnError;
                    w.Dispose();
                }
                catch (Exception ex)
                {
                    Log.Error("FolderWatcher.Dispose", ex);
                }
            }

            _watchers.Clear();
        }

        public void Dispose()
        {
            lock (_sync)
            {
                if (_disposed) return;
                _disposed = true;
                DisposeWatchers();
            }
        }
    }
}
