using Microsoft.ML.OnnxRuntime;
using Microsoft.ML.OnnxRuntime.Tensors;
using System.Security.Cryptography;
using System.Text.Json;

namespace Pixmellow;

sealed partial class MainWindow
{
    ObjectSelector? selection;

    async Task<object?> SelectObject(JsonElement a)
    {
        if (!editing || saving || enlargement != null) throw new InvalidOperationException("편집을 먼저 마쳐 주세요.");
        int w = a.GetProperty("w").GetInt32(), h = a.GetProperty("h").GetInt32();
        var data = a.GetProperty("pixels").GetString();
        var points = a.GetProperty("points");
        if (w is < 1 or > 1024 || h is < 1 or > 1024 || data == null || data.Length > 5600000 ||
            points.GetArrayLength() is < 1 or > 6)
            throw new InvalidDataException("선택 범위가 올바르지 않습니다.");
        var prompts = points.EnumerateArray().Select(p => (x: p[0].GetSingle(), y: p[1].GetSingle(), label: p[2].GetInt32())).ToArray();
        if (prompts[0].label != 1 || prompts.Any(p => !(p.x >= 0 && p.x <= 1 && p.y >= 0 && p.y <= 1) || p.label is not (0 or 1)))
            throw new InvalidDataException("사진 안을 클릭하세요.");

        using var owner = new CancellationTokenSource();
        enlargement = owner;
        var model = selection ??= new ObjectSelector();
        try
        {
            return await Task.Run(() => model.Predict(w, h, data, prompts, owner.Token), owner.Token);
        }
        catch (OperationCanceledException) { return null; }
        catch (Exception) when (owner.IsCancellationRequested) { return null; }
        catch (Exception ex) when (ex is not InvalidDataException)
        {
            throw new InvalidDataException("물체를 인식하지 못했습니다. 다시 시도하거나 수동 영역을 선택하세요.");
        }
        finally { enlargement = null; }
    }
}

// Only the last image embedding and the decoder survive between clicks in this editor.
sealed class ObjectSelector : IDisposable
{
    InferenceSession? decoder;
    DenseTensor<float>? embedding;
    string? cacheKey;
    public void Dispose() => decoder?.Dispose();

    static InferenceSession Model(string name)
    {
        using var stream = typeof(ObjectSelector).Assembly.GetManifestResourceStream("Pixmellow.ti_" + name + ".onnx")!;
        var bytes = new byte[stream.Length];
        stream.ReadExactly(bytes);
        using var options = new SessionOptions
        {
            IntraOpNumThreads = Math.Clamp(Environment.ProcessorCount / 2, 1, 8),
            EnableCpuMemArena = false,
            EnableMemoryPattern = false
        };
        return new InferenceSession(bytes, options);
    }

    static DenseTensor<float> Encode(int w, int h, byte[] rgba, CancellationToken token)
    {
        int n = w * h;
        var rgb = new float[3 * n];
        for (int i = 0; i < n; i++)
        {
            float alpha = rgba[4 * i + 3] / 255f;
            for (int c = 0; c < 3; c++)
                rgb[c * n + i] = rgba[4 * i + c] / 255f * alpha + (1 - alpha) * .5f;
        }
        using var encoder = Model("encoder");
        token.ThrowIfCancellationRequested();
        using var options = new RunOptions();
        using var stop = token.Register(() => options.Terminate = true);
        var input = NamedOnnxValue.CreateFromTensor("batched_images", new DenseTensor<float>(rgb, new[] { 1, 3, h, w }));
        using var result = encoder.Run(new[] { input }, encoder.OutputMetadata.Keys.ToArray(), options);
        var output = result.First().AsTensor<float>();
        return new DenseTensor<float>(output.ToArray(), output.Dimensions.ToArray());
    }

    public object Predict(int w, int h, string data, (float x, float y, int label)[] prompts, CancellationToken token)
    {
        var bytes = Convert.FromBase64String(data);
        if (bytes.Length != w * h * 4) throw new InvalidDataException("사진 크기를 확인하세요.");
        var key = w + ":" + Convert.ToHexString(SHA256.HashData(bytes));
        if (key != cacheKey)
        {
            embedding = Encode(w, h, bytes, token);
            cacheKey = key;
        }
        token.ThrowIfCancellationRequested();
        decoder ??= Model("decoder");
        int area = w * h;
        var (masks, scores) = Decode(w, h, prompts);
        token.ThrowIfCancellationRequested();
        var counts = new int[scores.Length];
        for (int i = 0; i < masks.Length; i++)
            if (masks[i] >= 0) counts[i / area]++;
        int winner = Choose(w, h, prompts, masks, scores, counts);

