// OtoWake: copies what plays on one or more output devices to other output devices.
// The source devices are only tapped (WASAPI loopback), never rerouted.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Globalization;
using System.IO;
using System.Runtime.InteropServices;
using System.Threading;
using System.Windows.Forms;
using Microsoft.Win32;

namespace OtoWake
{
    // Japanese on a Japanese Windows, English everywhere else.
    static class L
    {
        static readonly bool Japanese = CultureInfo.CurrentUICulture.TwoLetterISOLanguageName == "ja";
        public static string T(string ja, string en) { return Japanese ? ja : en; }
    }

    [ComImport, Guid("BCDE0395-E52F-467C-8E3D-C4579291692E")]
    class MMDeviceEnumeratorClass { }

    [ComImport, Guid("A95664D2-9614-4F35-A746-DE8DB63617E6"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IMMDeviceEnumerator
    {
        void EnumAudioEndpoints(int dataFlow, int stateMask, out IMMDeviceCollection devices);
        void GetDefaultAudioEndpoint(int dataFlow, int role, out IMMDevice device);
    }

    [ComImport, Guid("0BD7A1BE-7A1A-44DB-8397-CC5392387B5E"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IMMDeviceCollection
    {
        void GetCount(out int count);
        void Item(int index, out IMMDevice device);
    }

    [ComImport, Guid("D666063F-1587-4E43-81F1-B948E807363F"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IMMDevice
    {
        void Activate(ref Guid iid, int clsCtx, IntPtr activationParams, [MarshalAs(UnmanagedType.IUnknown)] out object instance);
        void OpenPropertyStore(int access, out IPropertyStore store);
        void GetId([MarshalAs(UnmanagedType.LPWStr)] out string id);
    }

    [StructLayout(LayoutKind.Sequential)]
    struct PropertyKey { public Guid FormatId; public int PropertyId; }

    [StructLayout(LayoutKind.Sequential)]
    struct PropVariant { public ushort Type, R1, R2, R3; public IntPtr Value, Value2; }

    [ComImport, Guid("886d8eeb-8cf2-4446-8d02-cdba1dbdcf99"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IPropertyStore
    {
        void GetCount(out int count);
        void GetAt(int index, out PropertyKey key);
        void GetValue(ref PropertyKey key, out PropVariant value);
    }

    [ComImport, Guid("1CB9AD4C-DBFA-4c32-B178-C2F568A703B2"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IAudioClient
    {
        void Initialize(int shareMode, uint streamFlags, long bufferDuration, long periodicity, IntPtr format, IntPtr sessionGuid);
        void GetBufferSize(out uint frames);
        void GetStreamLatency(out long latency);
        void GetCurrentPadding(out uint frames);
        void IsFormatSupported(int shareMode, IntPtr format, out IntPtr closest);
        void GetMixFormat(out IntPtr format);
        void GetDevicePeriod(out long defaultPeriod, out long minimumPeriod);
        void Start();
        void Stop();
        void Reset();
        void SetEventHandle(IntPtr handle);
        void GetService(ref Guid iid, [MarshalAs(UnmanagedType.IUnknown)] out object instance);
    }

    [ComImport, Guid("C8ADBD64-E71E-48a0-A4DE-185C395CD317"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IAudioCaptureClient
    {
        void GetBuffer(out IntPtr data, out uint frames, out uint flags, out ulong devicePosition, out ulong qpcPosition);
        void ReleaseBuffer(uint frames);
        void GetNextPacketSize(out uint frames);
    }

    [ComImport, Guid("F294ACFC-3146-4483-A7BF-ADDCA7C260E2"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IAudioRenderClient
    {
        void GetBuffer(uint frames, out IntPtr data);
        void ReleaseBuffer(uint frames, uint flags);
    }

    class Device
    {
        public string Id;
        public string Name;
        public IMMDevice Handle;
        public bool Input; // a microphone or other recording device
        public override string ToString() { return Name; }
    }

    static class Audio
    {
        [DllImport("ole32.dll")]
        static extern int PropVariantClear(ref PropVariant value);

        static IMMDeviceEnumerator Enumerator()
        {
            return (IMMDeviceEnumerator)new MMDeviceEnumeratorClass();
        }

        static Device Describe(IMMDevice handle)
        {
            Device d = new Device();
            d.Handle = handle;
            handle.GetId(out d.Id);
            IPropertyStore store;
            handle.OpenPropertyStore(0, out store);
            PropertyKey key = new PropertyKey();
            key.FormatId = new Guid("a45c254e-df1c-4efd-8020-67d146a850e0"); // friendly name
            key.PropertyId = 14;
            PropVariant value;
            store.GetValue(ref key, out value);
            d.Name = Marshal.PtrToStringUni(value.Value);
            PropVariantClear(ref value);
            return d;
        }

        public static List<Device> Outputs() { return Devices(0 /* render */); }

        public static List<Device> Inputs() { return Devices(1 /* capture */); }

        static List<Device> Devices(int flow)
        {
            IMMDeviceCollection all;
            Enumerator().EnumAudioEndpoints(flow, 1 /* active */, out all);
            int count;
            all.GetCount(out count);
            List<Device> list = new List<Device>();
            for (int i = 0; i < count; i++)
            {
                IMMDevice handle;
                all.Item(i, out handle);
                Device d = Describe(handle);
                d.Input = flow == 1;
                list.Add(d);
            }
            return list;
        }

        // Returns null when there is no recording device.
        public static Device DefaultInput()
        {
            try
            {
                IMMDevice handle;
                Enumerator().GetDefaultAudioEndpoint(1, 0 /* console */, out handle);
                Device d = Describe(handle);
                d.Input = true;
                return d;
            }
            catch (Exception) { return null; }
        }

        public static Device DefaultOutput()
        {
            IMMDevice handle;
            Enumerator().GetDefaultAudioEndpoint(0, 0 /* console */, out handle);
            return Describe(handle);
        }
    }

    // A saved device. The name is kept to find it again if the id changes after a driver update.
    class Choice
    {
        public const string DefaultId = "default";
        public static string DefaultName { get { return L.T("既定の出力デバイス（切り替えに追従）", "Default output device (follows changes)"); } }

        public const string DefaultInputId = "default-input";
        public static string DefaultInputName { get { return L.T("既定の入力デバイス（マイク・切り替えに追従）", "Default input device (follows changes)"); } }

        public string Id;
        public string Name;
        public bool Input;

        public Choice(string id, string name) { Id = id; Name = name; }
        public Choice(string id, string name, bool input) : this(id, name) { Input = input; }

        public bool IsDefault { get { return Id == DefaultId || Id == DefaultInputId; } }

        public Device Find(List<Device> outputs)
        {
            return outputs.Find(d => d.Id == Id) ?? outputs.Find(d => d.Name == Name);
        }
    }

    // Settings and log live per user, so the exe also works from a read-only folder.
    static class Data
    {
        static readonly string Folder = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "OtoWake");

        public static string File(string name)
        {
            Directory.CreateDirectory(Folder);
            return Path.Combine(Folder, name);
        }
    }

    class Selection
    {
        public readonly List<Choice> Sources = new List<Choice>();
        public readonly List<Choice> Targets = new List<Choice>();

        static string SettingsFile { get { return Data.File("otowake.settings.txt"); } }

        // One device per line: source|input|target <tab> id <tab> name. Returns null when nothing is set up.
        public static Selection Load()
        {
            try
            {
                if (!File.Exists(SettingsFile)) return null;
                Selection s = new Selection();
                foreach (string line in File.ReadAllLines(SettingsFile))
                {
                    string[] part = line.Split('\t');
                    if (part.Length < 3) continue;
                    if (part[0] == "source") s.Sources.Add(new Choice(part[1], part[2]));
                    if (part[0] == "input") s.Sources.Add(new Choice(part[1], part[2], true));
                    if (part[0] == "target") s.Targets.Add(new Choice(part[1], part[2]));
                }
                return s.Sources.Count > 0 && s.Targets.Count > 0 ? s : null;
            }
            catch (IOException) { return null; }
        }

        public void Save()
        {
            List<string> lines = new List<string>();
            foreach (Choice c in Sources) lines.Add((c.Input ? "input\t" : "source\t") + c.Id + "\t" + c.Name);
            foreach (Choice c in Targets) lines.Add("target\t" + c.Id + "\t" + c.Name);
            File.WriteAllLines(SettingsFile, lines.ToArray());
        }
    }

    static class Log
    {
        static string LogFile { get { return Data.File("otowake.log"); } }
        static readonly object Gate = new object();

        public static void Write(string message)
        {
            lock (Gate)
            {
                try
                {
                    if (File.Exists(LogFile) && new FileInfo(LogFile).Length > 200000) File.Delete(LogFile);
                    File.AppendAllText(LogFile, DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss ") + message + Environment.NewLine);
                }
                catch (IOException) { }
            }
        }
    }

    // Copies one source device to one target device on its own thread.
    // Several pairs can share a target: Windows mixes the streams itself.
    class Pipe
    {
        const uint Loopback = 0x00020000;
        const uint EventCallback = 0x00040000;
        const uint AutoConvert = 0x80000000;
        const uint DefaultQuality = 0x08000000;
        const uint Silent = 0x2;
        const long BufferDuration = 2000000; // 200 ms in 100 ns units
        const int PrefillMs = 30;
        const int LimitMs = 90; // above this the copy lags too far behind, so drop a packet
        // A live voice should lag less than mirrored sound.
        const int MicPrefillMs = 20;
        const int MicLimitMs = 60;

        public readonly string Label;
        readonly Device source, target;
        readonly ManualResetEvent stop = new ManualResetEvent(false);
        readonly Thread thread;
        long copied, dropped, refilled;
        float peak;

        public Pipe(Device from, Device to)
        {
            source = from;
            target = to;
            Label = from.Name + " -> " + to.Name;
            thread = new Thread(Run);
            thread.SetApartmentState(ApartmentState.MTA);
            thread.Priority = ThreadPriority.AboveNormal;
            thread.IsBackground = true;
            thread.Start();
        }

        public bool Alive { get { return thread.IsAlive; } }
        public string Error { get; private set; }

        public void Close()
        {
            stop.Set();
            thread.Join(2000);
            Log.Write(String.Format("stopped: {0} copiedFrames={1} droppedPackets={2} refills={3} peak={4:0.000}",
                Label, copied, dropped, refilled, peak));
        }

        static IAudioClient Open(Device d)
        {
            Guid iid = typeof(IAudioClient).GUID;
            object o;
            d.Handle.Activate(ref iid, 23 /* CLSCTX_ALL */, IntPtr.Zero, out o);
            return (IAudioClient)o;
        }

        static object Service(IAudioClient client, Type type)
        {
            Guid iid = type.GUID;
            object o;
            client.GetService(ref iid, out o);
            return o;
        }

        void Run()
        {
            IAudioClient input = null, output = null;
            AutoResetEvent ready = new AutoResetEvent(false);
            IntPtr format = IntPtr.Zero;
            try
            {
                input = Open(source);
                output = Open(target);
                input.GetMixFormat(out format);
                int rate = Marshal.ReadInt32(format, 4);
                int frameBytes = Marshal.ReadInt16(format, 12);
                int bits = Marshal.ReadInt16(format, 14);

                bool mic = source.Input;
                int prefillMs = mic ? MicPrefillMs : PrefillMs;
                int limitMs = mic ? MicLimitMs : LimitMs;
                input.Initialize(0, mic ? EventCallback : Loopback, BufferDuration, 0, format, IntPtr.Zero);
                // A microphone wakes the loop as soon as sound arrives; loopback is polled.
                if (mic) input.SetEventHandle(ready.SafeWaitHandle.DangerousGetHandle());
                WaitHandle[] signals = new WaitHandle[] { stop, ready };
                output.Initialize(0, AutoConvert | DefaultQuality, BufferDuration, 0, format, IntPtr.Zero);
                IAudioCaptureClient capture = (IAudioCaptureClient)Service(input, typeof(IAudioCaptureClient));
                IAudioRenderClient render = (IAudioRenderClient)Service(output, typeof(IAudioRenderClient));
                uint size;
                output.GetBufferSize(out size);

                byte[] buffer = new byte[0];
                output.Start();
                input.Start();
                Log.Write("copying: " + Label);

                while (WaitHandle.WaitAny(signals, mic ? 100 : 5) != 0)
                {
                    uint next;
                    capture.GetNextPacketSize(out next);
                    while (next > 0)
                    {
                        IntPtr data;
                        uint frames, flags;
                        ulong position, qpc;
                        capture.GetBuffer(out data, out frames, out flags, out position, out qpc);
                        int bytes = (int)frames * frameBytes;
                        if (buffer.Length < bytes) buffer = new byte[bytes];
                        bool silent = (flags & Silent) != 0;
                        if (!silent) Marshal.Copy(data, buffer, 0, bytes);
                        capture.ReleaseBuffer(frames);

                        uint queued;
                        output.GetCurrentPadding(out queued);
                        if (queued == 0)
                        {
                            uint prefill = (uint)(rate * prefillMs / 1000);
                            IntPtr gap;
                            render.GetBuffer(prefill, out gap);
                            render.ReleaseBuffer(prefill, Silent);
                            queued = prefill;
                            refilled++;
                        }
                        if (queued > rate * limitMs / 1000 || queued + frames > size)
                        {
                            dropped++;
                        }
                        else
                        {
                            IntPtr destination;
                            render.GetBuffer(frames, out destination);
                            if (!silent) Marshal.Copy(buffer, 0, destination, bytes);
                            render.ReleaseBuffer(frames, silent ? Silent : 0);
                            copied += frames;
                            // Shared-mode mix formats are 32-bit float; the peak is only for the log.
                            if (!silent && bits == 32)
                                for (int i = 0; i < bytes; i += 4)
                                    peak = Math.Max(peak, Math.Abs(BitConverter.ToSingle(buffer, i)));
                        }
                        capture.GetNextPacketSize(out next);
                    }
                }
                input.Stop();
                output.Stop();
            }
            catch (Exception e)
            {
                Error = e.Message; // the mixer closes this pipe and opens a new one
            }
            finally
            {
                if (format != IntPtr.Zero) Marshal.FreeCoTaskMem(format);
                if (input != null) Marshal.ReleaseComObject(input);
                if (output != null) Marshal.ReleaseComObject(output);
                ready.Dispose();
            }
        }
    }

    // Keeps one pipe running for every source and target pair that is currently possible.
    class Mixer
    {
        readonly WaitHandle stop;
        readonly int seconds;
        readonly Dictionary<string, Pipe> pipes = new Dictionary<string, Pipe>();
        readonly Dictionary<string, string> errors = new Dictionary<string, string>();

        public volatile string State = L.T("準備中", "Starting");

        public Mixer(WaitHandle stopSignal, int secondsToRun)
        {
            stop = stopSignal;
            seconds = secondsToRun;
        }

        public void Run()
        {
            Stopwatch run = Stopwatch.StartNew();
            do
            {
                try { Update(); }
                catch (Exception e)
                {
                    State = L.T("再接続中", "Reconnecting");
                    Log.Write("retrying: " + e.Message);
                }
            }
            while (!stop.WaitOne(1000) && !(seconds > 0 && run.Elapsed.TotalSeconds >= seconds));
            foreach (Pipe p in pipes.Values) p.Close();
            pipes.Clear();
        }

        void Update()
        {
            Dictionary<string, Device[]> wanted = new Dictionary<string, Device[]>();
            Selection selection = Selection.Load();
            if (selection != null)
            {
                List<Device> outputs = Audio.Outputs();
                List<Device> inputs = Audio.Inputs();
                Dictionary<string, Device> sources = new Dictionary<string, Device>();
                foreach (Choice c in selection.Sources)
                {
                    Device d = c.Id == Choice.DefaultId ? Audio.DefaultOutput()
                        : c.Id == Choice.DefaultInputId ? Audio.DefaultInput()
                        : c.Find(c.Input ? inputs : outputs);
                    if (d != null) sources[d.Id] = d;
                }
                foreach (Choice c in selection.Targets)
                {
                    Device to = c.Find(outputs);
                    // A device that is also a source would feed back into itself.
                    if (to == null || sources.ContainsKey(to.Id)) continue;
                    foreach (Device from in sources.Values) wanted[from.Id + "|" + to.Id] = new Device[] { from, to };
                }
            }

            foreach (string key in new List<string>(pipes.Keys))
            {
                Pipe p = pipes[key];
                if (wanted.ContainsKey(key) && p.Alive) continue;
                if (p.Error != null)
                {
                    // Log a repeating failure once.
                    string last;
                    if (!errors.TryGetValue(key, out last) || last != p.Error) Log.Write("failed: " + p.Label + " " + p.Error);
                    errors[key] = p.Error;
                }
                p.Close();
                pipes.Remove(key);
            }
            foreach (KeyValuePair<string, Device[]> pair in wanted)
                if (!pipes.ContainsKey(pair.Key)) pipes[pair.Key] = new Pipe(pair.Value[0], pair.Value[1]);

            if (pipes.Count == 0) State = L.T("待機中: 使えるコピー元かコピー先がありません", "Waiting: no usable source or target");
            else State = L.T("コピー中（" + pipes.Count + "経路）", "Copying (routes: " + pipes.Count + ")");
        }
    }

    class SettingsForm : Form
    {
        readonly CheckedListBox sources = new CheckedListBox();
        readonly CheckedListBox targets = new CheckedListBox();

        public SettingsForm()
        {
            Text = L.T("OtoWake 設定", "OtoWake Settings");
            Font = SystemFonts.MessageBoxFont;
            FormBorderStyle = FormBorderStyle.FixedDialog;
            MaximizeBox = false;
            MinimizeBox = false;
            StartPosition = FormStartPosition.CenterScreen;
            AutoScaleDimensions = new SizeF(96F, 96F);
            AutoScaleMode = AutoScaleMode.Dpi;
            ClientSize = new Size(440, 486);

            Selection saved = Selection.Load();
            List<Device> outputs = Audio.Outputs();
            List<Choice> from = new List<Choice>();
            from.Add(new Choice(Choice.DefaultId, Choice.DefaultName));
            List<Choice> to = new List<Choice>();
            foreach (Device d in outputs)
            {
                from.Add(new Choice(d.Id, d.Name));
                to.Add(new Choice(d.Id, d.Name));
            }
            List<Device> inputs = Audio.Inputs();
            from.Add(new Choice(Choice.DefaultInputId, Choice.DefaultInputName, true));
            foreach (Device d in inputs) from.Add(new Choice(d.Id, d.Name, true));

            AddList(L.T("コピー元（出力の音やマイク・複数可）", "Copy from (output sound or microphones, multiple allowed)"), sources, from, saved == null ? null : saved.Sources, outputs, inputs, 14, 176);
            AddList(L.T("コピー先（ここに流す・複数可）", "Copy to (where to play it, multiple allowed)"), targets, to, saved == null ? null : saved.Targets, outputs, inputs, 276, 128);
            // A big arrow between the two lists: sound flows from the top one to the bottom one.
            Panel arrow = new Panel();
            arrow.SetBounds(16, 220, 408, 48);
            arrow.Paint += delegate(object sender, PaintEventArgs e)
            {
                float w = arrow.Width, h = arrow.Height;
                float middle = w / 2, shaft = h * 0.35f, head = h * 0.85f;
                e.Graphics.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
                e.Graphics.FillPolygon(Brushes.DodgerBlue, new PointF[] {
                    new PointF(middle - shaft, 0), new PointF(middle + shaft, 0), new PointF(middle + shaft, h * 0.45f),
                    new PointF(middle + head, h * 0.45f), new PointF(middle, h - 1), new PointF(middle - head, h * 0.45f),
                    new PointF(middle - shaft, h * 0.45f) });
            };
            Controls.Add(arrow);
            if (saved == null) sources.SetItemChecked(0, true);

            Button ok = new Button();
            ok.Text = "OK";
            ok.SetBounds(220, 444, 100, 30);
            ok.Click += delegate { Apply(outputs); };

            Button cancel = new Button();
            cancel.Text = L.T("キャンセル", "Cancel");
            cancel.SetBounds(324, 444, 100, 30);
            cancel.DialogResult = DialogResult.Cancel;

            AcceptButton = ok;
            CancelButton = cancel;
            Controls.Add(ok);
            Controls.Add(cancel);
        }

        class Entry
        {
            public Choice Choice;
            public bool Missing;
            public override string ToString()
            {
                string name = Choice.Input && !Choice.IsDefault ? L.T("［入力］", "[Input] ") + Choice.Name : Choice.Name;
                return Missing ? L.T("（未接続）", "(not connected) ") + name : name;
            }
        }

        void AddList(string title, CheckedListBox list, List<Choice> choices, List<Choice> saved, List<Device> outputs, List<Device> inputs, int top, int height)
        {
            Label label = new Label();
            label.Text = title;
            label.SetBounds(16, top, 408, 20);

            list.CheckOnClick = true;
            list.IntegralHeight = false;
            list.HorizontalScrollbar = true;
            list.SetBounds(16, top + 24, 408, height);

            foreach (Choice c in choices)
            {
                Entry entry = new Entry();
                entry.Choice = c;
                bool on = saved != null && saved.Exists(s => s.Input == c.Input && (s.Id == c.Id ||
                    (!s.IsDefault && s.Name == c.Name && s.Find(s.Input ? inputs : outputs) != null && s.Find(s.Input ? inputs : outputs).Id == c.Id)));
                list.Items.Add(entry, on);
            }
            // Keep saved devices that are unplugged right now, so that OK does not forget them.
            if (saved != null)
                foreach (Choice s in saved)
                    if (!s.IsDefault && s.Find(s.Input ? inputs : outputs) == null)
                    {
                        Entry entry = new Entry();
                        entry.Choice = s;
                        entry.Missing = true;
                        list.Items.Add(entry, true);
                    }

            Controls.Add(label);
            Controls.Add(list);
        }

        void Apply(List<Device> outputs)
        {
            Selection selection = new Selection();
            foreach (Entry e in sources.CheckedItems) selection.Sources.Add(e.Choice);
            foreach (Entry e in targets.CheckedItems) selection.Targets.Add(e.Choice);

            string problem = null;
            if (selection.Sources.Count == 0 || selection.Targets.Count == 0)
                problem = L.T("コピー元とコピー先を、それぞれ1つ以上選んでください。", "Select at least one source and one target.");
            else
                foreach (Choice s in selection.Sources)
                {
                    if (s.Input) continue; // a microphone cannot also be a target
                    string id = s.Id == Choice.DefaultId ? Audio.DefaultOutput().Id : s.Id;
                    Choice both = selection.Targets.Find(t => t.Id == id);
                    if (both != null)
                        problem = L.T("「" + both.Name + "」がコピー元とコピー先の両方になっています。音がループするので、どちらかを外してください。", "\"" + both.Name + "\" is both a source and a target. That would loop the sound, so please uncheck one.");
                }

            if (problem != null)
            {
                MessageBox.Show(this, problem, "OtoWake", MessageBoxButtons.OK, MessageBoxIcon.Information);
                return;
            }
            selection.Save();
            DialogResult = DialogResult.OK;
        }
    }

    // Start with Windows: a per-user Run entry, only written when the user ticks the menu item.
    static class AutoStart
    {
        const string RunKey = @"Software\Microsoft\Windows\CurrentVersion\Run";
        static string Command { get { return "\"" + Application.ExecutablePath + "\""; } }

        public static bool Enabled
        {
            get
            {
                using (RegistryKey key = Registry.CurrentUser.OpenSubKey(RunKey))
                    return key != null && Command.Equals(key.GetValue("OtoWake") as string, StringComparison.OrdinalIgnoreCase);
            }
            set
            {
                using (RegistryKey key = Registry.CurrentUser.CreateSubKey(RunKey))
                {
                    if (value) key.SetValue("OtoWake", Command);
                    else key.DeleteValue("OtoWake", false);
                }
            }
        }
    }

    class Tray : ApplicationContext
    {
        [DllImport("user32.dll")]
        static extern bool DestroyIcon(IntPtr handle);

        readonly NotifyIcon icon = new NotifyIcon();
        readonly System.Windows.Forms.Timer timer = new System.Windows.Forms.Timer();
        SettingsForm settings;

        public Tray(Mixer mixer, Thread worker, EventWaitHandle show)
        {
            ToolStripMenuItem state = new ToolStripMenuItem();
            state.Enabled = false;
            ToolStripMenuItem configure = new ToolStripMenuItem(L.T("設定...", "Settings..."));
            configure.Click += delegate { ShowSettings(); };
            ToolStripMenuItem startup = new ToolStripMenuItem(L.T("Windows起動時に自動で開始", "Start with Windows"));
            startup.Click += delegate { AutoStart.Enabled = !AutoStart.Enabled; };
            ToolStripMenuItem exit = new ToolStripMenuItem(L.T("終了", "Exit"));
            exit.Click += delegate { ExitThread(); };

            ContextMenuStrip menu = new ContextMenuStrip();
            menu.Items.AddRange(new ToolStripItem[] { state, new ToolStripSeparator(), configure, startup, new ToolStripSeparator(), exit });
            menu.Opening += delegate
            {
                state.Text = mixer.State;
                startup.Checked = AutoStart.Enabled;
            };

            icon.Icon = DrawIcon();
            icon.Text = "OtoWake";
            icon.ContextMenuStrip = menu;
            icon.Visible = true;
            icon.DoubleClick += delegate { ShowSettings(); };

            timer.Interval = 500;
            timer.Tick += delegate
            {
                if (!worker.IsAlive) { ExitThread(); return; }
                icon.Text = "OtoWake - " + mixer.State;
                if (show.WaitOne(0)) ShowSettings();
            };
            timer.Start();
        }

        void ShowSettings()
        {
            if (settings != null)
            {
                settings.Activate();
                return;
            }
            using (settings = new SettingsForm())
                settings.ShowDialog();
            settings = null;
        }

        // Two overlapping dots: one sound, two places.
        static Icon DrawIcon()
        {
            using (Bitmap picture = new Bitmap(32, 32))
            using (Graphics g = Graphics.FromImage(picture))
            {
                g.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
                g.FillEllipse(Brushes.DeepSkyBlue, 1, 7, 19, 19);
                g.FillEllipse(Brushes.Orange, 12, 7, 19, 19);
                IntPtr handle = picture.GetHicon();
                Icon result = (Icon)Icon.FromHandle(handle).Clone();
                DestroyIcon(handle);
                return result;
            }
        }

        protected override void ExitThreadCore()
        {
            timer.Stop();
            icon.Visible = false;
            icon.Dispose();
            base.ExitThreadCore();
        }
    }

    static class Program
    {
        [DllImport("user32.dll")]
        static extern bool SetProcessDPIAware();

        // Options: --list, --stop, --seconds <n>
        [STAThread]
        static int Main(string[] args)
        {
            SetProcessDPIAware();
            Application.EnableVisualStyles();

            int seconds = 0;
            for (int i = 0; i < args.Length; i++)
            {
                if (args[i] == "--list")
                {
                    foreach (Device d in Audio.Outputs()) Console.WriteLine(d.Name);
                    return 0;
                }
                if (args[i] == "--seconds" && i + 1 < args.Length) seconds = int.Parse(args[++i]);
            }

            bool first;
            using (Mutex mutex = new Mutex(true, "Local\\OtoWake", out first))
            using (EventWaitHandle stop = new EventWaitHandle(false, EventResetMode.ManualReset, "Local\\OtoWakeStop"))
            using (EventWaitHandle show = new EventWaitHandle(false, EventResetMode.AutoReset, "Local\\OtoWakeShow"))
            {
                if (Array.IndexOf(args, "--stop") >= 0)
                {
                    if (!first) stop.Set();
                    return 0;
                }
                // Starting it again while it runs opens the settings of the running one.
                if (!first)
                {
                    show.Set();
                    return 0;
                }
                if (Selection.Load() == null)
                {
                    using (SettingsForm form = new SettingsForm())
                        if (form.ShowDialog() != DialogResult.OK) return 0;
                }

                stop.Reset();
                // Audio runs on MTA threads; the STA main thread is only for the tray and windows.
                Mixer mixer = new Mixer(stop, seconds);
                Thread worker = new Thread(mixer.Run);
                worker.SetApartmentState(ApartmentState.MTA);
                worker.Start();
                // --stop ends the worker, which the tray notices and then closes.
                Application.Run(new Tray(mixer, worker, show));
                stop.Set();
                worker.Join();
                return 0;
            }
        }
    }
}
