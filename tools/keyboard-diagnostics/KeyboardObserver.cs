// Standalone, read-only Windows Raw Input observer for K/D duplication.
// No keyboard hooks, suppression, injection, admin privileges or kernel IOCTLs.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;
using System.Windows.Forms;
using System.Drawing;

namespace KanataKeyboardDiagnostics
{
    internal static class Program
    {
        [STAThread]
        private static void Main()
        {
            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);
            Application.Run(new ObserverForm());
        }
    }

    internal sealed class Observation
    {
        internal DateTime Utc;
        internal TimeSpan Elapsed;
        internal string Stage;
        internal string Device;
        internal string Key;
        internal string Action;
        internal string Note;

        internal string ToTsv()
        {
            return Utc.ToString("o") + "\t" + Elapsed.TotalMilliseconds.ToString("F3",
                System.Globalization.CultureInfo.InvariantCulture) + "\t" + Stage + "\t" +
                Device + "\t" + Key + "\t" + Action + "\t" + Note;
        }
    }

    internal sealed class ObserverForm : Form
    {
        private const int WM_INPUT = 0x00FF;
        private const uint RID_INPUT = 0x10000003;
        private const uint RIDEV_INPUTSINK = 0x00000100;
        private const uint RIM_TYPEKEYBOARD = 1;
        private const ushort RI_KEY_BREAK = 1;
        private const int MAX_EVENTS = 5000;

        [StructLayout(LayoutKind.Sequential)]
        private struct RawInputDevice
        {
            internal ushort UsagePage;
            internal ushort Usage;
            internal uint Flags;
            internal IntPtr Target;
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct RawInputHeader
        {
            internal uint Type;
            internal uint Size;
            internal IntPtr Device;
            internal IntPtr WParam;
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct RawKeyboard
        {
            internal ushort MakeCode;
            internal ushort Flags;
            internal ushort Reserved;
            internal ushort VKey;
            internal uint Message;
            internal uint ExtraInformation;
        }

        [DllImport("user32.dll", SetLastError = true)]
        [return: MarshalAs(UnmanagedType.Bool)]
        private static extern bool RegisterRawInputDevices(
            [In] RawInputDevice[] devices, uint count, uint size);

        [DllImport("user32.dll", SetLastError = true)]
        private static extern uint GetRawInputData(
            IntPtr rawInput, uint command, IntPtr data, ref uint size, uint headerSize);

        private readonly Stopwatch clock = Stopwatch.StartNew();
        private readonly Queue<Observation> history = new Queue<Observation>();
        private readonly Dictionary<IntPtr, string> deviceLabels = new Dictionary<IntPtr, string>();
        private readonly HashSet<string> heldKeys = new HashSet<string>();
        private readonly Dictionary<string, TimeSpan> lastUp = new Dictionary<string, TimeSpan>();
        private readonly System.Windows.Forms.Timer captureTimer = new System.Windows.Forms.Timer();
        private readonly Button markButton = new Button();
        private readonly TextBox testArea = new TextBox();
        private readonly ListBox recentEvents = new ListBox();
        private readonly Label status = new Label();

        private List<Observation> activeCapture;
        private TimeSpan captureEnd;
        private bool registrationSucceeded;

        internal ObserverForm()
        {
            Text = "Kanata K/D observer (read-only)";
            Width = 850;
            Height = 620;
            StartPosition = FormStartPosition.CenterScreen;
            MinimumSize = new Size(620, 420);

            var panel = new TableLayoutPanel();
            panel.Dock = DockStyle.Fill;
            panel.RowCount = 4;
            panel.ColumnCount = 1;
            panel.RowStyles.Add(new RowStyle(SizeType.Absolute, 72));
            panel.RowStyles.Add(new RowStyle(SizeType.Percent, 55));
            panel.RowStyles.Add(new RowStyle(SizeType.Absolute, 46));
            panel.RowStyles.Add(new RowStyle(SizeType.Percent, 45));

            status.Dock = DockStyle.Fill;
            status.Padding = new Padding(12);
            status.Text = "Starting Raw Input... Type a test phrase here or in another app. " +
                "Only K/D events are observed. Click Mark incident after seeing a duplicate.";
            panel.Controls.Add(status, 0, 0);

            testArea.Multiline = true;
            testArea.ScrollBars = ScrollBars.Vertical;
            testArea.Dock = DockStyle.Fill;
            testArea.Font = new Font(FontFamily.GenericMonospace, 13);
            testArea.KeyPress += delegate(object sender, KeyPressEventArgs args)
            {
                char c = char.ToUpperInvariant(args.KeyChar);
                if (c == 'K' || c == 'D')
                    Record("TEXT", "this-window", c.ToString(), "CHAR", "not a raw event");
            };
            panel.Controls.Add(testArea, 0, 1);

            markButton.Text = "Mark incident (save -30s / +10s)";
            markButton.Dock = DockStyle.Fill;
            markButton.Enabled = false;
            markButton.Click += delegate { BeginCapture(); };
            panel.Controls.Add(markButton, 0, 2);

            recentEvents.Dock = DockStyle.Fill;
            recentEvents.HorizontalScrollbar = true;
            recentEvents.Font = new Font(FontFamily.GenericMonospace, 9);
            panel.Controls.Add(recentEvents, 0, 3);

            Controls.Add(panel);
            captureTimer.Interval = 10000;
            captureTimer.Tick += delegate { SaveCapture(false); };
        }

        protected override void OnHandleCreated(EventArgs e)
        {
            base.OnHandleCreated(e);
            var device = new RawInputDevice {
                UsagePage = 0x01, Usage = 0x06,
                Flags = RIDEV_INPUTSINK, Target = Handle
            };
            registrationSucceeded = RegisterRawInputDevices(
                new [] { device }, 1, (uint)Marshal.SizeOf(typeof(RawInputDevice)));
            if (!registrationSucceeded)
            {
                status.Text = "Raw Input registration failed (Windows error " +
                    Marshal.GetLastWin32Error() + "). No capture is running.";
            }
            else
            {
                status.Text = "Read-only Raw Input active for K/D. Use test area or another app; " +
                    "after an incident click the button. No typed text is stored in logs.";
                markButton.Enabled = true;
            }
        }

        protected override void WndProc(ref Message m)
        {
            if (m.Msg == WM_INPUT && registrationSucceeded)
                ProcessRawInput(m.LParam);
            base.WndProc(ref m);
        }

        private void ProcessRawInput(IntPtr handle)
        {
            uint size = 0;
            uint headerSize = (uint)Marshal.SizeOf(typeof(RawInputHeader));
            if (GetRawInputData(handle, RID_INPUT, IntPtr.Zero, ref size, headerSize) != 0)
                return;
            if (size < headerSize + (uint)Marshal.SizeOf(typeof(RawKeyboard)) || size > 65536)
                return;

            IntPtr buffer = Marshal.AllocHGlobal((int)size);
            try
            {
                uint copied = GetRawInputData(handle, RID_INPUT, buffer, ref size, headerSize);
                if (copied == unchecked((uint)-1) ||
                    copied < headerSize + (uint)Marshal.SizeOf(typeof(RawKeyboard)))
                    return;
                RawInputHeader header = (RawInputHeader)Marshal.PtrToStructure(
                    buffer, typeof(RawInputHeader));
                if (header.Type != RIM_TYPEKEYBOARD)
                    return;
                IntPtr keyboardOffset = IntPtr.Add(buffer, (int)headerSize);
                RawKeyboard keyboard = (RawKeyboard)Marshal.PtrToStructure(
                    keyboardOffset, typeof(RawKeyboard));

                string key = null;
                if (keyboard.VKey == 0x4B || keyboard.MakeCode == 0x25) key = "K";
                if (keyboard.VKey == 0x44 || keyboard.MakeCode == 0x20) key = "D";
                if (key == null) return;

                string deviceLabel;
                if (!deviceLabels.TryGetValue(header.Device, out deviceLabel))
                {
                    deviceLabel = "device-" + (deviceLabels.Count + 1);
                    deviceLabels.Add(header.Device, deviceLabel);
                }

                bool up = (keyboard.Flags & RI_KEY_BREAK) != 0;
                string state = deviceLabel + ":" + key;
                string note = "";
                TimeSpan now = clock.Elapsed;
                if (up)
                {
                    if (!heldKeys.Remove(state)) note = "UNMATCHED_UP";
                    lastUp[state] = now;
                }
                else
                {
                    if (!heldKeys.Add(state)) note = "REPEAT_OR_DUP_DOWN";
                    TimeSpan prev;
                    if (lastUp.TryGetValue(state, out prev) &&
                        now - prev < TimeSpan.FromMilliseconds(15))
                        note = note.Length == 0 ? "FAST_REPRESS" : note + ",FAST_REPRESS";
                }
                Record("RAW", deviceLabel, key, up ? "UP" : "DOWN",
                    "scan=0x" + keyboard.MakeCode.ToString("X2") +
                    " flags=0x" + keyboard.Flags.ToString("X") +
                    (note.Length == 0 ? "" : " " + note));
            }
            finally
            {
                Marshal.FreeHGlobal(buffer);
            }
        }

        private void Record(string stage, string device, string key, string action, string note)
        {
            var observation = new Observation {
                Utc = DateTime.UtcNow,
                Elapsed = clock.Elapsed,
                Stage = stage,
                Device = device,
                Key = key,
                Action = action,
                Note = note
            };

            history.Enqueue(observation);
            while (history.Count > MAX_EVENTS ||
                   (history.Count > 0 &&
                    observation.Elapsed - history.Peek().Elapsed > TimeSpan.FromSeconds(30)))
                history.Dequeue();

            if (activeCapture != null && observation.Elapsed <= captureEnd)
                activeCapture.Add(observation);

            recentEvents.Items.Add(observation.ToTsv());
            while (recentEvents.Items.Count > 150)
                recentEvents.Items.RemoveAt(0);
            recentEvents.TopIndex = recentEvents.Items.Count - 1;
        }

        private void BeginCapture()
        {
            if (activeCapture != null || !registrationSucceeded) return;
            TimeSpan now = clock.Elapsed;
            activeCapture = history.Where(e => now - e.Elapsed <= TimeSpan.FromSeconds(30)).ToList();
            captureEnd = now + TimeSpan.FromSeconds(10);
            activeCapture.Add(new Observation {
                Utc = DateTime.UtcNow, Elapsed = now, Stage = "MARK",
                Device = "-", Key = "-", Action = "USER_CLICK", Note = "incident"
            });
            markButton.Enabled = false;
            status.Text = "Incident marked. Capturing 10 seconds after the click...";
            captureTimer.Start();
        }

        private void SaveCapture(bool partial)
        {
            if (activeCapture == null) return;
            captureTimer.Stop();
            try
            {
                string appData = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
                if (String.IsNullOrEmpty(appData)) appData = Path.GetTempPath();
                string directory = Path.Combine(appData, "Kanata", "diagnostics", "observer");
                Directory.CreateDirectory(directory);
                string file = Path.Combine(directory,
                    "observer-" + DateTime.UtcNow.ToString("yyyyMMdd-HHmmss-fff") + ".tsv");
                var lines = new List<string>();
                lines.Add("# K/D only; device aliases are per-run; Raw Input does not prove event origin");
                lines.Add("# Partial incident: " + partial);
                lines.Add("utc\tmonotonic_ms\tstage\tdevice\tkey\taction\tnote");
                lines.AddRange(activeCapture.Select(o => o.ToTsv()));
                File.WriteAllLines(file, lines.ToArray(), Encoding.UTF8);
                status.Text = "Saved local incident: " + file;
            }
            catch (Exception ex)
            {
                status.Text = "Could not write incident log: " + ex.Message;
                MessageBox.Show(this, ex.Message, "Observer log error",
                    MessageBoxButtons.OK, MessageBoxIcon.Warning);
            }
            finally
            {
                activeCapture = null;
                markButton.Enabled = registrationSucceeded;
            }
        }

        protected override void OnFormClosing(FormClosingEventArgs e)
        {
            if (activeCapture != null) SaveCapture(true);
            base.OnFormClosing(e);
        }
    }
}