        // A click on a small part often produces separate part and whole proposals.
        // Confirm the enclosing object at an interior point without another user click.
        if (prompts.Length == 1 && counts[winner] < .5 * area)
        {
            int outer = Array.IndexOf(counts, counts.Max());
            if (counts[outer] > counts[winner] * 1.06 && counts[outer] < .85 * area)
            {
                long sx = 0, sy = 0;
                int common = 0;
                for (int i = 0; i < area; i++)
                    if (masks[outer * area + i] >= 0)
                    {
                        sx += i % w; sy += i / w;
                        if (masks[winner * area + i] >= 0) common++;
                    }
                int cx = (int)(sx / counts[outer]), cy = (int)(sy / counts[outer]);
                if (common > counts[winner] * .70 && masks[outer * area + cy * w + cx] > 0)
                {
                    var probe = prompts.Append(((cx + .5f) / w, (cy + .5f) / h, 1)).ToArray();
                    // Check the interior alone first to avoid bias towards a small, distinct part.
                    // Both passes must still include the actual click.
                    for (int pass = 0; pass < 2; pass++)
                    {
                        token.ThrowIfCancellationRequested();
                        var (refined, confidence) = Decode(w, h, pass == 0 ? [probe[1]] : probe);
                        var populations = new int[confidence.Length];
                        for (int i = 0; i < refined.Length; i++)
                            if (refined[i] >= 0) populations[i / area]++;
                        int expanded = Choose(w, h, probe, refined, confidence, populations, false);
                        if (expanded >= 0 && confidence[expanded] > .62 && populations[expanded] > counts[winner] * 1.05)
                        {
                            int intersection = 0;
                            for (int i = 0; i < area; i++)
                                if (refined[expanded * area + i] >= 0 && masks[outer * area + i] >= 0) intersection++;
                            if (intersection > .65 * (populations[expanded] + counts[outer] - intersection))
                            {
                                masks = refined;
                                winner = expanded;
                                break;
                            }
                        }
                    }
                }
            }
        }
        token.ThrowIfCancellationRequested();
        var field = new byte[area];
        for (int k = 0; k < area; k++)
            field[k] = (byte)Math.Clamp(128 + (int)Math.Floor(20 * masks[winner * area + k]), 0, 255);
        if (prompts.Length == 1)
            CompleteCutout(w, h, bytes, prompts[0].x, prompts[0].y, field);
        return new { field };
    }

    // An isolated PNG cutout has an explicit outline. Extend the first AI mask
    // only within its connected island. Subsequent corrections always take priority.
    static void CompleteCutout(int w, int h, byte[] rgba, float x, float y, byte[] field)
    {
        int start = Math.Min(w - 1, (int)(x * w)) + w * Math.Min(h - 1, (int)(y * h));
        int clear = 0, inside = 0;
        if (rgba[4 * start + 3] < 128) return;
        for (int i = 0; i < field.Length; i++)
        {
            if (rgba[4 * i + 3] < 16) clear++;
            if (field[i] >= 128) inside++;
        }
        if (clear < field.Length * .1) return;
        var alpha = new byte[field.Length];
        var queue = new int[field.Length];
        int tail = 0, overlap = 0;
        void Add(int i)
        {
            if (alpha[i] != 0 || rgba[4 * i + 3] < 128) return;
            alpha[i] = rgba[4 * i + 3];
            if (field[i] >= 128) overlap++;
            queue[tail++] = i;
        }
        Add(start);
        for (int head = 0; head < tail; head++)
        {
            int i = queue[head];
            if (i % w != 0) Add(i - 1);
            if (i % w != w - 1) Add(i + 1);
            if (i >= w) Add(i - w);
            if (i + w < field.Length) Add(i + w);
        }
        if (overlap >= inside * .65 && overlap >= tail * .15)
            alpha.CopyTo(field, 0);
    }

    (float[], float[]) Decode(int w, int h, (float x, float y, int label)[] prompts)
    {
        int n = prompts.Length;
        var coords = prompts.SelectMany(p => new[] { p.x * w, p.y * h }).ToArray();
        var labels = prompts.Select(p => (float)p.label).ToArray();
        var inputs = new[] {
            NamedOnnxValue.CreateFromTensor("image_embeddings", embedding!),
            NamedOnnxValue.CreateFromTensor("batched_point_coords", new DenseTensor<float>(coords, new[] {1,1,n,2})),
            NamedOnnxValue.CreateFromTensor("batched_point_labels", new DenseTensor<float>(labels, new[] {1,1,n})),
            NamedOnnxValue.CreateFromTensor("orig_im_size", new DenseTensor<long>(new long[] {h,w}, new[] {2}))
        };
        using var outputs = decoder!.Run(inputs);
        return (outputs.First().AsTensor<float>().ToArray(), outputs.ElementAt(1).AsTensor<float>().ToArray());
    }

    static int Choose(int w, int h, (float x, float y, int label)[] prompts, float[] masks, float[] scores, int[] counts, bool required = true)
    {
        int area = w * h;
        // Prefer a coherent, larger object over a detail, provided it respects all clicks.
        double best = double.NegativeInfinity;
        int winner = -1;
        for (int i = 0; i < scores.Length; i++)
        {
            if (counts[i] < 4) continue;
            int offset = i * area;
            if (prompts.Any(p => (masks[offset + Math.Min(h - 1, (int)(p.y * h)) * w + Math.Min(w - 1, (int)(p.x * w))] >= 0) != (p.label == 1))) continue;
            double bonus = 0;
            for (int j = 0; j < scores.Length; j++)
            {
                if (counts[j] == 0 || counts[i] < counts[j] * 1.025 || counts[i] > area * .92) continue;
                int overlap = 0;
                for (int k = 0; k < area; k++)
                    if (masks[offset + k] >= 0 && masks[j * area + k] >= 0) overlap++;
                if (overlap > .90 * counts[j])
                    bonus = Math.Max(bonus, counts[i] < counts[j] * 1.5 ? .11 : .05);
            }
            double rank = scores[i] + bonus;
            if (rank > best) { best = rank; winner = i; }
        }
        if (winner < 0 && required) throw new InvalidDataException("물체 안쪽을 다시 클릭하거나 새 선택을 시작하세요.");
        return winner;
    }
}
