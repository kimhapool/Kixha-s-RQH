using ImageMagick;
using Microsoft.ML.OnnxRuntime;
using Microsoft.ML.OnnxRuntime.Tensors;

namespace Pixmellow;

sealed partial class MainWindow
{
    CancellationTokenSource? enlargement;
    byte[]? enlargedPng;
    string? pendingImage;

    async Task<string?> Enlarge(string key, string stamp, int factor)
    {
        if (!editing || saving || enlargement != null || factor is not (2 or 4) ||
            !files.TryGetValue(key, out var file)) throw new InvalidOperationException("확대를 시작할 수 없습니다.");
        using var owner = new CancellationTokenSource();
        enlargement = owner;
        var progress = new Progress<int>(value => Send(new { type = "aiProgress", value }));
        try
        {
            var png = await Task.Run(() =>
            {
                if (Stamp(file) != stamp) throw new IOException("사진이 변경되었습니다. 다시 열어 주세요.");
                using var input = Input(file);
                var options = new MagickReadSettings { Format = Codec(file), FrameIndex = 0, FrameCount = 1 };
                using var image = new MagickImage(input, options);
                image.AutoOrient();
                int w = (int)image.Width, h = (int)image.Height;
                if (Math.Max(w, h) * (long)factor > 32000 || (long)w * h * factor * factor > 40000000)
                    throw new IOException("확대 결과가 4천만 화소 또는 한 변 32,000px를 넘습니다.");
                image.ColorSpace = ColorSpace.sRGB;
                var src = image.ToByteArray(MagickFormat.Rgba);
                var pixels = SuperResolution.Run(src, w, h, factor, owner.Token, progress);
                using var output = new MagickImage();
                output.ReadPixels(pixels, new PixelReadSettings((uint)(w * factor), (uint)(h * factor), StorageType.Char, PixelMapping.RGBA));
                output.Quality = 25;
                return output.ToByteArray(MagickFormat.Png);
            }, owner.Token);
            owner.Token.ThrowIfCancellationRequested();
            enlargedPng = png;
            return pendingImage = "enhanced/" + Guid.NewGuid().ToString("N");
        }
        catch (OperationCanceledException) { return null; }
        finally { enlargement = null; }
    }
}

static class SuperResolution
{
    // Each output depends on 34 convolution radii. Discard the halo to keep
    // neighboring tiles continuous and avoid allocating a full 4x float image.
    const int Tile = 192, Halo = 34;
    static int Mirror(int x, int n)
    {
        if (n < 2) return 0;
        int period = 2 * (n - 1);
        x = Math.Abs(x % period);
        return Math.Min(x, period - x);
    }
    static byte Byte(float x) => (byte)Math.Clamp((int)(x + 0.5f), 0, 255);
    static byte Alpha(byte[] src, int w, int h, float x, float y)
    {
        x = Math.Clamp(x, 0, w - 1); y = Math.Clamp(y, 0, h - 1);
        int ix = (int)x, iy = (int)y;
        int i = 4 * (iy * w + ix) + 3;
        int j = iy == h - 1 ? i : i + w * 4, d = ix == w - 1 ? 0 : 4;
        float u = x - ix, v = y - iy;
        return Byte((src[i] * (1 - u) + src[i + d] * u) * (1 - v)
            + (src[j] * (1 - u) + src[j + d] * u) * v);
    }

    public static byte[] Run(byte[] src, int width, int height, int scale, CancellationToken cancel, IProgress<int> progress)
    {
        if (src.Length != checked(width * height * 4)) throw new InvalidDataException("사진의 색상 정보를 읽지 못했습니다.");
        cancel.ThrowIfCancellationRequested();
        using var model = typeof(SuperResolution).Assembly.GetManifestResourceStream("Pixmellow.general.onnx")!;
        var bytes = new byte[model.Length];
        model.ReadExactly(bytes);
        using var settings = new SessionOptions { IntraOpNumThreads = Math.Clamp(Environment.ProcessorCount / 2, 1, 8),
            InterOpNumThreads = 1, EnableMemoryPattern = false };
        using var session = new InferenceSession(bytes, settings);
        int completed = 0, count = ((width + Tile - 1) / Tile) * ((height + Tile - 1) / Tile);
        var dst = new byte[checked(src.Length * scale * scale)];
        for (int y = 0; y < height; y += Tile)
        for (int x = 0; x < width; x += Tile)
        {
            cancel.ThrowIfCancellationRequested();
            int tw = Math.Min(Tile, width - x), th = Math.Min(Tile, height - y);
            int w = tw + 2 * Halo, h = th + 2 * Halo, area = w * h;
            var data = new float[area * 3];
            for (int row = 0; row < h; row++)
            for (int col = 0; col < w; col++)
            {
                int from = (Mirror(y + row - Halo, height) * width + Mirror(x + col - Halo, width)) * 4;
                int to = row * w + col;
                for (int k = 0; k < 3; k++) data[k * area + to] = src[from + k] / 255f;
            }
            var tensor = new DenseTensor<float>(data, new[] { 1, 3, h, w });
            using var outputs = session.Run(new[] { NamedOnnxValue.CreateFromTensor("rgb", tensor) });
            cancel.ThrowIfCancellationRequested();
            var rgb = ((DenseTensor<float>)outputs.First().AsTensor<float>()).Buffer.Span;
            int stride = w * 4, pitch = area * 16, step = 4 / scale;
            for (int row = 0; row < th * scale; row++)
            for (int col = 0; col < tw * scale; col++)
            {
                int from = (Halo * 4 + row * step) * stride + Halo * 4 + col * step;
                int px = x * scale + col, py = y * scale + row;
                int to = (py * width * scale + px) * 4;
                for (int k = 0; k < 3; k++, from += pitch)
                {
                    float v = rgb[from];
                    if (step == 2) v = (v + rgb[from + 1] + rgb[from + stride] + rgb[from + stride + 1]) * .25f;
                    dst[to + k] = Byte(v * 255);
                }
                dst[to + 3] = Alpha(src, width, height, (px + .5f) / scale - .5f, (py + .5f) / scale - .5f);
            }
            progress.Report(++completed * 99 / count);
        }
        return dst;
    }
}
