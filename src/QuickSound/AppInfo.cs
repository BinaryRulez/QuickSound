using System;
using System.Reflection;

namespace QuickSound
{
    /// <summary>Constants that identify the application.</summary>
    internal static class AppInfo
    {
        public const string Name = "QuickSound";
        public const string Publisher = "BinaryRulez";
        public const string ExeName = "QuickSound.exe";

        public const string RepositoryOwner = "BinaryRulez";
        public const string RepositoryName = "QuickSound";
        public const string RepositoryUrl = "https://github.com/" + RepositoryOwner + "/" + RepositoryName;

        /// <summary>Held by the running tray app.</summary>
        public const string MutexName = @"Local\QuickSound_SingleInstance";

        /// <summary>Set by an installer/uninstaller to ask the running tray app to close.</summary>
        public const string ExitEventName = @"Local\QuickSound_Exit";

        /// <summary>Set by a second launch to ask the running tray app to show itself.</summary>
        public const string ShowEventName = @"Local\QuickSound_Show";

        /// <summary>Version of this build, normalized to three parts (major.minor.patch).</summary>
        public static Version Version
        {
            get
            {
                Version v = Assembly.GetExecutingAssembly().GetName().Version;
                return new Version(v.Major, v.Minor, Math.Max(0, v.Build));
            }
        }

        public static string VersionText => Version.ToString(3);
    }
}
