using System.Diagnostics;
using System.Security.Cryptography;
using System.Text.Json;
namespace Pixmellow;

record Feed(string Version, string Sha256, string Signature)
{
    public void Authenticate(string pem)
    {
        if (!System.Version.TryParse(Version, out var v) || v.ToString(3) != Version || Sha256.Length != 64 || !Sha256.All(Uri.IsHexDigit))
            throw new InvalidDataException("버전 정보가 올바르지 않습니다.");
        using var rsa = RSA.Create(); rsa.ImportFromPem(pem);
        if (!rsa.VerifyData(System.Text.Encoding.UTF8.GetBytes($"Pixmellow\n{Version}\n{Sha256}"), Convert.FromBase64String(Signature), HashAlgorithmName.SHA256, RSASignaturePadding.Pkcs1))
            throw new InvalidDataException("업데이트 서명이 올바르지 않습니다.");
    }
}
sealed partial class MainWindow
{
    const string repo = "kimhapool/Kixha-s-RQH";
    static string VersionText => typeof(MainWindow).Assembly.GetName().Version!.ToString(3);
    static readonly HttpClient client = new() { Timeout = TimeSpan.FromMinutes(5), MaxResponseContentBufferSize = 128 * 1024 * 1024 };
    readonly System.Windows.Forms.Timer updates = new() { Interval = 4 * 60 * 60 * 1000 };
    bool checking, applying;
    string? pending;
    Feed? update;
    void StartUpdates()
    {
#if !DEBUG
        updates.Tick+=(_,_)=>{_=CheckUpdate(false);};
        updates.Start();_=CheckUpdate(false);
#endif
    }
    void Notify(string message) => Send(new { type = "update", message });
    async Task CheckUpdate(bool user)
    {
        if (checking || applying) return;
        checking = true;
        try
        {
            Notify("업데이트 확인 중…");
            var info = await client.GetStringAsync($"https://raw.githubusercontent.com/{repo}/main/pixmellow/update.json?t={DateTimeOffset.Now.ToUnixTimeSeconds() / 300}");
            var feed = JsonSerializer.Deserialize<Feed>(info, json)!;
            feed.Authenticate(Resource("update.pem"));
            if (new Version(feed.Version) <= new Version(VersionText)) { Notify("최신 버전입니다"); return; }

            Notify(feed.Version + " 다운로드 중…");
            string dir = Directory.CreateDirectory(Path.Combine(data, "Updates")).FullName;
            string path = Path.Combine(dir, "Pixmellow-" + feed.Version + ".msi");
            var payload = await client.GetByteArrayAsync($"https://raw.githubusercontent.com/{repo}/main/pixmellow/Pixmellow.msi?v={feed.Version}");
            if (Convert.ToHexString(SHA256.HashData(payload)) != feed.Sha256) throw new InvalidDataException("설치 파일 검증 실패");
            await File.WriteAllBytesAsync(path, payload);
            if (IsDisposed) return;
            update = feed; pending = path;
            if ((editing || saving)) Notify("편집 완료 후 업데이트합니다");
            ApplyIfReady();
        }
        catch (Exception e) { Notify("업데이트 확인 실패 · " + e.Message); }
        finally { checking = false; }
    }
    void ApplyIfReady()
    {
        if (pending == null || editing || saving || picking || applying || closing || overlay || IsDisposed) return;
        try
        {
            using (var file = File.OpenRead(pending))
                if (Convert.ToHexString(SHA256.HashData(file)) != update!.Sha256) throw new InvalidDataException("파일 검증 실패");
            var helper = Path.Combine(Path.GetDirectoryName(pending)!, "InstallerAgent-" + VersionText + ".exe");
            using (var input = typeof(MainWindow).Assembly.GetManifestResourceStream("Pixmellow.InstallerAgent.exe")!)
            using (var output = File.Create(helper)) input.CopyTo(output);
            var start = new ProcessStartInfo(helper) { UseShellExecute = false, CreateNoWindow = true };
            start.ArgumentList.Add(Environment.ProcessId.ToString());
            start.ArgumentList.Add(pending);
            start.ArgumentList.Add(update.Sha256);
            start.ArgumentList.Add(Application.ExecutablePath);
            Process.Start(start); applying = true; Close();
        }
        catch (Exception e) { Notify(e.Message); }
    }
}


