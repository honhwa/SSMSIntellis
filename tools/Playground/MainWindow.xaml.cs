using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Text;
using System.Windows;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using ICSharpCode.AvalonEdit.Document;
using ICSharpCode.AvalonEdit.Highlighting;
using ICSharpCode.AvalonEdit.Highlighting.Xshd;
using Microsoft.Win32;
using SsmsIntelis.Core.Catalog;
using SsmsIntelis.Core.Completion;
using SsmsIntelis.Core.Lexing;
using SsmsIntelis.Core.Text;
using SsmsIntelis.TestKit;

namespace SsmsIntelis.Playground
{
    /// <summary>
    /// Playground host: AvalonEdit editor on the left, engine panels on the right. UI thread only.
    /// Every event handler is wrapped so the tool never crashes.
    /// </summary>
    public partial class MainWindow : Window
    {
        private const string SampleText =
            "SELECT c.FirstName, o.OrderDate\r\n" +
            "FROM dbo.Customers c\r\n" +
            "JOIN dbo.Orders o ON o.CustomerId = c.CustomerId\r\n" +
            "WHERE o.Status = 1 -- open orders\r\n" +
            "ORDER BY o.OrderDate DESC;\r\n" +
            "SELECT c.";

        private readonly RollingStats _applyStats = new RollingStats(200);
        private readonly RollingStats _getStats = new RollingStats(200);
        private readonly CompletionOptions _options = new CompletionOptions();
        private readonly List<Exception> _errors = new List<Exception>();
        private DocumentState _state;
        private CompletionResult _lastResult;
        private int _lastResultVersion = -1;
        private string _typeSummary = "";
        private bool _ready;
        private bool _suspendRefresh;
        private bool _refreshQueued;
        private bool _typing;
        private double _typeTotalUs;
        private double _typeMaxUs;
        private int _typeCount;

        public MainWindow()
        {
            InitializeComponent();
            try
            {
                _options.ErrorSink = OnEngineError;
                SetupHighlighting();
                foreach (var l in PlaygroundLog.All) LogText.AppendText(l + Environment.NewLine);
                PlaygroundLog.Added += OnLogAdded;

                var doc = Editor.Document;
                doc.Text = SampleText;
                InitState();
                doc.Changed += OnDocumentChanged;
                Editor.TextArea.Caret.PositionChanged += (s, e) => Guard(() => { UpdateCaretText(); QueueRefresh(); });
                Editor.TextArea.PreviewKeyDown += OnEditorPreviewKeyDown;
                Editor.TextArea.Caret.Offset = doc.TextLength;
                Closed += (s, e) => Guard(() => { _state?.Dispose(); _state = null; });
                ContentRendered += OnContentRendered;
            }
            catch (Exception ex)
            {
                PlaygroundLog.Error(ex);
            }
            _ready = true;
        }

        // ---------------------------------------------------------------- setup

        private void SetupHighlighting()
        {
            try
            {
                using (var s = typeof(MainWindow).Assembly.GetManifestResourceStream("SsmsIntelis.Playground.Sql.xshd"))
                using (var r = System.Xml.XmlReader.Create(s))
                    Editor.SyntaxHighlighting = HighlightingLoader.Load(r, HighlightingManager.Instance);
            }
            catch (Exception ex)
            {
                PlaygroundLog.Error(ex);
            }
        }

        private void InitState()
        {
            try
            {
                _state?.Dispose();
                _state = null;
                _state = new DocumentState(Snapshot());
            }
            catch (Exception ex)
            {
                _state = null;
                PlaygroundLog.Error(ex);
            }
        }

        private AvalonTextSource Snapshot() => new AvalonTextSource(Editor.Document.CreateSnapshot());

        private void OnContentRendered(object sender, EventArgs e)
        {
            ContentRendered -= OnContentRendered;
            Guard(() =>
            {
                UpdateCaretText();
                Refresh();
                var args = App.Args;
                for (int i = 0; i + 1 < args.Length; i++)
                    if (args[i] == "--shot") RunShotMode(args[i + 1]);
                    else if (args[i] == "--typefile") RunTypeMode(args[i + 1]);
            });
        }

