using System;
using System.Collections.Generic;
using System.Drawing;
using System.Management;
using System.Runtime.InteropServices;
using System.Windows.Forms;
using Microsoft.Win32;

namespace CoffeeCup
{
    /// <summary>
    /// Covers every monitor with black and turns the laptop panel's brightness down, while the
    /// display stays technically on. On Modern Standby laptops a display that turns off sends the
    /// PC into standby, so this is how CoffeeCup keeps them running "screen off" overnight.
    /// </summary>
    internal sealed class DarkScreen : IDisposable
    {
        private const string KeyPath = @"Software\CoffeeCup";
        private const string SavedBrightnessValue = "SavedBrightness";

        private readonly List<Form> _forms = new List<Form>();
        private bool _cursorHidden;
        private IntPtr _previousForeground;

        [DllImport("user32.dll")]
        private static extern IntPtr GetForegroundWindow();

        [DllImport("user32.dll")]
        private static extern bool SetForegroundWindow(IntPtr hWnd);

        public bool IsShown => _forms.Count > 0;

        public void Show()
        {
            if (IsShown) return;
            _previousForeground = GetForegroundWindow();

            // Remember the brightness first, so it can be put back even after a crash.
            byte? brightness = GetBrightness();
            if (brightness.HasValue)
            {
                SaveBrightness(brightness.Value);
                SetBrightness(0);
            }

            foreach (var screen in System.Windows.Forms.Screen.AllScreens)
            {
                var form = new BlackForm(screen.Bounds);
                form.Show();
                _forms.Add(form);
            }
            if (_forms.Count > 0) _forms[0].Activate();

            if (!_cursorHidden)
            {
                Cursor.Hide();
                _cursorHidden = true;
            }
        }

        public void Hide()
        {
            if (_cursorHidden)
            {
                Cursor.Show();
                _cursorHidden = false;
            }
            foreach (var form in _forms)
            {
                form.Close();
                form.Dispose();
            }
            bool wasShown = _forms.Count > 0;
            _forms.Clear();
            RestoreBrightness();
            if (wasShown && _previousForeground != IntPtr.Zero)
                SetForegroundWindow(_previousForeground); // hand focus back to what the user was doing
            _previousForeground = IntPtr.Zero;
        }

        /// <summary>Puts back a brightness saved by a darkening that never ended (e.g. a crash).</summary>
        public static void RestoreBrightness()
        {
            try
            {
                using (var key = Registry.CurrentUser.OpenSubKey(KeyPath, true))
                {
                    if (key?.GetValue(SavedBrightnessValue) is int saved)
                    {
                        SetBrightness((byte)Math.Max(0, Math.Min(100, saved)));
                        key.DeleteValue(SavedBrightnessValue, false);
                    }
                }
            }
            catch (Exception) { }
        }

        private static void SaveBrightness(byte value)
        {
            try
            {
                using (var key = Registry.CurrentUser.CreateSubKey(KeyPath))
                {
                    // Keep the original if one is already saved (it's the user's real brightness).
                    if (key.GetValue(SavedBrightnessValue) == null)
                        key.SetValue(SavedBrightnessValue, (int)value, RegistryValueKind.DWord);
                }
            }
            catch (Exception) { }
        }

        // Laptop panel brightness through WMI. External monitors don't support this; they just show black.
        private static byte? GetBrightness()
        {
            try
            {
                using (var searcher = new ManagementObjectSearcher(@"root\WMI", "SELECT CurrentBrightness FROM WmiMonitorBrightness"))
                using (var results = searcher.Get())
                {
                    foreach (ManagementObject o in results)
                        using (o) return (byte)o["CurrentBrightness"];
                }
            }
            catch (Exception) { }
            return null;
        }

        private static void SetBrightness(byte level)
        {
            try
            {
                using (var searcher = new ManagementObjectSearcher(@"root\WMI", "SELECT * FROM WmiMonitorBrightnessMethods"))
                using (var results = searcher.Get())
                {
                    foreach (ManagementObject o in results)
                        using (o) o.InvokeMethod("WmiSetBrightness", new object[] { (uint)1, level });
                }
            }
            catch (Exception) { }
        }

        public void Dispose() => Hide();

        /// <summary>A borderless, topmost black window filling one monitor.</summary>
        private sealed class BlackForm : Form
        {
            private const int WsExToolWindow = 0x00000080; // keeps it out of Alt+Tab
            private readonly Rectangle _bounds;

            public BlackForm(Rectangle bounds)
            {
                _bounds = bounds;
                FormBorderStyle = FormBorderStyle.None;
                StartPosition = FormStartPosition.Manual;
                Bounds = bounds;
                BackColor = Color.Black;
                ShowInTaskbar = false;
                TopMost = true;
                Text = "CoffeeCup";
            }

            protected override CreateParams CreateParams
            {
                get
                {
                    var cp = base.CreateParams;
                    cp.ExStyle |= WsExToolWindow;
                    return cp;
                }
            }

            protected override void OnLoad(EventArgs e)
            {
                base.OnLoad(e);
                // Maximising on its own monitor covers it exactly, whatever that monitor's DPI.
                Location = _bounds.Location;
                WindowState = FormWindowState.Maximized;
            }
        }
    }
}
