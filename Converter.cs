using System;
using System.IO;
using System.Text;
using System.Text.RegularExpressions;
using System.Diagnostics;
using System.Threading;
using System.Threading.Tasks;
using System.Globalization;

namespace CydConverter {
    public sealed class ConversionResult {
        public string Video, Sidecar, Index, Audio;
        public long Frames, Bytes;
    }
    public static class Converter {
        public const int FrameLimit = 65536;
        public const long Fat32Limit = 4294967295L;
        // Windows command-line quoting, including trailing backslashes and embedded quotes.
        public static string Quote(string s) {
            return "\"" + Regex.Replace(s, "(\\\\*)\"|(\\\\+)$", m =>
                m.Groups[1].Success ? m.Groups[1].Value + m.Groups[1].Value + "\\\"" :
                m.Groups[2].Value + m.Groups[2].Value) + "\"";
        }
        public static string FindFfmpeg() {
            string saved = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "CYD Converter", "ffmpeg.txt");
            if (File.Exists(saved)) { try { string p = File.ReadAllText(saved).Trim(); if (File.Exists(p)) return p; } catch {} }
            string local = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "ffmpeg.exe");
            if (File.Exists(local)) return local;
            foreach (string p in (Environment.GetEnvironmentVariable("PATH") ?? "").Split(';')) {
                try { string candidate = Path.Combine(p.Trim('"'), "ffmpeg.exe"); if (File.Exists(candidate)) return Path.GetFullPath(candidate); } catch {}
            }
            string root = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Microsoft", "WinGet", "Packages");
            try { if (Directory.Exists(root)) foreach (string d in Directory.GetDirectories(root, "Gyan.FFmpeg*"))
                foreach (string exe in Directory.GetFiles(d, "ffmpeg.exe", SearchOption.AllDirectories)) return exe; } catch {}
            return null;
        }
        public static void RememberFfmpeg(string exe) {
            string dir = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "CYD Converter");
            Directory.CreateDirectory(dir); File.WriteAllText(Path.Combine(dir, "ffmpeg.txt"), exe);
        }
        public static long Validate(string path, CancellationToken token, Action<int,string> update, BinaryWriter index = null) {
            long count = 0;
            using (var file = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read, 65536)) {
                while (file.Position < file.Length) {
                    token.ThrowIfCancellationRequested();
                    long start = file.Position;
                    Func<int> take = () => {
                        if (file.Position - start >= FrameLimit) throw new InvalidDataException("A JPEG frame exceeds 64 KiB. Use the Smaller files preset.");
                        int v = file.ReadByte(); if (v < 0) throw new InvalidDataException("Truncated JPEG frame."); return v;
                    };
                    if (take() != 255 || take() != 216) throw new InvalidDataException("Invalid MJPEG frame header.");
                    bool entropy = false;
                    while (true) {
                        int v = take();
                        if (entropy && v != 255) continue;
                        if (v != 255) throw new InvalidDataException("Invalid JPEG marker.");
                        do { v = take(); } while (v == 255);
                        if (entropy && (v == 0 || (v >= 208 && v <= 215))) continue;
                        if (entropy && v == 217) break;
                        if (v == 0 || v == 216 || v == 217 || (v >= 208 && v <= 215)) throw new InvalidDataException("Invalid JPEG marker.");
                        int length = (take() << 8) | take();
                        if (length < 2 || file.Position + length - 2 > file.Length || file.Position + length - 2 - start > FrameLimit)
                            throw new InvalidDataException("Invalid or oversized JPEG segment.");
                        file.Seek(length - 2, SeekOrigin.Current); entropy = v == 218;
                    }
                    if (index != null) index.Write(checked((uint)start));
                    count++;
                    if (count % 120 == 0 && update != null) update(90 + (int)(9 * file.Position / file.Length), "Checking " + count.ToString("N0") + " frames");
                }
            }
            if (count == 0) throw new InvalidDataException("No video frames produced.");
            return count;
        }
        public static ConversionResult Run(string ffmpeg, string source, string destination, int fps, int quality, CancellationToken token, Action<int,string> update, bool fullSize = true, bool includeAudio = false) {
            if (!File.Exists(ffmpeg)) throw new FileNotFoundException("FFmpeg not found. Choose an existing ffmpeg.exe or install it.");
            if (!File.Exists(source)) throw new FileNotFoundException("Choose an existing video file.");
            if (fps != 15 && fps != 24) throw new ArgumentException("Unsupported FPS.");
            if (quality < 5 || quality > 15) throw new ArgumentException("Unsupported quality.");
            destination = Path.GetFullPath(destination);
            if (!destination.EndsWith(".mjpeg", StringComparison.OrdinalIgnoreCase)) throw new ArgumentException("Output must end in .mjpeg.");
            string sidecar = Path.ChangeExtension(destination, ".fps");
            string indexPath = Path.ChangeExtension(destination, ".idx");
            string audioPath = Path.ChangeExtension(destination, ".audio.pcm");
            if (File.Exists(destination) || File.Exists(sidecar) || File.Exists(indexPath) || File.Exists(audioPath)) throw new IOException("That output name already exists. Choose a different name.");
            string folder = Path.GetDirectoryName(destination);
            Directory.CreateDirectory(folder);
            string stage = Path.Combine(folder, ".cyd-" + Guid.NewGuid().ToString("N") + ".partial");
            string stageFps = stage + ".fps";
            string stageIndex = stage + ".idx";
            string stageAudio = stage + ".audio.pcm";
            bool ownsVideo = false, ownsFps = false, ownsIndex = false, ownsAudio = false, committed = false;
            try {
                token.ThrowIfCancellationRequested();
                if (update != null) update(-1, "Reading video...");
                int large = fullSize ? 480 : 320, small = fullSize ? 320 : 240;
                string w = "if(gte(dar,1)," + large + "," + small + ")";
                string h = "if(gte(dar,1)," + small + "," + large + ")";
                string filter = "fps=" + fps + (includeAudio?":start_time=0":"") + ",scale=w='max(2,trunc(min(" + w + "," + h + "*dar)/2+0.000001)*2)':h='max(2,trunc(min(" + h + "," + w + "/dar)/2+0.000001)*2)',setsar=1";
                var args = "-hide_banner -nostdin -loglevel info -nostats -progress pipe:1 -i " + Quote(source) +
                    " -map 0:v:0 -an -sn -dn -vf " + Quote(filter) +
                    " -c:v mjpeg -threads 1 -pix_fmt yuvj420p -q:v " + quality + " -f mjpeg " + Quote(stage);
                var errorTail = new StringBuilder();
                double duration = 0; bool hasAudio = false;
                object sync = new object();
                using (var proc = new Process()) {
                    proc.StartInfo = new ProcessStartInfo(ffmpeg, args) { UseShellExecute = false, RedirectStandardOutput = true, RedirectStandardError = true, CreateNoWindow = true };
                    proc.ErrorDataReceived += (sender, e) => {
                        if (e.Data == null) return;
                        lock(sync) {
                            if (e.Data.Contains("Audio:")) hasAudio = true;
                            var match = Regex.Match(e.Data, @"Duration:\s*(\d+):(\d+):(\d+(?:\.\d+)?)");
                            if (match.Success && duration == 0) duration = 3600 * int.Parse(match.Groups[1].Value) + 60 * int.Parse(match.Groups[2].Value) + double.Parse(match.Groups[3].Value, CultureInfo.InvariantCulture);
                            errorTail.AppendLine(e.Data);
                            if (errorTail.Length > 7000) errorTail.Remove(0, errorTail.Length - 7000);
                        }
                    };
                    proc.Start();
                    proc.BeginErrorReadLine();
                    using (token.Register(() => { try { if (!proc.HasExited) proc.Kill(); } catch {} })) {
                        string line;
                        while ((line = proc.StandardOutput.ReadLine()) != null) {
                            if (line.StartsWith("out_time_us=")) {
                                long us; double total;
                                lock(sync) total = duration;
                                if (long.TryParse(line.Substring(12), out us) && us >= 0) {
                                    int percent = total > 0 ? (int)Math.Min(89, us / 1000000.0 * 90 / total) : -1;
                                    if (update != null) update(percent, "Converting  " + TimeSpan.FromSeconds(us / 1000000.0).ToString(@"hh\:mm\:ss"));
                                }
                            }
                        }
                        proc.WaitForExit(); token.ThrowIfCancellationRequested();
                        if (proc.ExitCode != 0) { string detail; lock(sync) detail = errorTail.ToString(); throw new IOException("FFmpeg could not convert this video.\n\n" + detail); }
                    }
                }
                if (!File.Exists(stage)) throw new IOException("Conversion did not create a file.");
                long bytes = new FileInfo(stage).Length;
                if (bytes > Fat32Limit) throw new IOException("The converted video is larger than FAT32's 4 GB file limit. Use smaller files or split the source.");
                if (update != null) update(90, "Checking compatibility...");
                long frames;
                using (var index = new BinaryWriter(new FileStream(stageIndex, FileMode.CreateNew))) {
                    index.Write(Encoding.ASCII.GetBytes("CYI1"));
                    index.Write(checked((uint)bytes)); index.Write((uint)fps); index.Write(0u);
                    frames = Validate(stage, token, update, index);
                    index.BaseStream.Seek(12, SeekOrigin.Begin); index.Write(checked((uint)frames));
                }
                token.ThrowIfCancellationRequested();
                if(includeAudio && hasAudio){
                    if(update != null) update(94, "Converting Bluetooth audio...");
                    double seconds = (double)frames / fps;
                    long audioBytes = checked((long)Math.Round(seconds * 44100) * 4);
                    if(audioBytes > Fat32Limit) throw new IOException("Audio exceeds the FAT32 file limit.");
                    string audioArgs = "-hide_banner -nostdin -loglevel error -i " + Quote(source) +
                       " -map 0:a:0 -vn -af aresample=44100:async=1:first_pts=0,apad -t " +
                       seconds.ToString("F9",CultureInfo.InvariantCulture) + " -ac 2 -ar 44100 -f s16le " + Quote(stageAudio);
                    RunAudio(ffmpeg,audioArgs,token);
                    using(var stream = new FileStream(stageAudio,FileMode.Open,FileAccess.Write)) stream.SetLength(audioBytes);
                }
                File.WriteAllText(stageFps, fps.ToString(CultureInfo.InvariantCulture) + "\n", Encoding.ASCII);
                File.Move(stage, destination); ownsVideo = true;
                File.Move(stageFps, sidecar); ownsFps = true;
                File.Move(stageIndex, indexPath); ownsIndex = true;
                if(File.Exists(stageAudio)){File.Move(stageAudio,audioPath);ownsAudio=true;}
                committed = true;
                if (update != null) update(100, "Ready for your CYD");
                return new ConversionResult { Video = destination, Sidecar = sidecar, Index = indexPath, Audio = ownsAudio ? audioPath : null, Frames = frames, Bytes = bytes };
            } finally {
                TryDelete(stage); TryDelete(stageFps); TryDelete(stageIndex); TryDelete(stageAudio);
                if (!committed) { if (ownsVideo) TryDelete(destination); if (ownsFps) TryDelete(sidecar); if (ownsIndex) TryDelete(indexPath); if(ownsAudio) TryDelete(audioPath); }
            }
        }
        static void RunAudio(string ffmpeg,string args,CancellationToken token) {
            using(var proc=new Process()) {
                proc.StartInfo=new ProcessStartInfo(ffmpeg,args){UseShellExecute=false,RedirectStandardError=true,CreateNoWindow=true};
                proc.Start();
                using(token.Register(()=>{try{if(!proc.HasExited)proc.Kill();}catch{}})){
                    string error=proc.StandardError.ReadToEnd();proc.WaitForExit();token.ThrowIfCancellationRequested();
                    if(proc.ExitCode!=0)throw new IOException("Audio conversion failed: "+error);
                }
            }
        }
        public static string Music(string ffmpeg,string source,string target,CancellationToken token) {
            if(File.Exists(target))throw new IOException("Output already exists.");
            Directory.CreateDirectory(Path.GetDirectoryName(target));
            string stage=Path.Combine(Path.GetDirectoryName(target),".cyd-"+Guid.NewGuid().ToString("N")+".wav");
            try {
                RunAudio(ffmpeg,"-hide_banner -nostdin -loglevel error -i "+Quote(source)+" -map 0:a:0 -vn -ac 2 -ar 44100 -c:a pcm_s16le "+Quote(stage),token);
                if(new FileInfo(stage).Length>Fat32Limit)throw new IOException("Audio exceeds FAT32 limit.");
                token.ThrowIfCancellationRequested();File.Move(stage,target);return target;
            } finally {TryDelete(stage);}
        }
        static void TryDelete(string path) { try { if (File.Exists(path)) File.Delete(path); } catch {} }
    }
}
