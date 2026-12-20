using System;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;
using UnityEngine;

namespace Kixha
{
    internal static class Files
    {
        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
        class Dialog
        {
            public int size = Marshal.SizeOf(typeof(Dialog));
            public IntPtr owner = GetActiveWindow(),
                instance;
            public string filter;
            public IntPtr custom;
            public int maxCustom,
                index = 1;
            public IntPtr buffer;
            public int capacity = 32768;
            public IntPtr titleBuffer;
            public int maxTitle;
            public string dir,
                title;
            public int flags = 0x80000 | 0x800 | 8 | 4;
            public short offset,
                ext;
            public string suffix;
            public IntPtr data,
                hook,
                template,
                reserved;
            public int pad,
                flagsEx;
        }

        [DllImport("user32")]
        static extern IntPtr GetActiveWindow();

        [DllImport("comdlg32", CharSet = CharSet.Unicode)]
        static extern bool GetOpenFileName([In, Out] Dialog d);

        [DllImport("comdlg32", CharSet = CharSet.Unicode)]
        static extern bool GetSaveFileName([In, Out] Dialog d);

        [DllImport("comdlg32")]
        static extern int CommDlgExtendedError();

        public static string Pick(bool art = false, string save = null)
        {
            var d = new Dialog
            {
                filter = art
                    ? "PNG / JPEG\0*.png;*.jpg;*.jpeg\0\0"
                    : "ROUNDS Card Pack\0*.cardpack\0\0",
                title =
                    art ? "카드 이미지"
                    : save == null ? "카드팩 가져오기"
                    : "카드팩 내보내기",
                suffix = art ? null : "cardpack",
            };
            d.flags |= save == null ? 0x1000 : 2;
            d.buffer = Marshal.AllocHGlobal(d.capacity * 2);
            try
            {
                var chars = (
                    (
                        save == null
                            ? ""
                            : string.Join("_", save.Split(Path.GetInvalidFileNameChars()))
                                + ".cardpack"
                    ) + "\0"
                ).ToCharArray();
                Marshal.Copy(chars, 0, d.buffer, chars.Length);
                if (save == null ? GetOpenFileName(d) : GetSaveFileName(d))
                    return Marshal.PtrToStringUni(d.buffer);
                int e = CommDlgExtendedError();
                if (e != 0)
                    throw new IOException("파일 선택 오류 " + e);
                return null;
            }
            finally
            {
                Marshal.FreeHGlobal(d.buffer);
            }
        }

        static int Big(byte[] b, int i) => b[i] * 256 + b[i + 1];

        public static byte[] ImportArt(string path)
        {
            if (new FileInfo(path).Length > 16 * 1024 * 1024)
                throw new IOException("이미지는 16 MB까지 가능합니다.");
            byte[] b = File.ReadAllBytes(path);
            int w = 0,
                h = 0;
            if (b.Length > 32 && b[0] == 137 && b[1] == 80 && Big(b, 16) == 0 && Big(b, 20) == 0)
            {
                w = Big(b, 18);
                h = Big(b, 22);
            }
            else if (b.Length > 10 && Big(b, 0) == 0xffd8)
            {
                for (int i = 2; i + 9 < b.Length && b[i] == 255; )
                {
                    int kind = b[i + 1],
                        len = Big(b, i + 2);
                    if (kind >= 192 && kind <= 195)
                    {
                        w = Big(b, i + 7);
                        h = Big(b, i + 5);
                        break;
                    }
                    if (len < 2 || kind == 218)
                        break;
                    i += len + 2;
                }
            }
            if (w < 1 || h < 1 || w > 8192 || h > 8192 || (long)w * h > 25000000)
                throw new IOException("PNG 또는 JPG 이미지를 확인하세요. 최대 2,500만 화소입니다.");
            var t = new Texture2D(2, 2);
            Texture2D scaled = null;
            var old = RenderTexture.active;
            RenderTexture rt = null;
            try
            {
                if (!t.LoadImage(b))
                    throw new IOException("이미지를 읽을 수 없습니다.");
                float f = Mathf.Min(1, 768f / Math.Max(t.width, t.height));
                w = Math.Max(1, (int)(t.width * f));
                h = Math.Max(1, (int)(t.height * f));
                rt = RenderTexture.GetTemporary(w, h, 0);
                Graphics.Blit(t, rt);
                RenderTexture.active = rt;
                scaled = new Texture2D(w, h, TextureFormat.RGBA32, false);
                scaled.ReadPixels(new Rect(0, 0, w, h), 0, 0);
                scaled.Apply();
                return scaled.EncodeToPNG();
            }
            finally
            {
                RenderTexture.active = old;
                if (rt)
                    RenderTexture.ReleaseTemporary(rt);
                UnityEngine.Object.Destroy(t);
                if (scaled)
                    UnityEngine.Object.Destroy(scaled);
            }
        }
    }

