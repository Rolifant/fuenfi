using System;
using System.IO;
using System.Text;
using System.Threading;
using System.Windows.Forms;

namespace Fuenfi
{
    static class Program
    {
        static Mutex mutex;

        [STAThread]
        static int Main(string[] args)
        {
            try
            {
                Paths.Init();
            }
            catch (Exception ex)
            {
                WriteCrash(ex);
                return 1;
            }
            AppDomain.CurrentDomain.UnhandledException += delegate(object s, UnhandledExceptionEventArgs e)
            {
                WriteCrash(e.ExceptionObject as Exception);
            };
            try
            {
                if (Native.IsWindows)
                {
                    try { Native.SetProcessDPIAware(); } catch { }
                }
                Application.EnableVisualStyles();
                Application.SetCompatibleTextRenderingDefault(false);
                Ui.InitScale();

                if (args.Length > 0 && args[0] == "--shot") return Shots.Run(args);
                if (args.Length > 0 && args[0] == "--diagnose") return Shots.Diagnose();

                bool created;
                mutex = new Mutex(true, "Local\\Fuenfi-5-Minuten", out created);
                if (!created)
                {
                    // Läuft schon: die laufende Fünfi bitten, sich zu beenden (etwa nach einem Update), dann übernehmen
                    try
                    {
                        using (EventWaitHandle quit = new EventWaitHandle(false, EventResetMode.AutoReset, TrayApp.QuitEventName))
                            quit.Set();
                        created = mutex.WaitOne(10000);
                    }
                    catch (AbandonedMutexException)
                    {
                        created = true;
                    }
                    catch
                    {
                    }
                }
                if (!created)
                {
                    MessageBox.Show("Fünfi läuft schon – das kleine Gesicht unten rechts im Infobereich.\n\nTipp: Strg+Alt+5 holt Fünfi hervor.",
                        "Fünfi", MessageBoxButtons.OK, MessageBoxIcon.Information);
                    return 0;
                }
                Application.SetUnhandledExceptionMode(UnhandledExceptionMode.CatchException);
                Application.ThreadException += delegate(object s, ThreadExceptionEventArgs e)
                {
                    Log.Error("Unerwarteter Fehler", e.Exception);
                };
                bool autostart = Array.IndexOf(args, "--autostart") >= 0;
                // Reste eines Updates aufräumen (alte exe, die während des Laufs umbenannt wurde)
                try
                {
                    string old = Path.Combine(Paths.AppDir, "Fuenfi-alt.exe");
                    if (File.Exists(old)) File.Delete(old);
                }
                catch
                {
                }
                Application.Run(new TrayApp(autostart));
                try { mutex.ReleaseMutex(); } catch { }
                GC.KeepAlive(mutex);
                return 0;
            }
            catch (Exception ex)
            {
                WriteCrash(ex);
                try
                {
                    MessageBox.Show("Fünfi konnte nicht starten:\n" + ex.Message + "\n\nDetails stehen in absturz.txt neben der exe.",
                        "Fünfi", MessageBoxButtons.OK, MessageBoxIcon.Error);
                }
                catch
                {
                }
                return 1;
            }
        }

        public static void WriteCrash(Exception ex)
        {
            try
            {
                string dir = AppDomain.CurrentDomain.BaseDirectory;
                string text = DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss") + "\r\n" + (ex == null ? "(unbekannt)" : ex.ToString()) + "\r\n\r\n";
                File.AppendAllText(Path.Combine(dir, "absturz.txt"), text, Encoding.UTF8);
            }
            catch
            {
            }
            Log.Error("Absturz", ex);
        }
    }
}
