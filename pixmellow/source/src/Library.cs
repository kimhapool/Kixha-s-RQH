using System.Diagnostics;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using ImageMagick;
using Microsoft.VisualBasic.FileIO;
namespace Pixmellow;

sealed partial class MainWindow
{
    static readonly string[] extensions = "jpg jpeg jfif png gif bmp webp tif tiff ico avif heic heif jxl psd".Split(' ');
    static string listFile => Path.Combine(data, "folders.json");
    static string Id(string path) => Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(path.ToUpperInvariant())))[..24];
    static bool Supported(string path) => extensions.Contains(Path.GetExtension(path).TrimStart('.').ToLowerInvariant());
    static string Stamp(string path) => File.GetLastWriteTimeUtc(path).Ticks.ToString();
    record Entry(string Key, string Name, string Stamp, long Size);
    record Album(string Key, string Name, string Path, Entry[] Items);
    readonly Dictionary<string, string> files = new(), dirs = new();
    readonly Dictionary<string, Album> albums = new();
    readonly SemaphoreSlim io = new(1), thumbs = new(3), large = new(2);
    async Task Restore(string? path)
    {
        try
        {
            if (File.Exists(listFile)) foreach (var dir in JsonSerializer.Deserialize<string[]>(File.ReadAllText(listFile))!) dirs[Id(dir)] = dir;
        }
        catch { }
        if (path != null) await LoadFiles([path]);
        await RefreshFiles();
        if (waiting.Count > 0) await LoadFiles([waiting.Dequeue()]);
    }
    void Persist()
    {
        File.WriteAllText(listFile + ".tmp", JsonSerializer.Serialize(dirs.Values)); File.Move(listFile + ".tmp", listFile, true);
    }
    async Task RefreshFiles()
    {
        foreach (var dir in dirs.Values.ToArray())
        {
            try { if (Directory.Exists(dir)) await Scan(dir); }
            catch (Exception ex) when (ex is UnauthorizedAccessException or IOException) { Send(new { error = "폴더를 읽을 수 없습니다. " + Path.GetFileName(dir) }); }
        }
        Send(new { type = "restored" });
    }
    async Task Scan(string dir, string? target = null)
    {
        await io.WaitAsync();
        try
        {
            var album = await Task.Run(() =>
            {
                var folder = new DirectoryInfo(dir);
                var items = new List<Entry>();
                foreach (var f in folder.EnumerateFiles("*", new EnumerationOptions { IgnoreInaccessible = true, AttributesToSkip = FileAttributes.Hidden | FileAttributes.System }))
                {
                    try { if (Supported(f.Name)) items.Add(new(Id(f.FullName), f.Name, f.LastWriteTimeUtc.Ticks.ToString(), f.Length)); } catch (IOException) { }
                }
                var sort = System.Globalization.CultureInfo.CurrentCulture.CompareInfo;
                items.Sort((a, b) => sort.Compare(a.Name, b.Name, System.Globalization.CompareOptions.NumericOrdering | System.Globalization.CompareOptions.IgnoreCase));
                return new Album(Id(dir), folder.Name, dir, items.ToArray());
            });
            dirs[album.Key] = dir;
            if (albums.TryGetValue(album.Key, out var old)) foreach (var x in old.Items) files.Remove(x.Key);
            albums[album.Key] = album;
            foreach (var entry in album.Items) files[entry.Key] = Path.Combine(dir, entry.Name);
            Send(new { type = "album", album, target });
        }
        finally { io.Release(); }
    }
    async Task LoadFiles(string[] paths)
    {
        var valid = paths.Where(x => !string.IsNullOrWhiteSpace(x) && !x.Contains('\0')).Select(Path.GetFullPath).Where(x => Directory.Exists(x) || (File.Exists(x) && Supported(x))).ToArray();
        if (valid.Length == 0) throw new IOException("지원하는 사진이나 폴더를 선택하세요.");
        string Dir(string x) => Directory.Exists(x) ? x : Path.GetDirectoryName(x)!;
        foreach (var dir in valid.Select(Dir).Distinct(StringComparer.OrdinalIgnoreCase)) await Scan(dir, dir == Dir(valid[0]) ? Id(valid[0]) : null);
        Persist();
    }
    void Forget(string key)
    {
        if (albums.Remove(key, out var album)) foreach (var x in album.Items) files.Remove(x.Key);
        dirs.Remove(key); Persist(); Send(new { type = "removed", key });
    }
    async Task Pick(bool folder)
    {
        if (folder)
        {
            using var dlg = new FolderBrowserDialog { Description = "사진 폴더 열기", UseDescriptionForTitle = true };
            if (dlg.ShowDialog(this) == DialogResult.OK) await LoadFiles([dlg.SelectedPath]);
        }
        else
        {
            using var dlg = new OpenFileDialog { Title = "사진 열기", Filter = "사진|*." + string.Join(";*.", extensions), Multiselect = true };
            if (dlg.ShowDialog(this) == DialogResult.OK) await LoadFiles(dlg.FileNames);
        }
    }
    static MagickFormat Codec(string path) => Path.GetExtension(path).ToLowerInvariant() switch
    {
        ".jpg" or ".jpeg" or ".jfif" => MagickFormat.Jpeg,
        ".png" => MagickFormat.Png,
        ".gif" => MagickFormat.Gif,
        ".bmp" => MagickFormat.Bmp,
        ".tif" or ".tiff" => MagickFormat.Tiff,
        ".ico" => MagickFormat.Ico,
        ".webp" => MagickFormat.WebP,
        ".avif" => MagickFormat.Avif,
        ".heic" => MagickFormat.Heic,
        ".heif" => MagickFormat.Heif,
        ".jxl" => MagickFormat.Jxl,
        ".psd" => MagickFormat.Psd,
        _ => throw new InvalidDataException("지원하지 않는 파일입니다.")
    };
    static FileStream Input(string path) => new(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
    async Task<(Stream, string)> Photo(string id, bool thumb)
    {
        string path = files[id];
        string mime = Path.GetExtension(path).ToLowerInvariant() switch
        {
            ".jpg" or ".jpeg" or ".jfif" => "jpeg",
            ".png" => "png",
            ".gif" => "gif",
            ".webp" => "webp",
            ".avif" => "avif",
            ".bmp" => "bmp",
            ".ico" => "x-icon",
            _ => ""
        };
        if (!thumb && mime != "") return (Input(path), "image/" + mime);
        var gate = thumb ? thumbs : large;
        await gate.WaitAsync();
        try
        {
            return await Task.Run<(Stream, string)>(() =>
            {
                using var stream = Input(path);
                var settings = new MagickReadSettings { Format = Codec(path), FrameIndex = 0, FrameCount = 1 };
                if (thumb) settings.SetDefine(MagickFormat.Jpeg, "size", "256x256");
                using var img = new MagickImage(stream, settings);
                img.AutoOrient();
                if (thumb) img.Thumbnail(192, 144);
                img.ColorSpace = ColorSpace.sRGB; img.Strip(); img.Quality = 85;
                return (new MemoryStream(img.ToByteArray(thumb ? MagickFormat.WebP : MagickFormat.Png)), thumb ? "image/webp" : "image/png");
            });
        }
        finally { gate.Release(); }
    }
    async Task<object> Details(string key)
    {
        var path = files[key];
        return await Task.Run<object>(() =>
        {
            using var stream = Input(path); using var metadata = new MagickImageCollection();
            metadata.Ping(stream, new MagickReadSettings { Format = Codec(path), FrameCount = 2 }); var img = metadata[0];
            var exif = img.GetExifProfile();
            var exposure = exif?.GetValue(ExifTag.ExposureTime)?.Value.ToDouble();
            var aperture = exif?.GetValue(ExifTag.FNumber)?.Value.ToDouble();
            string? date = exif?.GetValue(ExifTag.DateTimeOriginal)?.Value;
            bool shot = DateTime.TryParseExact(date, "yyyy:MM:dd HH:mm:ss", null, System.Globalization.DateTimeStyles.None, out var time);
            if (!shot) time = File.GetLastWriteTime(path);
            return new
            {
                format = img.Format.ToString().ToUpperInvariant(),
                color = img.ColorSpace.ToString(),
                date = time.ToString("yyyy. M. d."),
                time = time.ToString("tt h:mm", new System.Globalization.CultureInfo("ko-KR")),
                shot,
                camera = exif?.GetValue(ExifTag.Model)?.Value,
                aperture = aperture is > 0 ? $"f/{aperture:0.#}" : null,
                shutter = exposure is > 0 and < 1 ? $"1/{Math.Round(1 / exposure.Value)}초" : exposure > 0 ? $"{exposure:0.###}초" : null,
                iso = exif?.GetValue(ExifTag.ISOSpeedRatings)?.Value.FirstOrDefault()
            };
        });
    }
    string Share(string key, string how)
    {
        var path = files[key];
        switch (how)
        {
            case "reveal": Process.Start("explorer.exe", "/select,\"" + path + "\""); return "";
            case "windows": StartShare(path); return "";
            case "path": Clipboard.SetText(path); return "경로를 복사했습니다";
            case "print": Process.Start(new ProcessStartInfo(path) { UseShellExecute = true, Verb = "print" }); return "";
            default: Clipboard.SetFileDropList(new() { path }); return "파일을 복사했습니다";
        }
    }
    readonly Dictionary<string, (string file, string backup)> deleted = new();
    async Task<string> Trash(string id)
    {
        string file = files[id];
        if (!albums[Id(Path.GetDirectoryName(file)!)].Items.Any(x => x.Key == id && x.Stamp == Stamp(file)))
            throw new IOException("파일이 변경되었습니다. 새로 고침 후 다시 시도하세요.");
        if (new DriveInfo(Path.GetPathRoot(file)!).DriveType != DriveType.Fixed) throw new IOException("휴지통을 사용할 수 없는 드라이브입니다.");
        string backup = Path.Combine(Directory.CreateDirectory(Path.Combine(data, "Undo")).FullName, Guid.NewGuid().ToString("N"));
        await Task.Run(() =>
        {
            File.Copy(file, backup);
            try { FileSystem.DeleteFile(file, UIOption.OnlyErrorDialogs, RecycleOption.SendToRecycleBin, UICancelOption.ThrowException); }
            catch { File.Delete(backup); throw; }
        });
        deleted[id] = (file, backup); await Scan(Path.GetDirectoryName(file)!); return id;
    }
    async Task Recover(string id)
    {
        var x = deleted[id];
        await Task.Run(() => { File.Copy(x.backup, x.file, false); File.Delete(x.backup); });
        deleted.Remove(id); await Scan(Path.GetDirectoryName(x.file)!, id);
    }
    protected override void OnFormClosed(FormClosedEventArgs e)
    {
        foreach (var x in deleted.Values) try { File.Delete(x.backup); } catch { }
        base.OnFormClosed(e);
    }
    async Task<string?> SavePhoto(string id, string encoded, string stamp, bool copy)
    {
        if (saving || !editing) return null;
        saving = true;
        try
        {
            var file = files[id]; var dst = file;
            if (copy)
            {
                using var dlg = new SaveFileDialog { FileName = Path.GetFileNameWithoutExtension(file) + " - 편집", InitialDirectory = Path.GetDirectoryName(file), Title = "복사본으로 저장", Filter = "PNG|*.png|JPEG|*.jpg|WebP|*.webp|TIFF|*.tif|BMP|*.bmp", AddExtension = true, OverwritePrompt = true };
                if (dlg.ShowDialog(this) != DialogResult.OK) return null;
                dst = dlg.FileName;
                if (string.Equals(file, dst, StringComparison.OrdinalIgnoreCase)) throw new IOException("복사본은 다른 이름으로 저장하세요.");
            }
            var format = Path.GetExtension(dst).ToLowerInvariant() switch
            {
                ".png" => MagickFormat.Png,
                ".jpg" or ".jpeg" or ".jfif" => MagickFormat.Jpeg,
                ".webp" => MagickFormat.WebP,
                ".bmp" => MagickFormat.Bmp,
                ".tif" or ".tiff" => MagickFormat.Tiff,
                _ => throw new IOException("PNG, JPEG, WebP, TIFF, BMP로 저장할 수 있습니다.")
            };
            await Task.Run(() =>
            {
                string tmp = Path.Combine(Path.GetDirectoryName(dst)!, Guid.NewGuid() + ".tmp");
                try
                {
                    using var im = new MagickImage(Convert.FromBase64String(encoded), MagickFormat.Png);
                    if (!copy)
                    {
                        using var input = Input(file); using var frames = new MagickImageCollection();
                        frames.Ping(input, new MagickReadSettings { Format = Codec(file), FrameCount = 2 });
                        if (frames.Count != 1) throw new IOException("여러 프레임이 있는 사진은 복사본으로 저장하세요.");
                        var src = frames[0];
                        var exif = src.GetExifProfile();
                        if (exif != null)
                        {
                            exif.SetValue(ExifTag.Orientation, (ushort)1); exif.RemoveThumbnail(); im.SetProfile(exif);
                        }
                    }
                    // PNG quality selects lossless compression effort, not visual detail.
                    im.Quality = format switch { MagickFormat.Jpeg => 98U, MagickFormat.Png => 45U, _ => 95U };
                    if (format == MagickFormat.WebP) im.Settings.SetDefine(MagickFormat.WebP, "lossless", "true");
                    if (format is MagickFormat.Jpeg or MagickFormat.Bmp) { im.BackgroundColor = MagickColors.White; im.Alpha(AlphaAction.Remove); }
                    im.Write(tmp, format);
                    var verify = new MagickImageInfo(tmp);
                    if (verify.Width != im.Width || verify.Height != im.Height) throw new IOException("저장 결과를 확인할 수 없습니다.");
                    if (!copy && Stamp(file) != stamp) throw new IOException("원본이 변경되었습니다. 복사본으로 저장하세요.");
                    if (File.Exists(dst)) File.Replace(tmp, dst, null); else File.Move(tmp, dst);
                }
                finally { if (File.Exists(tmp)) File.Delete(tmp); }
            });
            await Scan(Path.GetDirectoryName(dst)!, Id(dst)); Persist(); return Id(dst);
        }
        finally { saving = false; }
    }
}
