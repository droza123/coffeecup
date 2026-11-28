using System;
using System.Windows.Forms;
using Microsoft.Win32;

namespace CoffeeCup
{
    /// <summary>What happens to the screen while CoffeeCup keeps the PC awake.</summary>
    internal enum ScreenMode
    {
        /// <summary>The display stays on.</summary>
        KeepOn = 0,
        /// <summary>The display stays on but goes black after an idle delay (Modern Standby laptops
        /// enter standby whenever the display turns off, so this keeps them running).</summary>
        Darken = 1,
        /// <summary>Windows may turn the display off; on Modern Standby laptops that means standby.</summary>
        AllowOff = 2,
    }

    /// <summary>Per-user preferences, stored under HKCU\Software\CoffeeCup.</summary>
    internal sealed class Settings
    {
        private const string KeyPath = @"Software\CoffeeCup";
        private const string RunKeyPath = @"Software\Microsoft\Windows\CurrentVersion\Run";
        private const string RunValueName = "CoffeeCup";

        public ScreenMode Screen { get; set; } = ScreenMode.Darken;

        /// <summary>Idle minutes before the screen goes dark in <see cref="ScreenMode.Darken"/>.</summary>
        public int DarkenAfterMinutes { get; set; } = 5;
        public bool StartActive { get; set; }

        /// <summary>While awake, set "when I close the lid" to Do nothing.</summary>
        public bool StayAwakeLidClosed { get; set; } = true;

        /// <summary>Length of a session started by double-clicking; 0 means indefinitely.</summary>
        public int DefaultMinutes { get; set; }

        /// <summary>Whether the "here's where I live" balloon has been shown once.</summary>
        public bool WelcomeShown { get; set; }

        public static Settings Load()
        {
            var s = new Settings();
            try
            {
                using (var key = Registry.CurrentUser.OpenSubKey(KeyPath))
                {
                    if (key == null) return s;
                    if (key.GetValue(nameof(Screen)) is int mode && Enum.IsDefined(typeof(ScreenMode), mode))
                        s.Screen = (ScreenMode)mode;
                    else if (key.GetValue("KeepDisplayOn") is int keepOn) // settings from 1.0.3 and earlier
                        s.Screen = keepOn != 0 ? ScreenMode.KeepOn : ScreenMode.Darken;
                    s.DarkenAfterMinutes = Math.Max(1, ReadInt(key, nameof(DarkenAfterMinutes), 5));
                    s.StartActive = ReadInt(key, nameof(StartActive), 0) != 0;
                    s.StayAwakeLidClosed = ReadInt(key, nameof(StayAwakeLidClosed), 1) != 0;
                    s.DefaultMinutes = Math.Max(0, ReadInt(key, nameof(DefaultMinutes), 0));
                    s.WelcomeShown = ReadInt(key, nameof(WelcomeShown), 0) != 0;
                }
            }
            catch (Exception) { }
            return s;
        }

        public void Save()
        {
            try
            {
                using (var key = Registry.CurrentUser.CreateSubKey(KeyPath))
                {
                    key.SetValue(nameof(Screen), (int)Screen, RegistryValueKind.DWord);
                    key.SetValue(nameof(DarkenAfterMinutes), DarkenAfterMinutes, RegistryValueKind.DWord);
                    key.DeleteValue("KeepDisplayOn", false);
                    key.SetValue(nameof(StartActive), StartActive ? 1 : 0, RegistryValueKind.DWord);
                    key.SetValue(nameof(StayAwakeLidClosed), StayAwakeLidClosed ? 1 : 0, RegistryValueKind.DWord);
                    key.SetValue(nameof(DefaultMinutes), DefaultMinutes, RegistryValueKind.DWord);
                    key.SetValue(nameof(WelcomeShown), WelcomeShown ? 1 : 0, RegistryValueKind.DWord);
                }
            }
            catch (Exception) { }
        }

        public static bool StartWithWindows
        {
            get
            {
                try
                {
                    using (var key = Registry.CurrentUser.OpenSubKey(RunKeyPath))
                        return key?.GetValue(RunValueName) is string;
                }
                catch (Exception) { return false; }
            }
            set
            {
                using (var key = Registry.CurrentUser.CreateSubKey(RunKeyPath))
                {
                    if (value)
                        key.SetValue(RunValueName, "\"" + Application.ExecutablePath + "\"");
                    else
                        key.DeleteValue(RunValueName, false);
                }
            }
        }

        /// <summary>True when the taskbar uses the light theme (Windows 10 1903+ / 11).</summary>
        public static bool TaskbarIsLight
        {
            get
            {
                try
                {
                    using (var key = Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\Windows\CurrentVersion\Themes\Personalize"))
                        return ReadInt(key, "SystemUsesLightTheme", 0) != 0;
                }
                catch (Exception) { return false; }
            }
        }

        private static int ReadInt(RegistryKey key, string name, int fallback)
        {
            return key?.GetValue(name) is int i ? i : fallback;
        }
    }
}
