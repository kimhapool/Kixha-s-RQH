#if DEBUG
using Microsoft.Web.WebView2.Core;
using System.Text.Json;
namespace Pixmellow;

sealed partial class MainWindow
{
    [System.Runtime.InteropServices.DllImport("user32.dll")] static extern nint GetForegroundWindow();
    async Task Probe()
    {
        string? root = Environment.GetEnvironmentVariable("PIXMELLOW_TEST_ROOT");
        if (root == null) return;
        try
        {
            var file = Path.Combine(root, "request.json");
            var result = Path.Combine(root, "result.json");
            while (!IsDisposed)
            {
                await Task.Delay(75);
                if (!File.Exists(file)) continue;
                var cmd = JsonSerializer.Deserialize<string[]>(File.ReadAllText(file))!;
                File.Delete(file);
                var log = new List<string>();
                foreach (var c in cmd)
                {
                    if (c.StartsWith("wait:")) await Task.Delay(int.Parse(c[5..]));
                    else if (c.StartsWith("size:")) { var sz = c[5..].Split(','); Size = new(int.Parse(sz[0]), int.Parse(sz[1])); }
                    else if (c.StartsWith("record:"))
                    {
                        int duration = int.Parse(c[7..]);
                        string dir = Directory.CreateDirectory(Path.Combine(root, "frames")).FullName;
                        var timer = System.Diagnostics.Stopwatch.StartNew();
                        int i = 0;
                        var timings = new List<long>();
                        while (timer.ElapsedMilliseconds < duration)
                        {
                            timings.Add(timer.ElapsedMilliseconds);
                            await using var image = File.Create(Path.Combine(dir, $"frame{i++:D4}.jpg"));
                            await Web.CapturePreviewAsync(CoreWebView2CapturePreviewImageFormat.Jpeg, image);
                            if (i * 1000 / 40 > timer.ElapsedMilliseconds) await Task.Delay((int)(i * 1000 / 40 - timer.ElapsedMilliseconds));
                        }
                        File.WriteAllText(Path.Combine(dir, "time.json"), JsonSerializer.Serialize(timings));
                        log.Add($"frames={i}");
                    }
                    else if (c.StartsWith("shot:"))
                    {
                        await using var output = File.Create(Path.Combine(root, "shots", c[5..] + ".jpg"));
                        await Web.CapturePreviewAsync(CoreWebView2CapturePreviewImageFormat.Jpeg, output);
                    }
                    else if (c.StartsWith("open:")) await LoadFiles([Path.Combine(root, "fixtures", c[5..])]);
                    else if (c.StartsWith("key:"))
                    {
                        Activate(); view.Focus(); await Task.Delay(85);
                        bool focused = GetForegroundWindow() == Handle && ContainsFocus;
                        log.Add("foreground=" + focused);
                        if (focused) SendKeys.SendWait(c[4..]);
                    }
                    else if (c == "exit") { closing = true; Close(); return; }
                    else log.Add(await Web.ExecuteScriptAsync("(()=>{try{return (" + c + ")}catch(e){return e.stack}})()"));
                }
                File.WriteAllText(result, JsonSerializer.Serialize(log));
            }
        }
        catch (Exception ex) { File.WriteAllText(Path.Combine(root, "probe-error.txt"), ex.ToString()); }
    }
}
#endif
