using System;
using System.Diagnostics;
using System.IO;
using System.Net.Sockets;
using System.Reflection;
using System.Security.Cryptography;
using System.Threading;
using System.Windows.Forms;
using Microsoft.Win32;

namespace SyncthingHeadless
{
    internal static class Program
    {
        private const string RunRegistryPath = @"Software\Microsoft\Windows\CurrentVersion\Run";
        private const string RunValueName = "SyncthingHeadless";
        private const string EmbeddedResourceName = "syncthing.exe";

        [STAThread]
        private static int Main(string[] args)
        {
            string exePath = Assembly.GetExecutingAssembly().Location;
            string runtimeDir = Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                "SyncthingHeadless"
            );
            string syncthingPath = Path.Combine(runtimeDir, "syncthing.exe");

            bool isUninstall = false;
            bool isStartup = false;
            bool noStartup = false;

            foreach (string arg in args)
            {
                string flag = arg.Trim().ToLowerInvariant();
                if (flag == "--uninstall" || flag == "-uninstall" || flag == "/uninstall")
                {
                    isUninstall = true;
                }
                else if (flag == "--startup" || flag == "-startup" || flag == "/startup")
                {
                    isStartup = true;
                }
                else if (flag == "--no-startup" || flag == "-no-startup" || flag == "/no-startup")
                {
                    noStartup = true;
                }
            }

            if (isUninstall)
            {
                RemoveFromStartup();
                return 0;
            }

            try
            {
                EnsureExtractedSyncthing(runtimeDir, syncthingPath);
            }
            catch (Exception ex)
            {
                if (!isStartup)
                {
                    MessageBox.Show(
                        "Error al preparar syncthing.exe:\n" + ex.Message,
                        "Syncthing Headless",
                        MessageBoxButtons.OK,
                        MessageBoxIcon.Error
                    );
                }
                return 1;
            }

            if (!isStartup && !noStartup)
            {
                EnsureStartupRegistered(exePath);
            }

            string firstRunMarker = Path.Combine(runtimeDir, "first_run.done");
            bool isFirstRun = !isStartup && !File.Exists(firstRunMarker);

            if (!IsSyncthingAlreadyRunning(syncthingPath))
            {
                var startInfo = new ProcessStartInfo
                {
                    FileName = syncthingPath,
                    Arguments = "--no-console --no-browser",
                    WorkingDirectory = runtimeDir,
                    UseShellExecute = false,
                    CreateNoWindow = true,
                    WindowStyle = ProcessWindowStyle.Hidden
                };

                try
                {
                    Process.Start(startInfo);
                }
                catch (Exception ex)
                {
                    if (!isStartup)
                    {
                        MessageBox.Show(
                            "Error al iniciar syncthing.exe:\n" + ex.Message,
                            "Syncthing Headless",
                            MessageBoxButtons.OK,
                            MessageBoxIcon.Error
                        );
                    }
                    return 1;
                }
            }

            if (isFirstRun)
            {
                MarkFirstRunDone(firstRunMarker);
                OpenWebUiWhenReady("127.0.0.1", 8384, "http://127.0.0.1:8384/");
            }

            return 0;
        }

        private static void EnsureExtractedSyncthing(string runtimeDir, string syncthingPath)
        {
            Directory.CreateDirectory(runtimeDir);

            Assembly asm = Assembly.GetExecutingAssembly();
            using (Stream resourceStream = asm.GetManifestResourceStream(EmbeddedResourceName))
            {
                if (resourceStream == null)
                {
                    throw new InvalidOperationException("No se encontró el recurso embebido 'syncthing.exe'.");
                }

                if (File.Exists(syncthingPath))
                {
                    var existingInfo = new FileInfo(syncthingPath);
                    if (existingInfo.Length == resourceStream.Length)
                    {
                        string embeddedHash = ComputeSha256(resourceStream);
                        string existingHash;
                        using (FileStream fs = File.OpenRead(syncthingPath))
                        {
                            existingHash = ComputeSha256(fs);
                        }

                        if (string.Equals(embeddedHash, existingHash, StringComparison.Ordinal))
                        {
                            return;
                        }
                    }

                    StopRunningSyncthing(syncthingPath);
                }

                if (resourceStream.CanSeek)
                {
                    resourceStream.Position = 0;
                }

                string tempPath = syncthingPath + ".tmp";
                using (var outFile = new FileStream(tempPath, FileMode.Create, FileAccess.Write, FileShare.None))
                {
                    resourceStream.CopyTo(outFile);
                }

                if (File.Exists(syncthingPath))
                {
                    File.Delete(syncthingPath);
                }
                File.Move(tempPath, syncthingPath);
            }
        }

