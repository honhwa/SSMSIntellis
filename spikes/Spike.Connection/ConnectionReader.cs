using System;
using System.Collections.Specialized;
using System.Diagnostics;
using System.Security;
using System.Text;
using Microsoft.SqlServer.Management.UI.VSIntegration.Editors;
using Microsoft.VisualStudio;
using Microsoft.VisualStudio.Shell;
using Microsoft.VisualStudio.Shell.Interop;

namespace Spike.Connection
{
    /// <summary>Connection key + diagnostic fields read from one UIConnectionInfo. Never holds a password (length only).</summary>
    internal sealed class ConnSnapshot
    {
        public static readonly ConnSnapshot None = new ConnSnapshot { State = "none" };

        public string State;          // ok | none (no connection object) | err
        public string Server;
        public string Database;       // AdvancedOptions["DATABASE"]
        public int? AuthType;
        public string User;
        public string Error;
        public string Full;           // extra fields for "full" reads

        public string Key => State == "ok" ? Server + "|" + Database + "|" + AuthType + "|" + User : "<" + State + ">";

        public override string ToString()
        {
            if (State != "ok") return "state=" + State + (Error != null ? "\terr=" + Error : "");
            return "server=" + Server + "\tdb=" + Database + "\tauth=" + AuthType + "\tuser=" + User + (Full != null ? "\t" + Full : "");
        }
    }

    /// <summary>
    /// All connection reads. Compile-time types used: IScriptFactory and CurrentlyActiveWndConnectionInfo (SqlWorkbench.Interfaces).
    /// Everything else (ServiceCache in SqlPackageBase, UIConnectionInfo in RegSvrEnum, editor controls in SqlEditors,
    /// ISqlEditorService) goes through <see cref="Reflect"/>.
    /// </summary>
    internal sealed class ConnectionReader
    {
        private const string VsIntegrationNs = "Microsoft.SqlServer.Management.UI.VSIntegration.";

        private Func<object> _serviceCacheScriptFactory;   // path A
        private IScriptFactory _globalScriptFactory;        // path B (typed, via GetGlobalService(typeof(IScriptFactory)))
        private bool _identityLogged;

        public object SqlEditorService { get; private set; }
        public Type SqlEditorServiceInterface { get; private set; }

        /// <summary>Resolve services and types. UI thread (GetGlobalService).</summary>
        public void Initialize()
        {
            ThreadHelper.ThrowIfNotOnUIThread();

            var sw = Stopwatch.StartNew();
            var serviceCache = Reflect.FindLoadedType("SqlPackageBase", VsIntegrationNs + "ServiceCache");
            _serviceCacheScriptFactory = serviceCache != null ? Reflect.StaticGetter(serviceCache, "ScriptFactory") : null;
            SpikeLog.Write("init-servicecache",
                "type=" + (serviceCache?.AssemblyQualifiedName ?? "<not found in loaded assemblies>") +
                "\tgetter=" + (_serviceCacheScriptFactory != null ? "1" : "0") + "\tms=" + sw.Elapsed.TotalMilliseconds.ToString("0.000"));

            sw.Restart();
            _globalScriptFactory = Package.GetGlobalService(typeof(IScriptFactory)) as IScriptFactory;
            object viaCache = null;
            try { viaCache = _serviceCacheScriptFactory?.Invoke(); } catch (Exception ex) { SpikeLog.Write("init-scriptfactory-a-failed", ex.GetType().Name + ": " + ex.Message); }
            SpikeLog.Write("init-scriptfactory",
                "globalService=" + (_globalScriptFactory?.GetType().AssemblyQualifiedName ?? "<null>") +
                "\tserviceCache=" + (viaCache?.GetType().FullName ?? "<null>") +
                "\tsameInstance=" + (viaCache != null && ReferenceEquals(viaCache, _globalScriptFactory) ? "1" : "0") +
                "\tms=" + sw.Elapsed.TotalMilliseconds.ToString("0.000"));

            sw.Restart();
            SqlEditorServiceInterface = Reflect.FindLoadedType("SqlWorkbench.Interfaces", VsIntegrationNs + "ISqlEditorService");
            var sType = Reflect.FindLoadedType("SqlWorkbench.Interfaces", VsIntegrationNs + "SSqlEditorService");
            object svc = null;
            if (sType != null) svc = Package.GetGlobalService(sType);
            if (svc == null && SqlEditorServiceInterface != null) svc = Package.GetGlobalService(SqlEditorServiceInterface);
            if (svc != null && SqlEditorServiceInterface != null && !SqlEditorServiceInterface.IsInstanceOfType(svc)) svc = null;
            SqlEditorService = svc;
            SpikeLog.Write("init-sqleditorservice",
                "ISqlEditorService=" + (SqlEditorServiceInterface != null ? "found" : "<missing>") +
                "\tSSqlEditorService=" + (sType != null ? "found" : "<missing>") +
                "\tinstance=" + (svc?.GetType().AssemblyQualifiedName ?? "<null>") + "\tms=" + sw.Elapsed.TotalMilliseconds.ToString("0.000"));
        }

