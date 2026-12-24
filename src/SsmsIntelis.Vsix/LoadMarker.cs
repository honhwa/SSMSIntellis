using System;
using System.Diagnostics;
using System.IO;
using System.Reflection;
using System.Text;

namespace SsmsIntelis.Vsix
{
    internal static class LoadMarker
    {
        public static void Write(string component, Assembly asm)
        {
            try
            {
                var logDir = Path.Combine(
                    Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                    "SsmsIntelis",
                    "logs");

                Directory.CreateDirectory(logDir);

                var logFile = Path.Combine(logDir, "load.log");

                var process = Process.GetCurrentProcess();
                var processPath = process.MainModule.FileName;
                var fileVersion = FileVersionInfo.GetVersionInfo(processPath).FileVersion;
                var processorArch = Environment.GetEnvironmentVariable("PROCESSOR_ARCHITECTURE");
                var assemblyVersion = asm.GetName().Version.ToString();

                var line = string.Join("\t",
                    DateTime.UtcNow.ToString("o"),
                    component,
                    "loaded",
                    processPath,
                    fileVersion,
                    processorArch,
                    assemblyVersion);

                var encoding = new UTF8Encoding(encoderShouldEmitUTF8Identifier: false);
                Infrastructure.Log.RollIfLarge(logFile);
                File.AppendAllText(logFile, line + "\r\n", encoding);
            }
            catch (Exception)
            {
                // Never throw
            }
        }
    }
}
