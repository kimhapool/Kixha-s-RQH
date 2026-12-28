using System.Diagnostics;
using System.IO.Pipes;
using System.Runtime.InteropServices;
using System.Text.Json;
using Microsoft.Web.WebView2.Core;
using Microsoft.Web.WebView2.WinForms;
using ImageMagick;

namespace Pixmellow;

static class Program
{
    internal static readonly string id = "Pixmellow." + System.Security.Principal.WindowsIdentity.GetCurrent().User!.Value
#if DEBUG
    + ".Debug"
#endif
    ;
    [STAThread]
    static void Main(string[] args)
    {
        ApplicationConfiguration.Initialize();
        using var mutex = new Mutex(true, @"Local\" + id, out bool first);
        if (!first)
        {
            try
            {
                using var pipe = new NamedPipeClientStream(".", id, PipeDirection.Out);
                pipe.Connect(5000); using var writer = new BinaryWriter(pipe); writer.Write(args.FirstOrDefault() ?? "");
            }
            catch { MessageBox.Show("실행 중인 Pixmellow가 응답하지 않습니다."); }
            return;
        }
        ResourceLimits.Memory = 512UL * 1024 * 1024; ResourceLimits.Disk = 2UL * 1024 * 1024 * 1024;
        Application.Run(new MainWindow(args.FirstOrDefault()));
    }
}

sealed partial class MainWindow : Form
{
    readonly WebView2 view = new() { Dock = DockStyle.Fill, DefaultBackgroundColor = Color.Transparent, AllowExternalDrop = true };
    CoreWebView2 Web => view.CoreWebView2;
    static readonly JsonSerializerOptions json = new(JsonSerializerDefaults.Web);
    static readonly string data = Directory.CreateDirectory(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Kixha",
#if DEBUG
    Environment.GetEnvironmentVariable("PIXMELLOW_TEST_ROOT") is string root && Path.IsPathFullyQualified(root)
        ? Path.Combine(root, "profile") : "PixmellowQA"
#else
    "Pixmellow"
#endif
    )).FullName;
    const string origin = "https://pixmellow.local/";
    bool ready, editing, saving, full, closing, overlay, acrylic;
    FormWindowState before;
    Rectangle bounds;
    string? startup;
    readonly Queue<string> waiting = new();
    static Stream OpenResource(string path) => typeof(MainWindow).Assembly.GetManifestResourceStream("Pixmellow.ui." + path) ?? throw new FileNotFoundException(path);
    static string Resource(string path) { using var reader = new StreamReader(OpenResource(path)); return reader.ReadToEnd(); }
    void Send(object msg) { if (!IsDisposed && ready) Web.PostWebMessageAsJson(JsonSerializer.Serialize(msg, json)); }
    public MainWindow(string? file)
    {
        startup = file;
        Text = "Pixmellow"; Icon = Icon.ExtractAssociatedIcon(Application.ExecutablePath);
        AutoScaleMode = AutoScaleMode.None; FormBorderStyle = FormBorderStyle.None;
        BackColor = Color.FromArgb(242, 242, 244);
        try
        {
            if (File.ReadAllText(Path.Combine(data, "appearance")) == "1")
                BackColor = Color.FromArgb(22, 22, 23);
        }
        catch (IOException) { }
        catch (UnauthorizedAccessException) { }
        StartPosition = FormStartPosition.CenterScreen;
        var area = Screen.PrimaryScreen!.WorkingArea; double scale = DeviceDpi / 96d;
        MinimumSize = new((int)(800 * scale), (int)(560 * scale));
        Size = new(Math.Min((int)(1280 * scale), area.Width), Math.Min((int)(800 * scale), area.Height));
        Controls.Add(view);
        Shown += async (_, _) => { _ = Listen(); await Init(); };
        FormClosing += (_, e) =>
        {
            if (enlargement != null) { enlargement.Cancel(); e.Cancel = true; return; }
            if (saving) { e.Cancel = true; return; }
            if (editing && !closing && ready && e.CloseReason == CloseReason.UserClosing) { e.Cancel = true; Send(new { type = "quit" }); return; }
            closing = true;
        };
        DpiChanged += (_, e) => { MinimumSize = new(800 * e.DeviceDpiNew / 96, 560 * e.DeviceDpiNew / 96); };
    }
    async Task Listen()
    {
        while (!closing)
        {
            try
            {
                await using var pipe = new NamedPipeServerStream(Program.id, PipeDirection.In, 1, PipeTransmissionMode.Byte, PipeOptions.Asynchronous | PipeOptions.CurrentUserOnly);
                await pipe.WaitForConnectionAsync();
                string file = await Task.Run(() => new BinaryReader(pipe).ReadString());
                if (WindowState == FormWindowState.Minimized) WindowState = FormWindowState.Normal;
                Activate(); SetForegroundWindow(Handle);
                if (file.Length > 0)
                {
                    if (!ready || editing || saving) { waiting.Enqueue(file); Send(new { type = "queued" }); }
                    else await LoadFiles([file]);
                }
            }
            catch { await Task.Delay(400); }
        }
    }
    async Task Init()
    {
        try
        {
            int kind = 3, corner = 2;
            acrylic = OperatingSystem.IsWindowsVersionAtLeast(10, 0, 22621) && !SystemInformation.HighContrast && DwmSetWindowAttribute(Handle, 38, ref kind, 4) == 0;
            DwmSetWindowAttribute(Handle, 33, ref corner, 4);
            var env = await CoreWebView2Environment.CreateAsync(null, Path.Combine(data, "WebView"));
            await view.EnsureCoreWebView2Async(env);
            var s = Web.Settings;
            s.AreDefaultContextMenusEnabled = s.AreBrowserAcceleratorKeysEnabled = s.IsZoomControlEnabled = s.IsPinchZoomEnabled = s.IsStatusBarEnabled = false;
#if !DEBUG
            s.AreDevToolsEnabled=false;
#endif
            Web.NavigationStarting += (_, e) => e.Cancel = e.Uri != origin;
            Web.NewWindowRequested += (_, e) => e.Handled = true;
            Web.PermissionRequested += (_, e) => e.State = CoreWebView2PermissionState.Deny;
            Web.AddWebResourceRequestedFilter("*", CoreWebView2WebResourceContext.All, CoreWebView2WebResourceRequestSourceKinds.All);
            Web.WebResourceRequested += Serve;
            Web.WebMessageReceived += Message;
#if DEBUG
            await Web.AddScriptToExecuteOnDocumentCreatedAsync("window.errors=[];window.addEventListener('error',e=>errors.push(e.message+' '+e.filename+':'+e.lineno));window.addEventListener('unhandledrejection',e=>errors.push(String(e.reason)));");
            _ = Probe();
#endif
            Web.Navigate(origin);
        }
        catch (Exception e) { MessageBox.Show("Microsoft Edge WebView2 초기화 실패\n" + e.Message, Text); Close(); }
    }
    async void Serve(object? sender, CoreWebView2WebResourceRequestedEventArgs e)
    {
        var d = e.GetDeferral();
        try
        {
            var uri = new Uri(e.Request.Uri); if (uri.GetLeftPart(UriPartial.Authority) + "/" != origin) throw new IOException();
            string path = uri.AbsolutePath.TrimStart('/');
            Stream stream; string type;
            if (path == pendingImage && enlargedPng != null)
            {
                stream = new MemoryStream(enlargedPng, writable: false);
                type = "image/png"; enlargedPng = null; pendingImage = null;
            }
            else if (path.StartsWith("img/") || path.StartsWith("thumb/"))
            {
                var pair = path.Split('/');
                (stream, type) = await Photo(pair[1], pair[0] == "thumb");
            }
            else
            {
                if (path == "") path = "index.html";
                stream = OpenResource(path); type = Path.GetExtension(path) switch { ".js" => "text/javascript", ".css" => "text/css", ".woff2" => "font/woff2", ".png" => "image/png", _ => "text/html; charset=utf-8" };
            }
            e.Response = Web.Environment.CreateWebResourceResponse(stream, 200, "OK", "Content-Type: " + type + "\r\nCache-Control: no-store\r\nX-Content-Type-Options: nosniff");
        }
        catch { if (!IsDisposed) e.Response = Web.Environment.CreateWebResourceResponse(null, 404, "Missing", ""); }
        finally { d.Complete(); }
    }
}
