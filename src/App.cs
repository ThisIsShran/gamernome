using System;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Globalization;
using System.IO;
using System.Runtime.InteropServices;
using System.Threading;
using System.Windows.Forms;

namespace MinimapMetronome {
    public sealed class CountdownRing : Panel {
        public double Remaining = 10;
        public int Interval = 10;
        public bool Running;
        public CountdownRing() { DoubleBuffered = true; }
        protected override void OnPaint(PaintEventArgs e) {
            base.OnPaint(e);
            e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
            float diameter = Math.Min(Width, Height) - 12;
            var circle = new RectangleF((Width - diameter) / 2, (Height - diameter) / 2, diameter, diameter);
            using (var track = new Pen(Color.FromArgb(47, 54, 66), 4)) e.Graphics.DrawEllipse(track, circle);
            float portion = Interval == 0 ? 0 : (float)Math.Max(0, Math.Min(1, Remaining / Interval));
            using (var arc = new Pen(Color.FromArgb(171, 215, 192), 4)) {
                arc.StartCap = LineCap.Round; arc.EndCap = LineCap.Round;
                if (portion > 0) e.Graphics.DrawArc(arc, circle, -90, portion * 359.9f);
            }
        }
    }
    // Draw small symbols ourselves so their shape does not depend on installed symbol fonts.
    public sealed class GlyphButton : Button {
        public string Glyph = "play";
        protected override void OnPaint(PaintEventArgs e) {
            base.OnPaint(e); e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
            float x = ClientSize.Width / 2f, y = ClientSize.Height / 2f, s = Math.Min(Width, Height) * .18f;
            Color color = Enabled ? ForeColor : Color.FromArgb(91, 105, 118);
            using (var brush = new SolidBrush(color)) using (var pen = new Pen(color, Math.Max(1.5f, s / 3))) {
                pen.StartCap = pen.EndCap = LineCap.Round;
                if (Glyph == "play") e.Graphics.FillPolygon(brush, new[]{new PointF(x-s*.7f,y-s),new PointF(x-s*.7f,y+s),new PointF(x+s,y)});
                else if (Glyph == "pause") { e.Graphics.FillRectangle(brush,x-s,y-s,s*.65f,s*2); e.Graphics.FillRectangle(brush,x+s*.35f,y-s,s*.65f,s*2); }
                else { float direction = Glyph == "up" ? -1 : 1; e.Graphics.DrawLines(pen,new[]{new PointF(x-s,y-direction*s/2),new PointF(x,y+direction*s/2),new PointF(x+s,y-direction*s/2)}); }
            }
        }
    }
    public sealed class MainWindow : Form {
        readonly BeatEngine engine = new BeatEngine();
        readonly CountdownRing ring = new CountdownRing();
        readonly TextBox interval = new TextBox();
        readonly TrackBar volume = new TrackBar();
        readonly ComboBox sounds = new ComboBox();
        readonly GlyphButton start = new GlyphButton();
        readonly GlyphButton decrease = new GlyphButton { Glyph = "down" }, increase = new GlyphButton { Glyph = "up" };
        readonly CheckBox listen = new CheckBox();
        readonly Label status = new Label();
        readonly ToolTip voiceHelp = new ToolTip();
        readonly Label volumeLabel = new Label();
        readonly System.Windows.Forms.Timer refresh = new System.Windows.Forms.Timer();
        readonly string settingsPath;
        OfflineVoice voice;
        bool closing, initialized, dirty, statusExpanded;
        DateTime changedAt;
        string audioFailure;
        string settingsFailure;
        public BeatEngine Engine { get { return engine; } }
        public MainWindow(string settingsFile) {
            settingsPath = settingsFile;
            Text = "Gamernome";
            AutoScaleDimensions = new SizeF(96, 96); AutoScaleMode = AutoScaleMode.Dpi;
            ClientSize = new Size(380, 252); FormBorderStyle = FormBorderStyle.FixedSingle;
            MaximizeBox = false; StartPosition = FormStartPosition.CenterScreen;
            BackColor = Color.FromArgb(23, 28, 36); ForeColor = Color.FromArgb(240, 243, 248);
            Font = new Font("Segoe UI", 9);
            Icon = Icon.ExtractAssociatedIcon(Application.ExecutablePath);
            var layout = new TableLayoutPanel { Dock = DockStyle.Fill, Padding = new Padding(14), ColumnCount = 1, RowCount = 6 };
            layout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,100));
            foreach (int height in new[]{196,0,0,0,28,0}) layout.RowStyles.Add(new RowStyle(SizeType.Absolute,height));
            Controls.Add(layout);
            var top = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 2, RowCount = 1, Margin = Padding.Empty };
            top.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute,150)); top.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,100));
            top.RowStyles.Add(new RowStyle(SizeType.Percent,100)); layout.Controls.Add(top,0,0);
            var options=new TableLayoutPanel {Dock=DockStyle.Fill,ColumnCount=1,RowCount=5,Padding=new Padding(0,12,12,12),Margin=Padding.Empty};
            options.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,100));
            foreach(int height in new[]{36,24,38,34,36})options.RowStyles.Add(new RowStyle(SizeType.Absolute,height));top.Controls.Add(options,0,0);
            sounds.DropDownStyle = ComboBoxStyle.DropDownList; sounds.FlatStyle = FlatStyle.Flat; sounds.BackColor = Color.FromArgb(35,43,55); sounds.ForeColor = ForeColor;
            sounds.Items.AddRange(SoftBeat.Names); sounds.SelectedIndex = 2; sounds.AccessibleName = "Cue sound"; sounds.Width=138; sounds.DropDownWidth=160; sounds.Anchor=AnchorStyles.Left; sounds.Margin=Padding.Empty;
            options.Controls.Add(sounds,0,0); voiceHelp.SetToolTip(sounds,"Choose sound");
            ring.Dock=DockStyle.Fill; ring.Margin=new Padding(4,0,4,0); ring.ForeColor=ForeColor; ring.AccessibleName="Cue countdown"; top.Controls.Add(ring,1,0);
            // Keep opaque child controls wholly inside the circle. Transparent children
            // repaint their parent's background independently and can flash over the arc.
            ring.Padding=new Padding(36,64,36,40);
            var dial = new TableLayoutPanel { Dock=DockStyle.Fill, ColumnCount=1, RowCount=2, BackColor=BackColor, Margin=Padding.Empty };
            dial.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,100)); dial.RowStyles.Add(new RowStyle(SizeType.Percent,70)); dial.RowStyles.Add(new RowStyle(SizeType.Percent,30)); ring.Controls.Add(dial);
            var number = new TableLayoutPanel { Anchor=AnchorStyles.None,Size=new Size(112,60), ColumnCount=3, RowCount=1, Margin=Padding.Empty };
            number.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute,28)); number.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,100)); number.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute,28)); number.RowStyles.Add(new RowStyle(SizeType.Percent,100)); dial.Controls.Add(number,0,0);
            interval.Text="10"; interval.Font=new Font("Segoe UI",30); interval.BorderStyle=BorderStyle.None; interval.BackColor=BackColor; interval.ForeColor=ForeColor; interval.TextAlign=HorizontalAlignment.Center;
            interval.AccessibleName="Interval in seconds"; interval.AccessibleDescription="Whole seconds from 0 to 60. Zero pauses. Press Enter to apply."; interval.Width=56; interval.Anchor=AnchorStyles.None; interval.Margin=Padding.Empty; number.Controls.Add(interval,1,0);
            voiceHelp.SetToolTip(interval,"Seconds between cues (0-60). Enter to apply; 0 pauses.");
            decrease.AccessibleName="Decrease interval"; increase.AccessibleName="Increase interval";
            foreach(var button in new[]{decrease,increase}) {button.Size=new Size(28,34);button.Anchor=AnchorStyles.None;button.Margin=Padding.Empty;StyleButton(button,false);button.FlatAppearance.BorderSize=0;button.BackColor=BackColor;}
            number.Controls.Add(decrease,0,0); number.Controls.Add(increase,2,0);
            start.Size=new Size(40,24); start.Anchor=AnchorStyles.None; start.Margin=Padding.Empty; StyleButton(start,false);start.FlatAppearance.BorderSize=0;start.BackColor=BackColor;start.ForeColor=Color.FromArgb(171,215,192);start.FlatAppearance.MouseOverBackColor=Color.FromArgb(30,39,47); dial.Controls.Add(start,0,1);
            var preview = new Button { Text="Test sound", AccessibleName="Test sound", Size=new Size(138,30), Anchor=AnchorStyles.Left, Margin=Padding.Empty }; StyleButton(preview,false); options.Controls.Add(preview,0,3);
            var volumeRow = new TableLayoutPanel { Dock=DockStyle.Fill, ColumnCount=2, RowCount=1, Margin=Padding.Empty };
            volumeRow.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,100)); volumeRow.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute,44)); volumeRow.RowStyles.Add(new RowStyle(SizeType.Percent,100)); options.Controls.Add(volumeRow,0,1);
            volumeRow.Controls.Add(new Label {Text="Volume",AccessibleName="Volume label",Dock=DockStyle.Fill,TextAlign=ContentAlignment.MiddleLeft,Margin=Padding.Empty},0,0);
            volumeLabel.Dock=DockStyle.Fill;volumeLabel.Margin=Padding.Empty;volumeLabel.TextAlign=ContentAlignment.MiddleRight;volumeLabel.AccessibleName="Volume percent";volumeRow.Controls.Add(volumeLabel,1,0);
            volume.Dock=DockStyle.Fill; volume.Margin=new Padding(0,3,0,3); volume.Minimum = 0; volume.Maximum = 500; volume.Value = 375;
            volume.SmallChange = 5; volume.LargeChange = 25;
            volume.TickStyle = TickStyle.None; volume.AutoSize = false; volume.AccessibleName = "Cue volume"; options.Controls.Add(volume,0,2);
            // Voice toggle sits right under Test sound, same size, so all the controls line up in one column.
            listen.Appearance=Appearance.Button;listen.FlatStyle=FlatStyle.Flat;listen.FlatAppearance.BorderColor=Color.FromArgb(67,78,94);listen.FlatAppearance.CheckedBackColor=Color.FromArgb(171,215,192);listen.BackColor=Color.FromArgb(35,43,55);
            listen.TextAlign=ContentAlignment.MiddleCenter;listen.Size=new Size(138,30);listen.Anchor=AnchorStyles.Left|AnchorStyles.Bottom;listen.Margin=Padding.Empty;listen.Cursor=Cursors.Hand;listen.AccessibleName="Listen for voice commands";options.Controls.Add(listen,0,4);
            var commands = new TableLayoutPanel {Dock=DockStyle.Fill,ColumnCount=2,RowCount=1,Margin=Padding.Empty};
            commands.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,50));commands.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,50));commands.RowStyles.Add(new RowStyle(SizeType.Percent,100));layout.Controls.Add(commands,0,4);
            commands.Controls.Add(CommandLabel("Say “metronome start”"),0,0);commands.Controls.Add(CommandLabel("Say “metronome stop”"),1,0);
            status.Dock=DockStyle.Fill;status.TextAlign=ContentAlignment.MiddleCenter;status.ForeColor=Color.FromArgb(255,197,127);status.Margin=Padding.Empty;status.Visible=false;status.AccessibleName="Gamernome error";layout.Controls.Add(status,0,5);
            status.TextChanged += delegate {
                bool show = status.Text.Length > 0;
                if (show == statusExpanded) return;
                int previousHeight = (int)layout.RowStyles[5].Height;
                int height = show ? (int)Math.Ceiling(44 * CurrentAutoScaleDimensions.Width / 96) : 0;
                statusExpanded = show;
                layout.RowStyles[5].Height = height;
                ClientSize = new Size(ClientSize.Width, ClientSize.Height + height - previousHeight);
                status.Visible = show;
            };
            LoadSettings();
            engine.SetInterval(Int32.Parse(interval.Text,CultureInfo.InvariantCulture)); engine.SetVolume(volume.Value); engine.SetSound(sounds.SelectedIndex);
            interval.Leave+=delegate{CommitInterval();};
            interval.TextChanged+=delegate{UpdateView();};
            interval.KeyDown+=delegate(object sender,KeyEventArgs e){if(e.KeyCode==Keys.Enter){CommitInterval();e.SuppressKeyPress=true;}else if(e.KeyCode==Keys.Escape){interval.Text=engine.Interval.ToString(CultureInfo.InvariantCulture);e.SuppressKeyPress=true;}else if(e.KeyCode==Keys.Up || e.KeyCode==Keys.Down){AdjustInterval(e.KeyCode==Keys.Up?1:-1);e.SuppressKeyPress=true;}};
            decrease.Click+=delegate{AdjustInterval(-1);};increase.Click+=delegate{AdjustInterval(1);};
            volume.ValueChanged += delegate { engine.SetVolume(volume.Value); MarkDirty(); UpdateView(); };
            sounds.SelectedIndexChanged += delegate { engine.SetSound(sounds.SelectedIndex); MarkDirty(); UpdateView(); };
            start.Click += delegate { CommitInterval(); if (engine.Running) engine.Stop(); else { audioFailure = null; engine.Start(); } UpdateView(); };
            preview.Click += delegate { try { audioFailure=null;engine.Preview();UpdateView(); } catch (Exception ex) { audioFailure = ex.Message; UpdateView(); } };
            listen.CheckedChanged += delegate { ToggleVoice(); };
            engine.Failed += delegate(string error) { OnUi(delegate { audioFailure = error; UpdateView(); }); };
            refresh.Interval = 100; refresh.Tick += delegate {
                if (WindowState != FormWindowState.Minimized) UpdateView();
                if (dirty && (DateTime.UtcNow - changedAt).TotalSeconds > 0.7) SaveSettings();
            };
            FormClosing += delegate { CommitInterval();closing = true;refresh.Stop();SaveSettings(); };
            initialized = true; SetVoiceOffText(); UpdateView(); refresh.Start();
        }
        Label CommandLabel(string text) { return new Label {Text=text,AccessibleName=text,Dock=DockStyle.Fill,TextAlign=ContentAlignment.MiddleCenter,Margin=Padding.Empty,ForeColor=Color.FromArgb(174,186,202)}; }
        void CommitInterval() {
            int value;if(!Int32.TryParse(interval.Text,NumberStyles.Integer,CultureInfo.InvariantCulture,out value))value=engine.Interval;
            value=Math.Max(0,Math.Min(60,value));interval.Text=value.ToString(CultureInfo.InvariantCulture);
            if(engine.Interval!=value){engine.SetInterval(value);MarkDirty();} UpdateView();
        }
        void AdjustInterval(int delta) {
            CommitInterval();int value=Math.Max(0,Math.Min(60,engine.Interval+delta));interval.Text=value.ToString(CultureInfo.InvariantCulture);CommitInterval();
        }
        protected override void Dispose(bool disposing) {
            if(disposing){closing=true;refresh.Stop();refresh.Dispose();if(voice!=null){voice.Dispose();voice=null;}engine.Dispose();voiceHelp.Dispose();}
            base.Dispose(disposing);
        }
        void StyleButton(Button button, bool primary) {
            button.FlatStyle = FlatStyle.Flat; button.FlatAppearance.BorderSize = primary ? 0 : 1;
            button.FlatAppearance.BorderColor = Color.FromArgb(67, 78, 94);
            button.BackColor = primary ? Color.FromArgb(171, 215, 192) : Color.FromArgb(35, 43, 55);
            button.ForeColor = primary ? Color.FromArgb(23, 38, 31) : ForeColor;
            button.Cursor = Cursors.Hand;
        }
        void OnUi(Action action) {
            if (closing || IsDisposed || !IsHandleCreated) return;
            try { BeginInvoke((MethodInvoker)delegate { if (!closing) action(); }); }
            catch (InvalidOperationException) { }
        }
        void SetVoiceOffText() {
            listen.Text = "Voice: off";listen.ForeColor=ForeColor;
            voiceHelp.SetToolTip(listen, "Uses your microphone locally. Listening continues while minimized.");
        }
        void ToggleVoice() {
            if (voice != null) { voice.Dispose(); voice = null; }
            if (!listen.Checked) { SetVoiceOffText(); return; }
            listen.Text = "Voice: starting...";listen.ForeColor=Color.FromArgb(23,38,31); listen.Refresh();
            var current = new OfflineVoice(); voice = current;
            current.Command += delegate(int command) {
                OnUi(delegate {
                    if (voice != current || !listen.Checked) return;
                    if (command > 0) engine.Start(); else engine.Stop();
                    listen.Text = "Voice: on";
                    UpdateView();
                });
            };
            current.Ended += delegate(string error) {
                OnUi(delegate {
                    if (voice != current) return;
                    listen.Checked = false; listen.Text = "Voice: retry";
                    voiceHelp.SetToolTip(listen, error);
                });
            };
            try {
                current.Start();
                listen.Text = "Voice: on";
            } catch (Exception) {
                listen.Checked = false;
                listen.Text = "Mic unavailable";
                voiceHelp.SetToolTip(listen, "Check your default microphone and Windows microphone access, then enable again.");
            }
        }
        public void UpdateView() {
            bool running = engine.Running;
            double remaining=engine.Remaining;
            if(ring.Interval!=engine.Interval || ring.Remaining!=remaining || ring.Running!=running) {
                ring.Interval=engine.Interval;ring.Remaining=remaining;ring.Running=running;
                // Invalidate only the painted band, never the number/buttons within it.
                using(var band=new Region(ring.ClientRectangle)){band.Exclude(ring.DisplayRectangle);ring.Invalidate(band,false);}
            }
            string glyph=running?"pause":"play";if(start.Glyph!=glyph){start.Glyph=glyph;start.Invalidate();}start.AccessibleName=running?"Pause metronome":"Start metronome";
            int pending;start.Enabled=engine.Interval>0 || (Int32.TryParse(interval.Text,NumberStyles.Integer,CultureInfo.InvariantCulture,out pending) && pending>0);
            voiceHelp.SetToolTip(start,engine.Interval==0?"Set an interval above zero to start.":running?"Pause":"Start");
            status.Text=audioFailure!=null?"Audio unavailable. Check your output device.":settingsFailure??"";
            volumeLabel.Text=volume.Value+"%";
        }
        void LoadSettings() {
            try {
                if (!File.Exists(settingsPath)) return;
                string[] values = File.ReadAllLines(settingsPath); int value;
                if (values.Length > 0 && Int32.TryParse(values[0], out value) && value >= 0 && value <= 60) interval.Text = value.ToString(CultureInfo.InvariantCulture);
                if (values.Length > 1 && Int32.TryParse(values[1], out value) && value >= 0 && value <= 500) volume.Value = value;
                if (values.Length > 2 && Int32.TryParse(values[2], out value) && value >= 0 && value < SoftBeat.Names.Length) sounds.SelectedIndex = value;
            } catch (IOException) { } catch (UnauthorizedAccessException) { }
        }
        void MarkDirty() { if (initialized) { dirty = true; changedAt = DateTime.UtcNow; } }
        internal void SaveSettings() {
            if (!initialized) return;
            dirty = false;
            try { File.WriteAllLines(settingsPath, new string[] { engine.Interval.ToString(CultureInfo.InvariantCulture), volume.Value.ToString(CultureInfo.InvariantCulture), sounds.SelectedIndex.ToString(CultureInfo.InvariantCulture) }); settingsFailure=null; }
            catch (IOException) { settingsFailure="Settings could not be saved in this folder."; }
            catch (UnauthorizedAccessException) { settingsFailure="Settings could not be saved in this folder."; }
        }
    }
    static class Program {
        [DllImport("user32.dll")] static extern bool SetForegroundWindow(IntPtr hwnd);
        [DllImport("user32.dll")] static extern bool ShowWindowAsync(IntPtr hwnd, int command);
        [STAThread] static void Main() {
            bool first;
            using (var mutex = new Mutex(true, "Local\\Gamernome", out first)) {
                if (!first) {
                    foreach (string name in new string[] { "Gamernome" })
                    foreach (var process in Process.GetProcessesByName(name)) {
                        if (process.Id != Process.GetCurrentProcess().Id && process.MainWindowHandle != IntPtr.Zero) {
                            ShowWindowAsync(process.MainWindowHandle, 9); SetForegroundWindow(process.MainWindowHandle); break;
                        }
                    }
                    return;
                }
                Application.EnableVisualStyles(); Application.SetCompatibleTextRenderingDefault(false);
                try { Application.Run(new MainWindow(Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "metronome-settings.txt"))); }
                catch (Exception ex) { MessageBox.Show("Gamernome could not start.\n\n" + ex.Message, "Gamernome", MessageBoxButtons.OK, MessageBoxIcon.Error); }
            }
        }
    }
}
