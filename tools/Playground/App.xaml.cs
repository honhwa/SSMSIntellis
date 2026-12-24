using System;
using System.Windows;
using System.Windows.Threading;

namespace SsmsIntelis.Playground
{
    /// <summary>Application entry. Last-resort guard: nothing escapes the dispatcher.</summary>
    public partial class App : Application
    {
        /// <summary>Command line arguments (used by the --shot mode).</summary>
        public static string[] Args { get; private set; } = new string[0];

        protected override void OnStartup(StartupEventArgs e)
        {
            Args = e.Args ?? new string[0];
            DispatcherUnhandledException += OnUnhandled;
            AppDomain.CurrentDomain.UnhandledException += (s, a) => PlaygroundLog.Error(a.ExceptionObject as Exception);
            base.OnStartup(e);
        }

        private static void OnUnhandled(object sender, DispatcherUnhandledExceptionEventArgs e)
        {
            PlaygroundLog.Error(e.Exception);
            e.Handled = true;
        }
    }
}