        private static string ComputeSha256(Stream stream)
        {
            using (SHA256 sha = SHA256.Create())
            {
                byte[] hash = sha.ComputeHash(stream);
                return BitConverter.ToString(hash).Replace("-", string.Empty);
            }
        }

        private static void EnsureStartupRegistered(string exePath)
        {
            try
            {
                using (RegistryKey key = Registry.CurrentUser.OpenSubKey(RunRegistryPath, true)
                    ?? Registry.CurrentUser.CreateSubKey(RunRegistryPath))
                {
                    if (key == null)
                    {
                        return;
                    }

                    string desiredValue = "\"" + exePath + "\" --startup";
                    object currentValue = key.GetValue(RunValueName);
                    if (currentValue == null || !string.Equals(currentValue.ToString(), desiredValue, StringComparison.OrdinalIgnoreCase))
                    {
                        key.SetValue(RunValueName, desiredValue, RegistryValueKind.String);
                    }
                }
            }
            catch
            {
                // Ignore registry errors so Syncthing still launches cleanly.
            }
        }

        private static void RemoveFromStartup()
        {
            try
            {
                using (RegistryKey key = Registry.CurrentUser.OpenSubKey(RunRegistryPath, true))
                {
                    if (key != null && key.GetValue(RunValueName) != null)
                    {
                        key.DeleteValue(RunValueName, false);
                    }
                }
            }
            catch
            {
                // Ignore registry errors.
            }
        }

        private static bool IsSyncthingAlreadyRunning(string syncthingPath)
        {
            string fullTarget = Path.GetFullPath(syncthingPath);
            foreach (Process proc in Process.GetProcessesByName("syncthing"))
            {
                try
                {
                    if (proc.MainModule != null &&
                        string.Equals(Path.GetFullPath(proc.MainModule.FileName), fullTarget, StringComparison.OrdinalIgnoreCase))
                    {
                        return true;
                    }
                }
                catch
                {
                    // Process may belong to another user or have exited.
                }
                finally
                {
                    proc.Dispose();
                }
            }
            return false;
        }

        private static void MarkFirstRunDone(string markerPath)
        {
            try
            {
                File.WriteAllText(markerPath, DateTime.UtcNow.ToString("o"));
            }
            catch
            {
                // Ignore marker write errors.
            }
        }

        private static void OpenWebUiWhenReady(string host, int port, string url)
        {
            var deadline = DateTime.UtcNow.AddSeconds(15);
            while (DateTime.UtcNow < deadline)
            {
                try
                {
                    using (var client = new TcpClient())
                    {
                        IAsyncResult ar = client.BeginConnect(host, port, null, null);
                        if (ar.AsyncWaitHandle.WaitOne(250) && client.Connected)
                        {
                            client.EndConnect(ar);
                            break;
                        }
                    }
                }
                catch
                {
                    // Port not ready yet.
                }

                Thread.Sleep(250);
            }

            try
            {
                Process.Start(new ProcessStartInfo
                {
                    FileName = url,
                    UseShellExecute = true
                });
            }
            catch
            {
                // Ignore browser launch errors.
            }
        }

        private static void StopRunningSyncthing(string syncthingPath)
        {
            string fullTarget = Path.GetFullPath(syncthingPath);
            foreach (Process proc in Process.GetProcessesByName("syncthing"))
            {
                try
                {
                    if (proc.MainModule != null &&
                        string.Equals(Path.GetFullPath(proc.MainModule.FileName), fullTarget, StringComparison.OrdinalIgnoreCase))
                    {
                        proc.Kill();
                        proc.WaitForExit(5000);
                    }
                }
                catch
                {
                    // Ignore errors if process already exited.
                }
                finally
                {
                    proc.Dispose();
                }
            }
        }
    }
}
