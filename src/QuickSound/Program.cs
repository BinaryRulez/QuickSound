using System;
using System.Net;
using System.Threading;
using System.Windows.Forms;
using QuickSound.Setup;
using QuickSound.Audio;
using QuickSound.Tray;

namespace QuickSound
{
    internal static class Program
    {
        /// <summary>
        /// One exe does everything:
        /// <list type="bullet">
        /// <item>run from anywhere else than its install folder (download, update) → install itself and start;</item>
        /// <item><c>--uninstall</c> → uninstall;</item>
        /// <item>otherwise → run the tray app.</item>
        /// </list>
        /// </summary>
        [STAThread]
        static int Main(string[] args)
        {
            CommandLine command = CommandLine.Parse(args);

            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);
            ServicePointManager.SecurityProtocol |= SecurityProtocolType.Tls12;

            Settings settings = Settings.Load();
            Texts.Use(settings.Language);

            if (command.BoostOn || command.BoostOff)
                return ChangeBoost(command);

            if (command.Uninstall)
                return Installer.Uninstall(command.Silent);

            if (command.Install || !Installer.IsRunningInstalledCopy)
                return Installer.Install(command.Silent, launch: !command.NoLaunch);

            return RunTray(settings, command.Autostart);
        }

        static int ChangeBoost(CommandLine command)
        {
            try
            {
                if (command.BoostOn) BoostModule.Install();
                else BoostModule.Uninstall();
                return ExitCodes.Success;
            }
            catch (Exception ex)
            {
                if (!command.Silent) MessageBox.Show(Texts.T("Le boost du son n'a pas pu être changé.", "The sound boost could not be changed.") + "\n\n" + ex.Message, AppInfo.Name, MessageBoxButtons.OK, MessageBoxIcon.Warning);
                else Console.Error.WriteLine(ex);
                return ExitCodes.Error;
            }
        }

        static int RunTray(Settings settings, bool startedAtLogon)
        {
            using (var mutex = new Mutex(false, AppInfo.MutexName))
            {
                if (!SingleInstance.TryAcquire(mutex, 0))
                {
                    if (!startedAtLogon) SingleInstance.Signal(AppInfo.ShowEventName); // already running: it opens its window
                    return ExitCodes.Success;
                }

                try
                {
                    using (EventWaitHandle exitEvent = SingleInstance.CreateEvent(AppInfo.ExitEventName))
                    using (EventWaitHandle showEvent = SingleInstance.CreateEvent(AppInfo.ShowEventName))
                    using (var context = new TrayApplication(settings, new WindowsSound(), exitEvent, showEvent))
                    {
                        context.Start(openWindow: !startedAtLogon);
                        Application.Run(context);
                        return ExitCodes.Success;
                    }
                }
                finally
                {
                    mutex.ReleaseMutex();
                }
            }
        }
    }
}
