using System;
using System.IO;
using System.IO.Compression;
using System.Reflection;
using System.Security.Cryptography;
using System.Linq;

[assembly: AssemblyTitle("Sunken Calamity Patcher")]
[assembly: AssemblyVersion("2.2.2.0")]
[assembly: AssemblyCompany("Kixha")]

internal static class Apply
{
    static readonly string[] Names = { "CalamityMod.tmod", "CalamityModMusic.tmod" };
    const string Result = "SunkenCalamity.tmod";
    static readonly string Home = AppDomain.CurrentDomain.BaseDirectory;

    static void Require(bool ok, string message)
    {
        if (!ok) throw new InvalidDataException(message);
    }

    static byte[] Digest(Stream input)
    {
        using (var hash = SHA256.Create()) return hash.ComputeHash(input);
    }

    static void ReadFully(Stream input, byte[] buf, int pos, int count)
    {
        while (count > 0) {
            int got = input.Read(buf, pos, count);
            if (got == 0) throw new EndOfStreamException("Incomplete input.");
            pos += got;
            count -= got;
        }
    }

    // SHA-256 pins every byte of each input, including the tModLoader revision.
    // Read only the two selected ZIP entries. Never extract files by their paths.
    static byte[] Input(string location, int which, byte[] expected)
    {
        string name = Names[which];
        string required = which == 0 ? "Calamity Mod 2.2.2" : "Calamity Mod Music 2.1";
        long length = which == 0 ? 120255619 : 187897536;
        string error = "Expected " + required + " (" + name + ") from the supported build.";
        Console.WriteLine("Checking " + name);
        byte[] bytes;
        if (Directory.Exists(location)) {
            string file = Path.Combine(location, name);
            Require(File.Exists(file) && new FileInfo(file).Length == length, error);
            bytes = File.ReadAllBytes(file);
        } else {
            Require(File.Exists(location), "Supply a folder containing both .tmod files or a ZIP.");
            using (var stream = File.OpenRead(location))
            using (var archive = new ZipArchive(stream, ZipArchiveMode.Read)) {
                var matches = archive.Entries.Where(e => String.Equals(e.Name, name, StringComparison.OrdinalIgnoreCase)).ToArray();
                Require(matches.Length == 1 && matches[0].Length == length, error);
                bytes = new byte[length];
                using (var file = matches[0].Open()) ReadFully(file, bytes, 0, bytes.Length);
            }
        }
        using (var ms = new MemoryStream(bytes, false))
            Require(Digest(ms).SequenceEqual(expected), error + " SHA-256 mismatch.");
        return bytes;
    }

    static int Run(string[] args)
    {
        Console.WriteLine("Sunken Calamity | 2.2.2");
        Require(args.Length <= 2, "Usage: SunkenCalamity-Patch.exe [folder or zip] [output folder]");
        string src = args.Length == 0 ? Home : Path.GetFullPath(args[0]);
        if (src.EndsWith(".tmod", StringComparison.OrdinalIgnoreCase)) src = Path.GetDirectoryName(src);
        string dest = Path.Combine(args.Length < 2 ? Home : Path.GetFullPath(args[1]), Result);
        using (Stream recipe = Assembly.GetExecutingAssembly().GetManifestResourceStream("SC22"))
        using (var read = new BinaryReader(recipe)) {
            Require(new string(read.ReadChars(4)) == "SC22", "Invalid patch.");
            byte[][] ids = { read.ReadBytes(32), read.ReadBytes(32) };
            byte[] expected = read.ReadBytes(32);
            if (File.Exists(dest)) {
                using (var f = File.OpenRead(dest))
                    Require(Digest(f).SequenceEqual(expected), "A different " + Result + " already exists. Choose an empty output folder.");
                Console.WriteLine("Already verified: " + dest);
                return 0;
            }
            var inputs = new byte[2][];
            for (int n = 0; n < 2; n++) inputs[n] = Input(src, n, ids[n]);
            int count = read.ReadInt32();
            Require(count > 0 && count <= 256, "Invalid patch record count.");
            var result = new byte[3232094];
            int pos = 0;
            for (int n = 0; n < count; n++) {
                int source = read.ReadByte(), size = read.ReadInt32();
                Require(source <= 2 && size > 0 && size <= result.Length - pos, "Invalid patch length.");
                if (source == 0) ReadFully(recipe, result, pos, size);
                else {
                    int start = read.ReadInt32();
                    byte[] input = inputs[source - 1];
                    Require(start >= 0 && start <= input.Length - size, "Invalid input range.");
                    Buffer.BlockCopy(input, start, result, pos, size);
                }
                pos += size;
            }
            Require(pos == result.Length && recipe.Position == recipe.Length, "Invalid patch size.");
            using (var ms = new MemoryStream(result, false))
                Require(Digest(ms).SequenceEqual(expected), "Output verification failed.");
            Directory.CreateDirectory(Path.GetDirectoryName(dest));
            string temp = dest + "." + Guid.NewGuid().ToString("N") + ".tmp";
            try {
                using (var f = new FileStream(temp, FileMode.CreateNew, FileAccess.Write)) f.Write(result, 0, result.Length);
                using (var f = File.OpenRead(temp)) Require(Digest(f).SequenceEqual(expected), "Disk verification failed.");
                File.Move(temp, dest);
            } finally {
                if (File.Exists(temp)) File.Delete(temp);
            }
        }
        Console.WriteLine("Created and verified: " + dest);
        Console.WriteLine("Enable Sunken Calamity alone in tModLoader and create a new world.");
        return 0;
    }

    static int Main(string[] args)
    {
        int code = 1;
        try { code = Run(args); }
        catch (Exception ex) { Console.Error.WriteLine("Error: " + ex.Message); }
        if (args.Length < 2 && Environment.UserInteractive && !Console.IsInputRedirected) {
            Console.WriteLine("Press Enter to close.");
            Console.ReadLine();
        }
        return code;
    }
}
