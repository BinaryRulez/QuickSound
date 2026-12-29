using System;
using Microsoft.Win32;

namespace QuickSound
{
    /// <summary>Kept in the registry, for this Windows user.</summary>
    internal sealed class Settings
    {
        public const string KeyPath = @"Software\QuickSound";

        public string Language = "auto";
        public bool AutoUpdate = true;
        public bool HideDisconnected;
        /// <summary>Sound boost in percent; 100 = none.</summary>
        public int Boost = 100;

        public static Settings Load()
        {
            var settings = new Settings();
            try
            {
                using (var key = Registry.CurrentUser.OpenSubKey(KeyPath))
                {
                    if (key == null) return settings;
                    settings.Language = key.GetValue("Language") as string ?? settings.Language;
                    settings.AutoUpdate = !(key.GetValue("AutoUpdate") is int update) || update != 0;
                    settings.HideDisconnected = key.GetValue("HideDisconnected") is int hide && hide != 0;
                    if (key.GetValue("Boost") is int boost) settings.Boost = Math.Max(100, Math.Min(Audio.SoundBoost.Most, boost));
                }
            }
            catch (Exception) { } // unreadable settings: keep the defaults
            return settings;
        }

        public void Save()
        {
            try
            {
                using (var key = Registry.CurrentUser.CreateSubKey(KeyPath))
                {
                    key.SetValue("Language", Language);
                    key.SetValue("AutoUpdate", AutoUpdate ? 1 : 0);
                    key.SetValue("HideDisconnected", HideDisconnected ? 1 : 0);
                    key.SetValue("Boost", Boost);
                }
            }
            catch (Exception) { } // not being able to save must never crash the app
        }

        public static void DeleteAll()
        {
            try { Registry.CurrentUser.DeleteSubKeyTree(KeyPath, false); }
            catch (Exception) { }
        }
    }
}