        // ---------------------------------------------------------------- path A / B: active window

        /// <summary>Path A: ServiceCache.ScriptFactory.CurrentlyActiveWndConnectionInfo.UIConnectionInfo (reflection).</summary>
        public object ReadActiveUici(out string detail)
        {
            detail = null;
            object factory = _serviceCacheScriptFactory?.Invoke();
            if (factory == null) { detail = "scriptFactory=<null>"; return null; }
            object cawci = Reflect.Get(factory, "CurrentlyActiveWndConnectionInfo");
            if (cawci == null) { detail = "cawci=<null>"; return null; }
            return UiciFromCawci(cawci, ref detail);
        }

        /// <summary>Path B: typed IScriptFactory from GetGlobalService.</summary>
        public object ReadActiveUiciTyped(out string detail)
        {
            detail = null;
            if (_globalScriptFactory == null) { detail = "scriptFactory=<null>"; return null; }
            CurrentlyActiveWndConnectionInfo cawci = _globalScriptFactory.CurrentlyActiveWndConnectionInfo;
            if (cawci == null) { detail = "cawci=<null>"; return null; }
            return UiciFromCawci(cawci, ref detail);
        }

        private static object UiciFromCawci(object cawci, ref string detail)
        {
            // get_UIConnectionInfo indexes uiConnectionGroupInfo[0]; an empty group throws ArgumentOutOfRange.
            var group = Reflect.Get(cawci, "UIConnectionGroupInfo") as System.Collections.ICollection;
            var multi = Reflect.Get(cawci, "IsMultipleConnection");
            var live = Reflect.Get(cawci, "Live");
            detail = "cawciLive=" + live + "\tcawciMulti=" + multi + "\tgroupCount=" + (group != null ? group.Count.ToString() : "<n/a>");
            if (group != null && group.Count == 0) return null;
            return Reflect.Get(cawci, "UIConnectionInfo");
        }

        // ---------------------------------------------------------------- path C / D: per window

        // assertUi=false is ONLY for the off-UI thread probe (ConnectionMonitor.ProbeOffUiThread), so it measures SSMS's
        // real behavior instead of our own assertion. All normal paths use the default (guarded).
#pragma warning disable VSTHRD010, VSTHRD108 // guard is conditional by design (probe only)
        public static IVsWindowFrame ActiveDocumentFrame(IVsMonitorSelection monSel, bool assertUi = true)
        {
            if (assertUi) ThreadHelper.ThrowIfNotOnUIThread();
            if (monSel == null) return null;
            if (monSel.GetCurrentElementValue((uint)VSConstants.VSSELELEMID.SEID_DocumentFrame, out object v) != VSConstants.S_OK) return null;
            return v as IVsWindowFrame;
        }

        public static string FrameMoniker(IVsWindowFrame frame, bool assertUi = true)
        {
            if (assertUi) ThreadHelper.ThrowIfNotOnUIThread();
            if (frame == null) return null;
            return frame.GetProperty((int)__VSFPROPID.VSFPROPID_pszMkDocument, out object mk) == VSConstants.S_OK ? mk as string : null;
        }

        public static object FrameDocView(IVsWindowFrame frame, bool assertUi = true)
        {
            if (assertUi) ThreadHelper.ThrowIfNotOnUIThread();
            if (frame == null) return null;
            return frame.GetProperty((int)__VSFPROPID.VSFPROPID_DocView, out object dv) == VSConstants.S_OK ? dv : null;
        }
#pragma warning restore VSTHRD010, VSTHRD108

        /// <summary>Path C: docView (SqlScriptEditorControl) .Connection via ISqlToolsWindowWithConnectionState members (reflection).</summary>
        public static object ReadDocViewUici(object docView, out string detail)
        {
            detail = null;
            if (docView == null) { detail = "docView=<null>"; return null; }
            var isConnected = Reflect.Get(docView, "IsConnected");
            var editorMoniker = Reflect.Get(docView, "Moniker") as string;
            detail = "docViewType=" + docView.GetType().FullName + "\tisConnected=" + (isConnected ?? "<n/a>") +
                     "\teditorMoniker=" + (editorMoniker ?? "<n/a>");
            return Reflect.Get(docView, "Connection");
        }

