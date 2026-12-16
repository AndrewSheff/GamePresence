using System;
using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using System.Security;
using System.Threading;
using System.Threading.Tasks;

namespace GamePresence
{
    internal sealed partial class MainWindow
    {
        private bool? savedFlag;
        private string activationNote;
        private Task activation;
        private CancellationTokenSource activationCancel;
        private bool waitingForSteam;
        private int checkVersion;

        private bool DotaRunning { get { return report != null && report.DotaRunning; } }
        private bool DotaActive { get { return DotaRunning ? report.DotaFlag == true : savedFlag == true; } }

        protected override void OnActivated(EventArgs e)
        {
            base.OnActivated(e);
            RefreshDotaOptions();
        }

        // While the monitor is off, only read the saved preference when the
        // window gets focus. Process detection belongs to the enabled monitor.
        private async void RefreshDotaOptions()
        {
            if (activation != null || closing || Demo || (Source != null && Source != "dota2")) return;
            int version = ++checkVersion;
            var configured = await Task.Run(() =>
            {
                try
                {
                    string path = DotaOptions.ProfilePath();
                    return path == null ? (bool?)null : DotaOptions.Configured(path);
                }
                catch (IOException) { }
                catch (InvalidDataException) { }
                catch (UnauthorizedAccessException) { }
                catch (SecurityException) { }
                catch (ArgumentException) { }
                return null;
            });
            if (version != checkVersion || IsDisposed || closing) return;
            savedFlag = configured;
            activationNote = null;
            UpdateView();
        }

        private async void ActivateDota(object sender, EventArgs e)
        {
            if (activation != null)
            {
                if (waitingForSteam) activationCancel.Cancel();
                return;
            }
            ++checkVersion;
            activationNote = null;
            activationCancel = new CancellationTokenSource();
            activation = ApplyDotaOptions(activationCancel.Token);
            UpdateView();
            try { await activation; }
            finally
            {
                activation = null;
                waitingForSteam = false;
                activationCancel.Dispose();
                activationCancel = null;
                if (!closing && !IsDisposed) UpdateView();
            }
        }

        private async Task ApplyDotaOptions(CancellationToken cancel)
        {
            try
            {
                string manual = defaultsOnly ? null : settings.DotaFolder;
                string path = await Task.Run(() => DotaOptions.ProfilePath(), cancel);
                if (path == null) { activationNote = Strings.Get("SteamSignIn"); return; }
                if (await Task.Run(() => findRoot("dota2", manual), cancel) == null)
                {
                    activationNote = Strings.Get("ChooseDota");
                    return;
                }
                if (await Task.Run(() => DotaOptions.Configured(path), cancel))
                {
                    savedFlag = true;
                    return;
                }
                cancel.ThrowIfCancellationRequested();
                using (var steam = SteamProcess())
                {
                    if (steam != null)
                    {
                        waitingForSteam = true;
                        UpdateView();
                        await WaitForExit(steam, cancel);
                        waitingForSteam = false;
                        UpdateView();
                    }
                }
                cancel.ThrowIfCancellationRequested();
                await Task.Run(() => DotaOptions.Save(path, () =>
                {
                    cancel.ThrowIfCancellationRequested();
                    using (var running = SteamProcess()) return running != null;
                }), cancel);
                savedFlag = true;
                activationNote = Strings.Get("FlagSaved");
            }
            catch (OperationCanceledException) { activationNote = Strings.Get("Cancelled"); }
            catch (UnauthorizedAccessException) { activationNote = Strings.Get("SteamDenied"); }
            catch (SecurityException) { activationNote = Strings.Get("SteamDenied"); }
            catch (Win32Exception) { activationNote = Strings.Get("SteamExitRetry"); }
            catch (InvalidOperationException) { activationNote = Strings.Get("CheckSteamClosed"); }
            catch (InvalidDataException) { activationNote = Strings.Get("SteamReadFailed"); }
            catch (IOException) { activationNote = Strings.Get("SteamCloseRetry"); }
            catch (ArgumentException) { activationNote = Strings.Get("CheckSteam"); }
        }

        private static Process SteamProcess()
        {
            var clients = Process.GetProcessesByName("steam");
            if (clients.Length == 0) return null;
            for (int i = 1; i < clients.Length; ++i) clients[i].Dispose();
            return clients[0];
        }

        private static async Task WaitForExit(Process steam, CancellationToken cancel)
        {
            var exit = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
            steam.Exited += delegate { exit.TrySetResult(true); };
            try { steam.EnableRaisingEvents = true; }
            catch (InvalidOperationException) { if (!steam.HasExited) throw; return; }
            if (steam.HasExited) return;
            using (cancel.Register(() => exit.TrySetCanceled()))
                await exit.Task;
        }
    }
}
