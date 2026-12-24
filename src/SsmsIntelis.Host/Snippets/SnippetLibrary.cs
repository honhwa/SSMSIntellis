using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using System.Threading;
using SsmsIntelis.Core.Snippets;
using SsmsIntelis.Host.Options;

namespace SsmsIntelis.Host.Snippets
{
    /// <summary>Read-only file access for snippet folders. Called on a background thread only. Must never create anything.</summary>
    public interface ISnippetFileSystem
    {
        /// <summary>True when the folder exists.</summary>
        bool DirectoryExists(string folder);
        /// <summary>Full paths of the <c>*.json</c> files directly in the folder (not recursive).</summary>
        IReadOnlyList<string> GetJsonFiles(string folder);
        /// <summary>The whole text of a file (UTF-8).</summary>
        string ReadAllText(string path);
    }

    /// <summary>Watches snippet folders; the adapter (SSMS-004) wraps a FileSystemWatcher.</summary>
    public interface IFolderWatcher : IDisposable
    {
        /// <summary>Raised (on any thread) after a file in a watched folder was created, changed, renamed or deleted.</summary>
        event Action? Changed;
        /// <summary>Replaces the watched folders (empty = watch nothing). Folders that do not exist are skipped. Called on a background thread.</summary>
        void Watch(IReadOnlyList<string> folders);
    }

    /// <summary><see cref="ISnippetFileSystem"/> over System.IO (read-only).</summary>
    public sealed class PhysicalSnippetFileSystem : ISnippetFileSystem
    {
        /// <inheritdoc />
        public bool DirectoryExists(string folder) => Directory.Exists(folder);

        /// <inheritdoc />
        public IReadOnlyList<string> GetJsonFiles(string folder) => Directory.GetFiles(folder, "*.json", SearchOption.TopDirectoryOnly);

        /// <inheritdoc />
        public string ReadAllText(string path) => File.ReadAllText(path, new UTF8Encoding(false));
    }

    /// <summary>
    /// Snippet layers default, team, user (a higher layer replaces a name). All disk access, parsing and merging run on a background
    /// thread; <see cref="Current"/> is an immutable catalog swapped atomically. Never creates folders (phase4 §5, P-19).
    /// </summary>
    public sealed class SnippetLibrary : IDisposable
    {
        /// <summary>Debounce between the last watcher event and the reload.</summary>
        public const int DefaultDebounceMs = 500;

        private readonly ISnippetFileSystem _fs;
        private readonly IFolderWatcher? _watcher;
        private readonly Action<string> _sink;
        private readonly Action<Action> _background;
        private readonly int _debounceMs;
        private readonly object _sync = new object();
        private readonly Timer _timer;
        private volatile SnippetCatalog _current = SnippetCatalog.Empty;
        private string[] _folders = new string[0];
        private bool _configured;
        private bool _running;
        private bool _again;
        private bool _disposed;

        /// <summary>Creates a library; nothing happens until <see cref="Configure"/>.</summary>
        /// <param name="fileSystem">Read-only file access.</param>
        /// <param name="watcher">Folder watcher, or null for none.</param>
        /// <param name="errorSink">Receives one message per file problem.</param>
        /// <param name="debounceMs">Quiet time after the last watcher event before reloading.</param>
        /// <param name="background">Runs a work item off the calling thread; default the thread pool.</param>
        public SnippetLibrary(ISnippetFileSystem fileSystem, IFolderWatcher? watcher = null, Action<string>? errorSink = null,
            int debounceMs = DefaultDebounceMs, Action<Action>? background = null)
        {
            _fs = fileSystem ?? throw new ArgumentNullException(nameof(fileSystem));
            _watcher = watcher;
            _sink = errorSink ?? (_ => { });
            _debounceMs = debounceMs < 0 ? 0 : debounceMs;
            _background = background ?? (a => ThreadPool.QueueUserWorkItem(_ => a()));
            _timer = new Timer(_ => OnDebounced(), null, Timeout.Infinite, Timeout.Infinite);
            if (_watcher != null) _watcher.Changed += OnWatcherChanged;
        }

        /// <summary>The published catalog (empty until the first load completes). Never blocks.</summary>
        public SnippetCatalog Current => _current;

        /// <summary>Raised on the background thread after a new catalog was published.</summary>
        public event Action<SnippetCatalog>? Reloaded;