    internal sealed class Gallery
    {
        readonly System.Collections.Generic.Dictionary<object, Texture2D> cache =
            new System.Collections.Generic.Dictionary<object, Texture2D>();

        public void Clear()
        {
            foreach (var t in cache.Values)
                UnityEngine.Object.Destroy(t);
            cache.Clear();
        }

        public Texture2D Get(Design c)
        {
            object key = c.Picture.Length > 0 ? (object)c.Picture : c.Art;
            if (cache.TryGetValue(key, out var t))
                return t;
            if (c.Picture.Length > 0)
            {
                t = new Texture2D(2, 2);
                if (!t.LoadImage(c.Picture, true))
                {
                    UnityEngine.Object.Destroy(t);
                    throw new IOException("카드 이미지가 손상되었습니다.");
                }
            }
            else
                t = Paint(c.Art);
            cache[key] = t;
            return t;
        }

        static Texture2D Paint(int n)
        {
            const int N = 400;
            var tex = new Texture2D(N, N, TextureFormat.RGBA32, false);
            var pix = new Color32[N * N];
            Color[] tones =
            {
                new Color32(92, 246, 211, 255),
                new Color32(255, 116, 82, 255),
                new Color32(255, 203, 75, 255),
                new Color32(163, 136, 255, 255),
                new Color32(72, 173, 255, 255),
                new Color32(255, 109, 159, 255),
            };
            Color ink = new Color32(21, 23, 34, 255),
                accent = tones[n],
                paper = new Color32(255, 252, 226, 255);
            for (int i = 0; i < pix.Length; i++)
            {
                float x = (i % N - 200) / 200f,
                    y = (i / N - 200) / 200f,
                    r = Mathf.Sqrt(x * x + y * y),
                    a = Mathf.Atan2(y, x),
                    u = x * .8f + y * .6f,
                    v = y * .8f - x * .6f;
                float q = Mathf.Abs(v);
                bool ring = Mathf.Abs(r - .71f) < .01f;
                Color col = Color.Lerp(ink, accent, .06f + Math.Max(0, .18f - r * .19f));
                if (ring || (i % N % 20 < 2 && i / N % 20 < 2))
                    col = Color.Lerp(ink, accent, .32f);
                if (n == 0)
                {
                    float d = Mathf.Sqrt(u * u * .46f + v * v * 5);
                    if (r < .43f)
                        col = accent;
                    if (d < .61f && v < 0)
                        col = ink;
                    if (Mathf.Abs(d - .58f) < .025f && (v < 0 || r > .43f))
                        col = paper;
                    if ((u - .69f) * (u - .69f) + v * v < .008f)
                        col = accent;
                }
                else if (n == 1)
                {
                    if (
                        Math.Abs(x) < .55f
                        && y < .61f - .4f * Math.Abs(x)
                        && y > -.72f + .95f * Math.Abs(x)
                    )
                        col = accent;
                    if (
                        Math.Abs(x) < .29f
                        && Math.Abs(y - .04f) < .29f
                        && (Math.Abs(x) < .09f || Math.Abs(y - .04f) < .09f)
                    )
                        col = paper;
                }
                else if (n == 2)
                {
                    for (int j = -1; j <= 1; j++)
                    {
                        float l = u - .36f + j * j * .28f,
                            k = Mathf.Abs(v + j * .32f);
                        if (k < .13f + l * .11f && l < 0 || l * l + k * k < .017f)
                            col = j == 0 ? paper : accent;
                    }
                }
                else if (n == 3)
                {
                    if (r < .49f + .18f * Mathf.Cos(8 * a))
                        col = accent;
                    if (r < .29f)
                        col = ink;
                    if (r < .15f)
                        col = paper;
                }
                else if (n == 4)
                {
                    if (Mathf.Abs(x) < .65f && Mathf.Abs(y) < .52f - .94f * x * x)
                        col = accent;
                    if (r < .34f)
                        col = ink;
                    if (r < .19f)
                        col = paper;
                }
                else
                {
                    if (Mathf.Abs(u) < .63f && q < .63f - Mathf.Abs(u))
                        col = accent;
                    if (Mathf.Abs(u) + q < .33f)
                        col = ink;
                    if (Mathf.Abs(v) < .035f && Mathf.Abs(u) < .76f)
                        col = paper;
                }
                pix[i] = col;
            }
            tex.SetPixels32(pix);
            tex.Apply(false, true);
            return tex;
        }
    }
}