        /// <summary>Smoke test: types a file, writes the summary next to it as .typed.txt and exits.</summary>
        private async void RunTypeMode(string path)
        {
            try
            {
                await TypeFileAsync(path);
                File.WriteAllText(path + ".typed.txt", _typeSummary + Environment.NewLine + "tokens=" + _state?.Tokens.Count
                    + " docLen=" + Editor.Document.TextLength + " errors=" + PlaygroundLog.LastError);
            }
            catch (Exception ex) { PlaygroundLog.Error(ex); }
            Application.Current.Shutdown();
        }

        /// <summary>Selects the Tokens tab, renders the window to a PNG and exits. Used for the PLAY-001 screenshot.</summary>
        private void RunShotMode(string path)
        {
            Tabs.SelectedIndex = 2;
            Dispatcher.BeginInvoke(DispatcherPriority.ApplicationIdle, new Action(() => Guard(() =>
            {
                UpdateLayout();
                int w = (int)ActualWidth, h = (int)ActualHeight;
                var rtb = new RenderTargetBitmap(w, h, 96, 96, PixelFormats.Pbgra32);
                rtb.Render((Visual)Content);
                var enc = new PngBitmapEncoder();
                enc.Frames.Add(BitmapFrame.Create(rtb));
                Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(path)));
                using (var fs = File.Create(path)) enc.Save(fs);
                Application.Current.Shutdown();
            })));
        }

        // ---------------------------------------------------------------- change tracking

        private void OnDocumentChanged(object sender, DocumentChangeEventArgs e)
        {
            Guard(() =>
            {
                if (_state == null)
                {
                    InitState();
                }
                else
                {
                    var src = Snapshot();
                    var change = new TextChange(e.Offset, e.RemovalLength, e.InsertionLength);
                    long t0 = Stopwatch.GetTimestamp();
                    try
                    {
                        _state.ApplyChange(src, change);
                        double us = Micros(Stopwatch.GetTimestamp() - t0);
                        _applyStats.Add(us);
                        if (_typing)
                        {
                            _typeTotalUs += us;
                            if (us > _typeMaxUs) _typeMaxUs = us;
                            _typeCount++;
                        }
                    }
                    catch (Exception ex)
                    {
                        PlaygroundLog.Error(ex);
                        try { _state.Reset(src); } catch (Exception) { InitState(); }
                    }
                }
                if (!_suspendRefresh) QueueRefresh();
            });
        }

        private static double Micros(long ticks) => ticks * 1000000.0 / Stopwatch.Frequency;

        private void QueueRefresh()
        {
            if (_refreshQueued || _suspendRefresh) return;
            _refreshQueued = true;
            Dispatcher.BeginInvoke(DispatcherPriority.Background, new Action(() =>
            {
                _refreshQueued = false;
                Guard(Refresh);
            }));
        }

        // ---------------------------------------------------------------- refresh

        private void OnEngineError(Exception ex)
        {
            _errors.Add(ex);
            PlaygroundLog.Error(ex);
        }

        private void Refresh()
        {
            if (!_ready) return;
            if (_state == null) InitState();
            if (_state == null)
            {
                StatusText.Text = "Document state unavailable: " + PlaygroundLog.LastError;
                return;
            }

            int caret = Math.Max(0, Math.Min(Editor.CaretOffset, _state.Text.Length));
            _errors.Clear();
            _options.Ranked = RankedBox.IsChecked == true;
            ISchemaCatalog catalog = CatalogBox.SelectedIndex == 0 ? Fixture.IntelisTest : null;

            long t0 = Stopwatch.GetTimestamp();
            CompletionResult result = CompletionEngine.GetCompletions(_state, caret, catalog, _options);
            _getStats.Add(Micros(Stopwatch.GetTimestamp() - t0));
            _lastResult = result;
            _lastResultVersion = _state.Version;

            UpdateCompletions(result);
            UpdateContext(result);
            UpdateTokens(caret);
            UpdateTimings();

            if (_errors.Count > 0)
                StatusText.Text = "Engine error: " + _errors[0].GetType().Name + " - " + _errors[0].Message + " (see Log)";
            else
                StatusText.Text = (result?.Items?.Count ?? 0) + " items";
        }

        private void UpdateCompletions(CompletionResult result)
        {
            var rows = new List<CompletionRow>();
            if (result?.Items != null)
            {
                foreach (var item in result.Items)
                    rows.Add(new CompletionRow
                    {
                        DisplayText = item.DisplayText,
                        Kind = item.Kind.ToString(),
                        Detail = item.Detail,
                        Score = item.Score,
                        InsertText = item.InsertText,
                    });
            }
            CompletionList.ItemsSource = rows;
            if (rows.Count > 0) CompletionList.SelectedIndex = 0;
        }

        private void UpdateContext(CompletionResult result)
        {
            var rows = new List<ContextRow>();
            if (_errors.Count > 0)
            {
                rows.Add(new ContextRow { Name = "Error", Value = _errors[0].GetType().Name + ": " + _errors[0].Message });
                rows.Add(new ContextRow { Name = "", Value = "(engine stage not implemented yet; see Log tab)" });
            }
            var c = result?.Context ?? CompletionContext.None;
            rows.Add(new ContextRow { Name = "Kind", Value = c.Kind.ToString() });
            rows.Add(new ContextRow { Name = "Allowed", Value = c.Allowed.ToString() });
            rows.Add(new ContextRow { Name = "Clause", Value = c.Clause.ToString() });
            rows.Add(new ContextRow { Name = "Filter", Value = Quote(c.Filter) + (c.FilterIsBracketed ? "  (bracketed)" : "") });
            rows.Add(new ContextRow { Name = "ReplaceSpan", Value = DescribeSpan(c.ReplaceSpan) });
            rows.Add(new ContextRow { Name = "Qualifier", Value = c.Qualifier == null ? "(none)" : c.Qualifier.ToString() });
            rows.Add(new ContextRow { Name = "TargetObject", Value = c.TargetObject == null ? "(none)" : c.TargetObject.ToString() });
            rows.Add(new ContextRow { Name = "UsedNames", Value = c.UsedNames == null || c.UsedNames.Count == 0 ? "(none)" : string.Join(", ", c.UsedNames) });
            rows.Add(new ContextRow { Name = "AllowedKeywords", Value = c.AllowedKeywords == null ? "0" : c.AllowedKeywords.Count.ToString(CultureInfo.InvariantCulture) });
            rows.Add(new ContextRow { Name = "Statement tokens", Value = c.StatementFirstToken + " .. " + c.StatementLastToken });
            rows.Add(new ContextRow { Name = "CaretTokenIndex", Value = c.CaretTokenIndex.ToString(CultureInfo.InvariantCulture) });
            ContextList.ItemsSource = rows;
        }

        private string DescribeSpan(TextSpan span)
        {
            string text = "";
            try
            {
                if (span.Start >= 0 && span.End <= _state.Text.Length)
                    text = Quote(Editor.Document.GetText(span.Start, span.Length));
            }
            catch (Exception)
            {
            }
            return "[" + span.Start + ", " + span.Length + "]  " + text;
        }

        private static string Quote(string s) => s == null ? "(null)" : "\"" + Escape(s, 80) + "\"";

        private static string Escape(string s, int max)
        {
            var sb = new StringBuilder();
            foreach (char ch in s)
            {
                if (sb.Length >= max) { sb.Append("..."); break; }
                if (ch == '\r') sb.Append("\\r");
                else if (ch == '\n') sb.Append("\\n");
                else if (ch == '\t') sb.Append("\\t");
                else sb.Append(ch);
            }
            return sb.ToString();
        }

        private void UpdateTokens(int caret)
        {
            var rows = new List<TokenRow>();
            try
            {
                var tokens = _state.Tokens;
                int count = tokens.Count;
                int at = tokens.FindIndexAtOrBefore(caret);
                int center = at < 0 ? 0 : at;
                int from = Math.Max(0, center - 20);
                int to = Math.Min(count, from + 40);
                from = Math.Max(0, to - 40);
                for (int i = from; i < to; i++)
                {
                    Token t = tokens[i];
                    rows.Add(new TokenRow
                    {
                        Index = i,
                        Kind = t.Kind.ToString(),
                        Flags = t.Flags == TokenFlags.None ? "" : t.Flags.ToString(),
                        Keyword = t.Keyword == Keyword.None ? "" : t.Keyword.ToString(),
                        Span = t.Start + "+" + t.Length,
                        Text = Escape(TokenText.GetString(_state.Text, in t), 60),
                        IsCaret = i == at,
                    });
                }
            }
            catch (Exception ex)
            {
                PlaygroundLog.Error(ex);
                rows.Add(new TokenRow { Index = -1, Kind = "Error", Text = ex.GetType().Name + ": " + ex.Message });
            }
            TokenList.ItemsSource = rows;
            if (rows.Count > 0)
            {
                var caretRow = rows.Find(r => r.IsCaret);
                if (caretRow != null) TokenList.ScrollIntoView(caretRow);
            }
        }

        private void UpdateTimings()
        {
            var sb = new StringBuilder();
            sb.AppendLine("ApplyChange     " + _applyStats.Describe());
            sb.AppendLine("GetCompletions  " + _getStats.Describe());
            sb.AppendLine();
            if (_state != null)
                sb.AppendLine("Document: " + _state.Text.Length + " chars, " + _state.Tokens.Count + " tokens, version " + _state.Version);
            if (_typeSummary.Length > 0)
            {
                sb.AppendLine();
                sb.AppendLine("Type file: " + _typeSummary);
            }
            TimingsText.Text = sb.ToString();
        }

        private void UpdateCaretText()
        {
            var loc = Editor.TextArea.Caret.Location;
            CaretText.Text = "Ln " + loc.Line + ", Col " + loc.Column + "  offset " + Editor.CaretOffset;
        }

        // ---------------------------------------------------------------- input

        private void OnEditorPreviewKeyDown(object sender, KeyEventArgs e)
        {
            Guard(() =>
            {
                bool ctrl = (Keyboard.Modifiers & ModifierKeys.Control) != 0;
                if (ctrl && e.Key == Key.Space)
                {
                    e.Handled = true;
                    Tabs.SelectedIndex = 0;
                    Refresh();
                }
                else if (ctrl && e.Key == Key.Down)
                {
                    e.Handled = true;
                    FocusCompletionList();
                }
            });
        }

        private void FocusCompletionList()
        {
            if (CompletionList.Items.Count == 0) return;
            if (CompletionList.SelectedIndex < 0) CompletionList.SelectedIndex = 0;
            Tabs.SelectedIndex = 0;
            CompletionList.UpdateLayout();
            var item = CompletionList.ItemContainerGenerator.ContainerFromIndex(CompletionList.SelectedIndex) as UIElement;
            (item ?? CompletionList).Focus();
        }

        private void OnCompletionKeyDown(object sender, KeyEventArgs e)
        {
            Guard(() =>
            {
                if (e.Key == Key.Enter || e.Key == Key.Tab)
                {
                    e.Handled = true;
                    AcceptSelected();
                }
                else if (e.Key == Key.Escape)
                {
                    e.Handled = true;
                    Editor.Focus();
                }
            });
        }

        private void OnCompletionDoubleClick(object sender, MouseButtonEventArgs e) => Guard(AcceptSelected);

        /// <summary>Replaces ReplaceSpan with InsertText of the selected item.</summary>
        private void AcceptSelected()
        {
            var row = CompletionList.SelectedItem as CompletionRow;
            if (row == null || _lastResult == null || _state == null) return;
            if (_lastResultVersion != _state.Version)
            {
                StatusText.Text = "Completions are stale; press Ctrl+Space";
                return;
            }
            TextSpan span = _lastResult.Context.ReplaceSpan;
            var doc = Editor.Document;
            if (span.Start < 0 || span.End > doc.TextLength) return;
            string insert = row.InsertText ?? row.DisplayText ?? "";
            doc.Replace(span.Start, span.Length, insert);
            Editor.CaretOffset = span.Start + insert.Length;
            Editor.Focus();
        }

        private void OnOptionChanged(object sender, RoutedEventArgs e)
        {
            if (!_ready) return;
            Guard(Refresh);
        }

        // ---------------------------------------------------------------- files

        private static string PickFile()
        {
            var dlg = new OpenFileDialog { Filter = "SQL files (*.sql)|*.sql|All files (*.*)|*.*" };
            return dlg.ShowDialog() == true ? dlg.FileName : null;
        }

        private void OnLoadFile(object sender, RoutedEventArgs e)
        {
            Guard(() =>
            {
                string path = PickFile();
                if (path == null) return;
                Editor.Document.Text = File.ReadAllText(path);
                Editor.CaretOffset = Editor.Document.TextLength;
                StatusText.Text = "Loaded " + Path.GetFileName(path);
            });
        }

        private async void OnTypeFile(object sender, RoutedEventArgs e)
        {
            string path = null;
            try { path = PickFile(); } catch (Exception ex) { PlaygroundLog.Error(ex); }
            if (path != null) await TypeFileAsync(path);
        }

        private async System.Threading.Tasks.Task TypeFileAsync(string path)
        {
            if (_typing) return;
            try
            {
                string text = File.ReadAllText(path);
                var doc = Editor.Document;
                int oldLimit = doc.UndoStack.SizeLimit;
                _typing = true;
                _suspendRefresh = true;
                Editor.IsReadOnly = true;
                doc.UndoStack.SizeLimit = 0;
                try
                {
                    doc.Text = "";
                    _typeTotalUs = 0;
                    _typeMaxUs = 0;
                    _typeCount = 0;
                    var sw = Stopwatch.StartNew();
                    for (int i = 0; i < text.Length; i++)
                    {
                        doc.Insert(doc.TextLength, text[i].ToString());
                        if ((i & 1023) == 1023)
                        {
                            StatusText.Text = "Typing " + (i + 1) + " / " + text.Length;
                            await Dispatcher.Yield(DispatcherPriority.Background);
                        }
                    }
                    sw.Stop();
                    _typeSummary = Path.GetFileName(path) + ": " + text.Length + " chars, ApplyChange total "
                        + (_typeTotalUs / 1000.0).ToString("F2", CultureInfo.InvariantCulture) + " ms, max "
                        + _typeMaxUs.ToString("F1", CultureInfo.InvariantCulture) + " us, avg "
                        + (_typeCount == 0 ? 0 : _typeTotalUs / _typeCount).ToString("F1", CultureInfo.InvariantCulture)
                        + " us (wall " + sw.ElapsedMilliseconds + " ms incl. editor)";
                    TypeResult.Text = "Typed " + text.Length + " chars: total " + (_typeTotalUs / 1000.0).ToString("F2", CultureInfo.InvariantCulture)
                        + " ms, max " + _typeMaxUs.ToString("F1", CultureInfo.InvariantCulture) + " us";
                }
                finally
                {
                    _typing = false;
                    _suspendRefresh = false;
                    Editor.IsReadOnly = false;
                    try { doc.UndoStack.SizeLimit = oldLimit; } catch (Exception) { }
                    Editor.CaretOffset = doc.TextLength;
                    Refresh();
                }
            }
            catch (Exception ex)
            {
                PlaygroundLog.Error(ex);
                StatusText.Text = "Type file failed: " + ex.Message;
            }
        }

        // ---------------------------------------------------------------- misc

        private void OnLogAdded(string line)
        {
            try
            {
                LogText.AppendText(line + Environment.NewLine);
                LogText.ScrollToEnd();
            }
            catch (Exception)
            {
            }
        }

        private static void Guard(Action action)
        {
            try
            {
                action();
            }
            catch (Exception ex)
            {
                PlaygroundLog.Error(ex);
            }
        }
    }
}
