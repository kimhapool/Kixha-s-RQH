using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Text.Json;
using Microsoft.Web.WebView2.Core;
namespace Pixmellow;

sealed partial class MainWindow
{
    bool picking, launching = true;
    async void Message(object? sender, CoreWebView2WebMessageReceivedEventArgs e)
    {
        if (e.Source != origin) return;
        int seq = 0;
        try
        {
            using var doc = JsonDocument.Parse(e.WebMessageAsJson); var a = doc.RootElement;
            string Get(string k) => a.TryGetProperty(k, out var v) ? v.ToString() : "";
            seq = a.TryGetProperty("seq", out var q) ? q.GetInt32() : 0;
            string op = Get("op"), key = Get("key"); object? result = null;
            switch (op)
            {
                case "ready":
                    ready = true; Send(new { type = "init", version = VersionText, acrylic, fonts = new[] { "Pretendard" }.Concat(FontFamily.Families.Select(x => x.Name)).Distinct() });
                    StartUpdates(); await Restore(startup); break;
                case "present": launching = false; break;
                case "overlay": overlay = a.GetProperty("on").GetBoolean(); if (!overlay) ApplyIfReady(); break;
                case "edit": editing = a.GetProperty("on").GetBoolean(); if (!editing) { selection?.Dispose(); selection = null; if (waiting.Count > 0) await LoadFiles([waiting.Dequeue()]); ApplyIfReady(); } break;
                case "close": closing = true; Close(); break;
                case "min": WindowState = FormWindowState.Minimized; break;
                case "max": Maximize(); break;
                case "snapHover": SnapHover(a.GetProperty("active").GetBoolean()); break;
                case "full": Fullscreen(!full); break;
                case "drag": if (!full) { ReleaseCapture(); SendMessage(Handle, 161, 2, 0); } break;
                case "edge": if (!full && WindowState == FormWindowState.Normal) { ReleaseCapture(); SendMessage(Handle, 161, Math.Clamp(int.Parse(Get("edge")), 10, 17), 0); } break;
                case "drop":
                    if (!editing) await LoadFiles(e.AdditionalObjects.OfType<CoreWebView2File>().Select(x => x.Path).ToArray()); break;
                case "open":
                case "folder":
                    if (!editing && !picking)
                    {
                        picking = true;
                        try { await Pick(op == "folder"); } finally { picking = false; ApplyIfReady(); }
                    }
                    break;
                case "refresh": await RefreshFiles(); break;
                case "forget": Forget(key); break;
                case "info": result = await Details(key); break;
                case "share": result = Share(key, Get("how")); break;
                case "trash": result = await Trash(key); break;
                case "undoTrash": await Recover(key); break;
                case "ai": result = await Enlarge(key, Get("stamp"), a.GetProperty("factor").GetInt32()); break;
                case "selectObject": result = await SelectObject(a); break;
                case "aiCancel": enlargement?.Cancel(); break;
                case "save": result = await SavePhoto(key, Get("bytes"), Get("stamp"), a.GetProperty("copy").GetBoolean()); break;
                case "updates": _ = CheckUpdate(true); break;
                case "licenses": Process.Start(new ProcessStartInfo(Path.Combine(AppContext.BaseDirectory, "Licenses")) { UseShellExecute = true }); break;
                case "dark":
                    int dark = Get("value") == "true" ? 1 : 0;
                    try { File.WriteAllText(Path.Combine(data, "appearance"), dark.ToString()); } catch (IOException) { } catch (UnauthorizedAccessException) { }
                    DwmSetWindowAttribute(Handle, 20, ref dark, 4); break;
            }
            if (seq != 0) Send(new { seq, result });
        }
        catch (Exception ex) { Send(new { seq, error = ex.Message }); }
    }
    void Maximize() { if (!full) WindowState = WindowState == FormWindowState.Maximized ? FormWindowState.Normal : FormWindowState.Maximized; }
    void Fullscreen(bool on)
    {
        full = on;
        if (on) { before = WindowState; bounds = before == FormWindowState.Normal ? Bounds : RestoreBounds; var area = Screen.FromControl(this).Bounds; WindowState = FormWindowState.Normal; Bounds = area; }
        else { Bounds = bounds; WindowState = before; }
        Send(new { type = "full", on });
    }
    [DllImport("user32")] static extern bool ReleaseCapture();
    [DllImport("user32")] static extern bool SetForegroundWindow(IntPtr hwnd);
    [DllImport("user32")] static extern nint SendMessage(nint hwnd, int msg, nint w, nint l);
    [DllImport("dwmapi")] static extern int DwmSetWindowAttribute(nint h, int attr, ref int value, int size);
    protected override CreateParams CreateParams { get { var p = base.CreateParams; p.Style |= 0x000F0000; return p; } }
    // Keep the WebView surface intact. Only native hover hit testing belongs to Windows.
    Rectangle MaxButton => new(50 * DeviceDpi / 96, 16 * DeviceDpi / 96, 20 * DeviceDpi / 96, 20 * DeviceDpi / 96);
    void SnapHover(bool active)
    {
        if (!OperatingSystem.IsWindowsVersionAtLeast(10, 0, 22000)) return;
        var point = Cursor.Position;
        if (!active || full || overlay || launching || !MaxButton.Contains(PointToClient(point)))
        {
            SendMessage(Handle, 0x2A2, 0, 0); // WM_NCMOUSELEAVE
            return;
        }
        int coords = (point.X & 0xffff) | (point.Y << 16);
        SendMessage(Handle, 0xA0, 9, coords); // WM_NCMOUSEMOVE, HTMAXBUTTON
    }
    protected override void WndProc(ref Message m)
    {
        if (m.Msg == 0x24)
        {
            base.WndProc(ref m);
            var monitor = Screen.FromHandle(Handle);
            var rect = monitor.WorkingArea;
            Marshal.Copy(new[] { rect.Width, rect.Height, rect.Left - monitor.Bounds.Left, rect.Top - monitor.Bounds.Top }, 0, m.LParam + 8, 4);
            return;
        }
        if (m.Msg == 0x83 && m.WParam != 0) { m.Result = 0; return; }
        if (m.Msg == 0x84 && !launching && !full && !overlay && MaxButton.Contains(PointToClient(Cursor.Position))) { m.Result = 9; return; }
        if (m.Msg == 0xA1 && m.WParam == 9) { Maximize(); return; }
        base.WndProc(ref m);
    }
}