        /// <summary>Path D: ISqlEditorService.GetUIConnectionInfoForSpecificQueryEditor(moniker).</summary>
        public object ReadServiceUici(string editorMoniker)
        {
            if (SqlEditorService == null || SqlEditorServiceInterface == null || editorMoniker == null) return null;
            var m = Reflect.Method1(SqlEditorServiceInterface, "GetUIConnectionInfoForSpecificQueryEditor");
            return m?.Invoke(SqlEditorService, editorMoniker);
        }

        /// <summary>ISqlEditorService.GetActiveEditorMoniker() (reads a field in SqlEditorService, no I/O).</summary>
        public string ReadServiceActiveMoniker()
        {
            if (SqlEditorService == null || SqlEditorServiceInterface == null) return null;
            var m = Reflect.Method0(SqlEditorServiceInterface, "GetActiveEditorMoniker");
            return m?.Invoke(SqlEditorService) as string;
        }

        // ---------------------------------------------------------------- UIConnectionInfo -> snapshot

        public ConnSnapshot Snapshot(object uici, bool full)
        {
            if (uici == null) return ConnSnapshot.None;
            try
            {
                if (!_identityLogged)
                {
                    _identityLogged = true;
                    var t = uici.GetType();
                    SpikeLog.Write("uici-identity",
                        "type=" + t.FullName + "\tasm=" + t.Assembly.FullName + "\tlocation=" + (t.Assembly.IsDynamic ? "<dynamic>" : t.Assembly.Location) +
                        "\tloadedRegSvrEnum=" + Reflect.DescribeLoaded("Microsoft.SqlServer.RegSvrEnum") +
                        "\tloadedConnectionInfo=" + Reflect.DescribeLoaded("Microsoft.SqlServer.ConnectionInfo"));
                }

                var s = new ConnSnapshot { State = "ok" };
                s.Server = Reflect.Get(uici, "ServerName") as string;
                s.User = Reflect.Get(uici, "UserName") as string;
                var auth = Reflect.Get(uici, "AuthenticationType");
                s.AuthType = auth is int i ? i : (int?)null;
                var adv = Reflect.Get(uici, "AdvancedOptions") as NameValueCollection;
                s.Database = adv?["DATABASE"];

                if (full)
                {
                    var sb = new StringBuilder();
                    var pwd = Reflect.Get(uici, "Password") as string;
                    var mem = Reflect.Get(uici, "InMemoryPassword") as SecureString;
                    var other = Reflect.Get(uici, "OtherParams") as string;
                    sb.Append("pwdLen=").Append(pwd?.Length.ToString() ?? "<null>");
                    sb.Append("\tinMemPwdLen=").Append(mem != null ? mem.Length.ToString() : "<null>");
                    sb.Append("\tpersistPwd=").Append(Reflect.Get(uici, "PersistPassword"));
                    sb.Append("\trenewableToken=").Append(Reflect.Get(uici, "RenewableToken") != null ? "set" : "<null>");
                    sb.Append("\tdisplayName=").Append(Reflect.Get(uici, "DisplayName"));
                    sb.Append("\tserverType=").Append(Reflect.Get(uici, "ServerType"));
                    sb.Append("\tuiciId=").Append(Reflect.Get(uici, "Id"));
                    sb.Append("\tappName=").Append(Reflect.Get(uici, "ApplicationName"));
                    sb.Append("\totherParamsLen=").Append(other?.Length.ToString() ?? "<null>");
                    sb.Append("\tadv=").Append(DescribeAdvanced(adv));
                    s.Full = sb.ToString();
                }
                return s;
            }
            catch (Exception ex)
            {
                return new ConnSnapshot { State = "err", Error = ex.GetType().Name + ": " + ex.Message };
            }
        }

        /// <summary>All AdvancedOptions keys. Values of secret-looking keys are replaced by their length.</summary>
        public static string DescribeAdvanced(NameValueCollection adv)
        {
            if (adv == null) return "<null>";
            var sb = new StringBuilder("{");
            foreach (string key in adv.AllKeys)
            {
                if (sb.Length > 1) sb.Append("; ");
                string v = adv[key];
                sb.Append(key).Append('=');
                if (IsSecretKey(key)) sb.Append("<len ").Append(v?.Length.ToString() ?? "null").Append('>');
                else sb.Append(v ?? "<null>");
            }
            return sb.Append('}').ToString();
        }

        private static bool IsSecretKey(string key)
        {
            if (key == null) return false;
            string[] needles = { "PASSWORD", "PWD", "TOKEN", "SECRET", "CREDENTIAL", "KEY" };
            foreach (var n in needles)
                if (key.IndexOf(n, StringComparison.OrdinalIgnoreCase) >= 0) return true;
            return false;
        }
    }
}