        /// <summary>
        /// Applies the folder options and schedules a background reload when they changed (or on the first call). With snippets
        /// disabled no folder is read or watched and only the defaults are published.
        /// </summary>
        public void Configure(IntelisOptions options)
        {
            if (options == null) return;
            IntelisOptions o = options.Validate();
            string[] folders = o.SnippetsEnabled ? Distinct(o.TeamSnippetFolder, o.UserSnippetFolder) : new string[0];
            lock (_sync)
            {
                if (_disposed) return;
                if (_configured && SameFolders(_folders, folders)) return;
                _folders = folders;
                _configured = true;
            }

            QueueLoad();
        }

        /// <summary>Schedules a background reload now (no debounce).</summary>
        public void Reload() => QueueLoad();

        private void OnWatcherChanged()
        {
            try
            {
                lock (_sync)
                {
                    if (_disposed || !_configured) return;
                    _timer.Change(_debounceMs, Timeout.Infinite);
                }
            }
            catch (ObjectDisposedException) { }
            catch (Exception ex) { Report("snippets: watcher event failed: " + ex.Message); }
        }

        private void OnDebounced() => QueueLoad();

        private void QueueLoad()
        {
            lock (_sync)
            {
                if (_disposed) return;
                if (_running) { _again = true; return; }
                _running = true;
            }

            try { _background(LoadLoop); }
            catch (Exception ex)
            {
                lock (_sync) { _running = false; }
                Report("snippets: cannot start reload: " + ex.Message);
            }
        }

        private void LoadLoop()
        {
            while (true)
            {
                try { LoadOnce(); }
                catch (Exception ex) { Report("snippets: reload failed: " + ex.GetType().Name + ": " + ex.Message); }
                lock (_sync)
                {
                    if (_again && !_disposed) { _again = false; continue; }
                    _running = false;
                    return;
                }
            }
        }

        private void LoadOnce()
        {
            string[] folders;
            lock (_sync) { folders = _folders; }
            try { _watcher?.Watch(folders); }
            catch (Exception ex) { Report("snippets: watch failed: " + ex.Message); }

            var layers = new List<SnippetCatalog> { SnippetCatalog.Default };
            for (int i = 0; i < folders.Length; i++)
            {
                SnippetCatalog layer = LoadFolder(folders[i]);
                if (layer.Items.Count > 0) layers.Add(layer);
            }

            SnippetCatalog merged = layers.Count == 1 ? layers[0] : SnippetCatalog.Merge(layers.ToArray());
            _current = merged;
            try { Reloaded?.Invoke(merged); }
            catch (Exception ex) { Report("snippets: reload handler failed: " + ex.Message); }
        }

        private SnippetCatalog LoadFolder(string folder)
        {
            try
            {
                if (!_fs.DirectoryExists(folder)) return SnippetCatalog.Empty;
                var files = new List<string>(_fs.GetJsonFiles(folder));
                files.Sort(StringComparer.OrdinalIgnoreCase);
                var parts = new List<SnippetCatalog>(files.Count);
                for (int i = 0; i < files.Count; i++)
                {
                    string path = files[i];
                    try
                    {
                        string text = _fs.ReadAllText(path);
                        parts.Add(SnippetCatalog.Parse(text, m => Report("snippets: " + path + ": " + m)));
                    }
                    catch (Exception ex)
                    {
                        Report("snippets: " + path + ": " + ex.GetType().Name + ": " + ex.Message);
                    }
                }

                return parts.Count == 0 ? SnippetCatalog.Empty : SnippetCatalog.Merge(parts.ToArray());
            }
            catch (Exception ex)
            {
                Report("snippets: " + folder + ": " + ex.GetType().Name + ": " + ex.Message);
                return SnippetCatalog.Empty;
            }
        }

        private static string[] Distinct(string team, string user)
        {
            var list = new List<string>(2);
            if (!string.IsNullOrWhiteSpace(team)) list.Add(team);
            if (!string.IsNullOrWhiteSpace(user) && !string.Equals(user, team, StringComparison.OrdinalIgnoreCase)) list.Add(user);
            return list.ToArray();
        }

        private static bool SameFolders(string[] a, string[] b)
        {
            if (a.Length != b.Length) return false;
            for (int i = 0; i < a.Length; i++) if (!string.Equals(a[i], b[i], StringComparison.OrdinalIgnoreCase)) return false;
            return true;
        }

        private void Report(string message)
        {
            try { _sink(message); } catch { }
        }

        /// <summary>Stops watching and timers; the last catalog stays readable.</summary>
        public void Dispose()
        {
            lock (_sync)
            {
                if (_disposed) return;
                _disposed = true;
            }

            try { if (_watcher != null) _watcher.Changed -= OnWatcherChanged; } catch { }
            try { _timer.Dispose(); } catch { }
            try { _watcher?.Dispose(); } catch { }
        }
    }
}
