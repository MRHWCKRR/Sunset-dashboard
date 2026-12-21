using System;
using System.Drawing;
using System.Windows.Forms;
using System.IO;
using System.Diagnostics;
using System.Threading;
using System.Threading.Tasks;
using System.Text;

namespace CydConverter {
    static class Program {
        [STAThread]
        static int Main(string[] args) {
            if(args.Length==4&&args[0]=="--music"){try{Converter.Music(args[1],args[2],args[3],CancellationToken.None);return 0;}catch(Exception ex){File.WriteAllText(args[3]+".error.txt",ex.ToString());return 1;}}
            if ((args.Length >= 6 && args.Length <= 8) && args[0] == "--convert") {
                try { var result = Converter.Run(args[1], args[2], args[3], int.Parse(args[4]), int.Parse(args[5]), CancellationToken.None, null, args.Length == 6 || args[6] != "smooth", Array.IndexOf(args,"audio")>=0); return result.Frames > 0 ? 0 : 1; }
                catch (Exception ex) { File.WriteAllText(args[3] + ".error.txt", ex.ToString()); return 1; }
            }
            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);
            using (var form = new MainWindow()) {
                if (args.Length == 2 && args[0] == "--preview") {
                    form.Show();
                    Application.DoEvents();
                    using (var bitmap = new Bitmap(form.Width, form.Height)) { form.DrawToBitmap(bitmap, new Rectangle(0,0,bitmap.Width,bitmap.Height)); bitmap.Save(args[1]); }
                    return 0;
                }
                if (args.Length == 1 && File.Exists(args[0])) form.SelectVideo(args[0]);
                Application.Run(form);
            }
            return 0;
        }
    }

    sealed class MainWindow : Form {
        static readonly Color Back = Color.FromArgb(15,23,37), Surface = Color.FromArgb(23,34,53), Border = Color.FromArgb(45,60,82),
            Ink = Color.FromArgb(237,244,255), Muted = Color.FromArgb(156,174,196), Accent = Color.FromArgb(79,210,193), DarkAccent = Color.FromArgb(15,44,48);
        TextBox source, destination, filename;
        Label engine, status, detail, percent, presetHelp, dropText, outputFormat;
        Button browse, chooseFolder, chooseCard, chooseEngine, installEngine, convert, cancel, open;
        Button[] presetButtons;
        int presetIndex;
        CheckBox maximumSize, includeAudio, musicOnly;
        ProgressBar progress;
        Panel dropArea;
        string ffmpeg, lastFolder;
        CancellationTokenSource cts;
        bool busy;
        readonly int[] rates = {15, 15, 15, 24, 24}, qualities = {9, 13, 6, 9, 13};
        readonly string[] presetDescriptions = {
            "15 fps - Balanced quality and size",
            "15 fps - Smaller files for longer videos",
            "15 fps - Larger files and finer detail",
            "24 fps - Balanced quality; uncheck maximum size for Boost upscaling",
            "24 fps - More compression for faster reading and decoding; slightly lower detail"
        };
        public MainWindow() {
            Text = "CYD Media Converter";
            StartPosition = FormStartPosition.CenterScreen; ClientSize = new Size(860, 668);
            FormBorderStyle = FormBorderStyle.FixedSingle; MaximizeBox = false;
            BackColor = Back; ForeColor = Ink; Font = new Font("Segoe UI", 10f);
            AutoScaleMode = AutoScaleMode.Dpi;
            AllowDrop = true; DragEnter += DropEnter; DragDrop += DropFile;
            MakeLabel(this, "CYD Media Converter", 26, 19, 570, 42, 24, Ink, true);
            MakeLabel(this, "Prepare videos for your 4-inch CYD Media OS.", 29, 67, 660, 24, 11, Muted, false);

            var input = Card(26, 105, 808, 142);
            MakeLabel(input, "Video file", 16, 10, 200, 28, 12, Ink, true);
            dropArea = new Panel { Location = new Point(16,42), Size = new Size(776,46), BackColor = Back, AllowDrop = true };
            input.Controls.Add(dropArea); dropArea.Paint += (s,e) => { using(var pen = new Pen(Border)) { pen.DashStyle = System.Drawing.Drawing2D.DashStyle.Dash; e.Graphics.DrawRectangle(pen, 0,0,dropArea.Width-1,dropArea.Height-1); }};
            dropArea.DragEnter += DropEnter; dropArea.DragDrop += DropFile;
            dropText = MakeLabel(dropArea, "Drop an MP4, MOV, MKV or other video here", 12, 10, 640, 26, 10, Muted, false); dropText.AllowDrop = true; dropText.DragEnter += DropEnter; dropText.DragDrop += DropFile;
            browse = MakeButton(dropArea, "Browse…", 655, 7, 112, 32, false);
            browse.Click += (s,e) => { using (var dialog = new OpenFileDialog { Filter = "Media files|*.mp3;*.wav;*.flac;*.m4a;*.aac;*.mp4;*.mov;*.mkv;*.avi;*.webm;*.m4v;*.wmv;*.mpeg;*.mpg;*.ts|All files|*.*", CheckFileExists = true }) if (dialog.ShowDialog(this) == DialogResult.OK) SelectVideo(dialog.FileName); };
            source = MakeText(input, 16, 98, 776, true);

            var output = Card(26, 258, 808, 154);
            MakeLabel(output, "Save to", 16, 10, 250, 28, 12, Ink, true);
            destination = MakeText(output, 16, 43, 494, false);
            destination.Text = Environment.GetFolderPath(Environment.SpecialFolder.MyVideos);
            chooseFolder = MakeButton(output, "Choose folder", 520, 42, 126, 34, false);
            chooseCard = MakeButton(output, "SD card…", 656, 42, 136, 34, false);
            chooseFolder.Click += (s,e) => PickFolder(false);
            chooseCard.Click += (s,e) => PickFolder(true);
            MakeLabel(output, "Output name", 16, 82, 170, 20, 9, Muted, false);
            filename = MakeText(output, 16, 104, 555, false);
            filename.Text = "video";
            outputFormat=MakeLabel(output, "MJPEG + index + audio", 585, 106, 200, 24, 10, Accent, true);

            var options = Card(26, 423, 808, 97);
            MakeLabel(options, "Playback preset", 16, 10, 220, 25, 12, Ink, true);
            maximumSize = new CheckBox { Text = "Maximum screen size", Checked = true, Location = new Point(550,12), Size = new Size(240,24), ForeColor = Ink, BackColor = Surface };
            options.Controls.Add(maximumSize);
            includeAudio=new CheckBox {Text="Bluetooth audio",Checked=true,Location=new Point(230,12),Size=new Size(150,24),ForeColor=Ink,BackColor=Surface};
            musicOnly=new CheckBox {Text="Music only",Location=new Point(395,12),Size=new Size(140,24),ForeColor=Ink,BackColor=Surface};
            options.Controls.Add(includeAudio);options.Controls.Add(musicOnly);
            musicOnly.CheckedChanged+=(s,e)=>{includeAudio.Enabled=!musicOnly.Checked;maximumSize.Enabled=!musicOnly.Checked;outputFormat.Text=musicOnly.Checked?".wav (stereo PCM)":includeAudio.Checked?"MJPEG + index + audio":"MJPEG + index";};
            includeAudio.CheckedChanged+=(s,e)=>{if(!musicOnly.Checked)outputFormat.Text=includeAudio.Checked?"MJPEG + index + audio":"MJPEG + index";};
            presetButtons = new Button[5];
            string[] names = {"Balanced", "Smaller files", "Higher quality", "24 fps", "Fast 24 fps"};
            for (int i = 0; i < presetButtons.Length; i++) {
                int selected = i;
                presetButtons[i] = MakeButton(options,names[i],16 + 157*i,39,149,29,false);
                presetButtons[i].Click += (s,e) => SelectPreset(selected);
            }
            presetHelp = MakeLabel(options, "", 16,70,776,22,9,Muted,false);
            SelectPreset(3);

            engine = MakeLabel(this, "", 28, 530, 390, 26, 9, Muted, false);
            chooseEngine = MakeButton(this, "Locate FFmpeg", 472, 528, 142,32,false);
            installEngine = MakeButton(this, "Get FFmpeg", 625, 528, 209,32,false);
            chooseEngine.Click += (s,e) => {
                using (var d = new OpenFileDialog { Filter = "FFmpeg executable|ffmpeg.exe", CheckFileExists = true }) if (d.ShowDialog(this) == DialogResult.OK) {
                    ffmpeg = d.FileName; try { Converter.RememberFfmpeg(ffmpeg); } catch {} RefreshEngine();
                }
            };
            installEngine.Click += (s,e) => {
                RefreshEngine();
                if (ffmpeg != null && File.Exists(ffmpeg)) return;
                var answer = MessageBox.Show(this, "Install FFmpeg using Windows Package Manager?\n\nYes: open the installer terminal.\nNo: open the download website.\nCancel: do nothing.", "Get FFmpeg", MessageBoxButtons.YesNoCancel, MessageBoxIcon.Question); if (answer == DialogResult.Yes) {
                    try { Process.Start(new ProcessStartInfo("cmd.exe", "/k winget install --exact --id Gyan.FFmpeg.Essentials") { UseShellExecute = true }); } catch (Exception ex) { MessageBox.Show(this, ex.Message); }
                    RefreshEngine(); installEngine.Text = "Refresh FFmpeg";
                } else if (answer == DialogResult.No) {
                    try { Process.Start(new ProcessStartInfo("https://www.gyan.dev/ffmpeg/builds/") { UseShellExecute = true }); } catch {}
                }
            };
            status = MakeLabel(this, "Ready to convert", 28, 573, 615, 24, 11, Ink, true);
            percent = MakeLabel(this, "", 720, 573, 112, 24, 10, Accent, true); percent.TextAlign = ContentAlignment.MiddleRight;
            progress = new ProgressBar { Location = new Point(28, 601), Size = new Size(804, 9), Style = ProgressBarStyle.Continuous }; Controls.Add(progress);
            detail = MakeLabel(this, "MJPEG + seek index + optional Bluetooth audio.", 28, 621, 485, 30, 9, Muted, false);
            open = MakeButton(this, "Open output", 516, 620, 108, 36, false); open.Enabled = false;
            cancel = MakeButton(this, "Cancel", 633, 620, 86, 36, false); cancel.Enabled = false;
            convert = MakeButton(this, "Convert", 728, 620, 106, 36, true);
            convert.Click += async (s,e) => await StartConvert();
            cancel.Click += (s,e) => { if(cts != null) { status.Text = "Cancelling…"; cancel.Enabled = false; cts.Cancel(); } };
            open.Click += (s,e) => { if (lastFolder != null && Directory.Exists(lastFolder)) Process.Start(new ProcessStartInfo("explorer.exe", Converter.Quote(lastFolder)) { UseShellExecute = true }); };
            source.TabStop = false;
            FormClosing += (s,e) => { if (busy) { e.Cancel = true; if (cts != null) cts.Cancel(); status.Text = "Cancelling; close after cleanup."; }};
            Activated += (s,e) => { if (!busy && (ffmpeg == null || !File.Exists(ffmpeg))) RefreshEngine(); };
            RefreshEngine();
        }
        Panel Card(int x,int y,int w,int h) {
            var p = new Panel { Location = new Point(x,y), Size = new Size(w,h), BackColor = Surface };
            p.Paint += (s,e) => { using(var pen = new Pen(Border)) e.Graphics.DrawRectangle(pen,0,0,p.Width-1,p.Height-1); };
            Controls.Add(p); return p;
        }
        Label MakeLabel(Control p,string text,int x,int y,int w,int h,float size,Color color,bool bold) {
            var l = new Label { Text=text, Location=new Point(x,y),Size=new Size(w,h),Font=new Font("Segoe UI",size,bold?FontStyle.Bold:FontStyle.Regular),ForeColor=color,BackColor=Color.Transparent,TextAlign=ContentAlignment.MiddleLeft,AutoEllipsis=true };
            p.Controls.Add(l); return l;
        }
        TextBox MakeText(Control p,int x,int y,int w,bool readOnly) {
            var t = new TextBox { Location=new Point(x,y), Size=new Size(w,28),Font=new Font("Segoe UI",11),BackColor=Back,ForeColor=Ink,BorderStyle=BorderStyle.FixedSingle,ReadOnly=readOnly };
            p.Controls.Add(t); return t;
        }
        Button MakeButton(Control p,string text,int x,int y,int w,int h,bool primary) {
            var b = new Button { Text=text, Location=new Point(x,y),Size=new Size(w,h),FlatStyle=FlatStyle.Flat,BackColor=primary?Accent:Surface,ForeColor=primary?DarkAccent:Ink,Font=new Font("Segoe UI",10,primary?FontStyle.Bold:FontStyle.Regular),Cursor=Cursors.Hand };
            b.FlatAppearance.BorderSize=primary?0:1; b.FlatAppearance.BorderColor=Border; p.Controls.Add(b); return b;
        }
        void DropEnter(object s,DragEventArgs e) { e.Effect = !busy && e.Data.GetDataPresent(DataFormats.FileDrop) ? DragDropEffects.Copy : DragDropEffects.None; }
        void DropFile(object s,DragEventArgs e) { if(!busy) { var files = (string[])e.Data.GetData(DataFormats.FileDrop); if(files != null && files.Length>0) SelectVideo(files[0]); }}
        public void SelectVideo(string path) {
            if (!File.Exists(path)) return;
            source.Text = Path.GetFullPath(path); filename.Text = Path.GetFileNameWithoutExtension(path); dropText.Text = Path.GetFileName(path);
        }
        void PickFolder(bool card) {
            using (var d = new FolderBrowserDialog { Description = card ? "Select your microSD card root. The app will create a videos folder." : "Choose where to save the converted video", ShowNewFolderButton = !card }) {
                if (Directory.Exists(destination.Text) && !card) d.SelectedPath = destination.Text;
                if (d.ShowDialog(this) == DialogResult.OK) {
                    string folder = d.SelectedPath;
                    destination.Text = card && !string.Equals(new DirectoryInfo(folder).Name, musicOnly.Checked?"music":"videos", StringComparison.OrdinalIgnoreCase) ? Path.Combine(folder, musicOnly.Checked?"music":"videos") : folder;
                }
            }
        }
        void RefreshEngine() {
            if (ffmpeg == null || !File.Exists(ffmpeg)) ffmpeg = Converter.FindFfmpeg();
            bool ready = ffmpeg != null && File.Exists(ffmpeg);
            engine.Text = ready ? "✓ FFmpeg ready" : "FFmpeg required for conversion";
            engine.ForeColor = ready ? Accent : Muted;
            installEngine.Text = ready ? "FFmpeg installed" : "Get FFmpeg / Refresh";
            installEngine.Enabled = !busy && !ready;
            convert.Enabled = !busy;
        }
        void SelectPreset(int index) {
            presetIndex = index;
            for (int i = 0; i < presetButtons.Length; i++) {
                presetButtons[i].BackColor = i == index ? Accent : Back;
                presetButtons[i].ForeColor = i == index ? DarkAccent : Ink;
            }
            presetHelp.Text = presetDescriptions[index];
        }
        void SetBusy(bool value) {
            busy = value;
            foreach(Control c in new Control[] {browse, destination, filename, chooseFolder, chooseCard, chooseEngine, installEngine, convert}) c.Enabled = !value;
            foreach (Button b in presetButtons) b.Enabled = !value;
            maximumSize.Enabled = !value && !musicOnly.Checked;includeAudio.Enabled=!value&&!musicOnly.Checked;musicOnly.Enabled=!value;
            if (!value) RefreshEngine();
            cancel.Enabled = value;
            open.Enabled = !value && lastFolder != null;
        }
        void UpdateProgress(int p,string message) {
            if(IsDisposed || !IsHandleCreated) return;
            BeginInvoke((Action)(() => {
                if(!busy) return;
                status.Text = message;
                progress.Style = p < 0 ? ProgressBarStyle.Marquee : ProgressBarStyle.Continuous;
                if(p >= 0) progress.Value = Math.Max(0,Math.Min(100,p));
                percent.Text = p < 0 ? "" : p + "%";
            }));
        }
        async Task StartConvert() {
            if (busy) return;
            RefreshEngine();
            if (ffmpeg == null || !File.Exists(ffmpeg)) { MessageBox.Show(this, "Install FFmpeg or locate ffmpeg.exe first.", "FFmpeg required"); return; }
            if (!File.Exists(source.Text)) { MessageBox.Show(this,"Choose a video first."); return; }
            string name = filename.Text.Trim();
            if (name.EndsWith(".mjpeg",StringComparison.OrdinalIgnoreCase)) name = name.Substring(0,name.Length-6);
            if(musicOnly.Checked&&name.EndsWith(".wav",StringComparison.OrdinalIgnoreCase))name=name.Substring(0,name.Length-4);
            if (string.IsNullOrWhiteSpace(name) || name.IndexOfAny(Path.GetInvalidFileNameChars()) >= 0 || name.EndsWith(".") || Path.GetFileName(name) != name || name == "." || name == ".." || string.IsNullOrWhiteSpace(destination.Text)) { MessageBox.Show(this,"Enter a valid output name and folder."); return; }
            string target;
            try { target = Path.Combine(Path.GetFullPath(destination.Text),name + (musicOnly.Checked?".wav":".mjpeg")); }
            catch (Exception ex) { MessageBox.Show(this,ex.Message); return; }
            string inputPath = source.Text, executable = ffmpeg;
            int fps = rates[presetIndex], quality = qualities[presetIndex];
            bool fullSize = maximumSize.Checked, withAudio=includeAudio.Checked, music=musicOnly.Checked;
            cts = new CancellationTokenSource(); var token = cts.Token;
            SetBusy(true); detail.Text = "Converting silently for your CYD…"; progress.Value = 0;
            try {
                if(music){
                    await Task.Run(()=>Converter.Music(executable,inputPath,target,token));
                    lastFolder=Path.GetDirectoryName(target);status.Text="Music conversion complete";detail.Text="Copy WAV to /music on your SD card.";progress.Value=100;percent.Text="100%";return;
                }
                var result = await Task.Run(() => Converter.Run(executable,inputPath,target,fps,quality,token,UpdateProgress,fullSize,withAudio));
                lastFolder = Path.GetDirectoryName(result.Video);
                status.Text = "Conversion complete"; progress.Style = ProgressBarStyle.Continuous; progress.Value=100; percent.Text="100%";
                detail.Text = string.Format("{0:N0} frames  •  {1:N1} MB  •  {2} files saved",result.Frames,result.Bytes/1000000.0,result.Audio==null?3:4);
            } catch (OperationCanceledException) { status.Text="Conversion cancelled"; detail.Text="No incomplete video was kept."; progress.Style=ProgressBarStyle.Continuous; progress.Value=0; percent.Text=""; }
            catch (Exception ex) { status.Text="Conversion failed"; detail.Text="Check the error and try again."; progress.Style=ProgressBarStyle.Continuous; progress.Value=0; percent.Text=""; MessageBox.Show(this,ex.Message,"Conversion failed",MessageBoxButtons.OK,MessageBoxIcon.Error); }
            finally { cts.Dispose(); cts=null; SetBusy(false); }
        }
    }
}

