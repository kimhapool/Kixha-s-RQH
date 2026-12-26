using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using UnityEngine;

namespace Kixha
{
    internal sealed partial class Studio
    {
        public Pack Data;
        public List<Original> Library = new List<Original>();
        public Action<Pack> Apply;
        public Action Close;
        public bool Dirty;
        public int Registered,
            Offers,
            CustomOffers;
        public Func<string> Trial;
        public string RoomWarning;
        public float RoomUntil;

        public void DrawPeerStatus()
        {
            Init();
            float k = Mathf.Clamp(Screen.height / 900f, .7f, 2.6f);
            float w = Mathf.Min(508 * k, Screen.width - 24);
            var area = R((Screen.width - w) / 2, 17 * k, w, 41 * k);
            Round(area, bg, 10 * k);
            T(
                area,
                RoomWarning,
                (int)(16 * k),
                RoomWarning.StartsWith("카드팩 일치") ? mint : gold,
                true,
                Mid
            );
        }

        public string ActiveCode = "";
        public int Page;
        internal int index;
        int popup,
            tab,
            filter,
            side;
        string query = "",
            notice = "",
            numberKey = "",
            buffer = "",
            question;
        float until;
        Vector2 left,
            right;
        readonly Gallery gallery = new Gallery();
        readonly List<Pack> undo = new List<Pack>(),
            redo = new List<Pack>();
        Action pending;
        GUIStyle label,
            input;
        Font font;
        Texture2D disc,
            glow,
            stars,
            diamond;
        readonly Dictionary<string, float> hover = new Dictionary<string, float>();
        bool motion = true;
        const int W = 1520,
            H = 900;

        static Color C(int v) => new Color32((byte)(v >> 16), (byte)(v >> 8), (byte)v, 255);

        static Color Fade(Color c, float a)
        {
            c.a = a;
            return c;
        }

        static readonly Color bg = C(0x0B0E17),
            panel = C(0x161B29),
            soft = C(0x252D40),
            line = C(0x333C52),
            muted = C(0xA4B2CC),
            white = C(0xF7F8FD),
            mint = C(0x54E7BF),
            orange = C(0xFF8356),
            gold = C(0xFFCB57),
            blue = C(0x87A8FF),
            purple = C(0xB29AFF),
            rose = C(0xFF83AC);

        static Rect R(float x, float y, float w, float h) => new Rect(x, y, w, h);

        static Rect Inset(Rect r, float n) =>
            R(r.x + n, r.y + n, r.width - 2 * n, r.height - 2 * n);

        const TextAnchor Mid = TextAnchor.MiddleCenter,
            End = TextAnchor.MiddleRight;

        bool Hot(Rect r) => GUI.enabled && r.Contains(Event.current.mousePosition);

        void Tex(Rect r, Texture tex, Color c)
        {
            if (Event.current.type != EventType.Repaint || r.width <= 0 || r.height <= 0)
                return;
            var old = GUI.color;
            GUI.color = c;
            GUI.DrawTexture(r, tex);
            GUI.color = old;
        }

        void Box(Rect r, Color c) => Tex(r, Texture2D.whiteTexture, c);

        void Circle(float x, float y, float radius, Color c) =>
            Tex(R(x - radius, y - radius, 2 * radius, 2 * radius), disc, c);

        void Round(Rect r, Color c, float rad = 9)
        {
            if (Event.current.type != EventType.Repaint)
                return;
            if (r.width <= 0 || r.height <= 0)
                return;
            float k = Math.Min(rad, Math.Min(r.width, r.height) / 2);
            if (k < 1)
            {
                Box(r, c);
                return;
            }
            GUI.DrawTexture(r, Texture2D.whiteTexture, ScaleMode.StretchToFill, true, 0, c, 0, k);
        }

        void Stroke(Rect r, Color c, Color fill, float rad = 9, float weight = 1)
        {
            Round(r, c, rad);
            Round(Inset(r, weight), fill, rad - weight);
        }

        // Compose in logical coordinates. Legacy IMGUI applies RotateAroundPivot in screen space.
        static void Rotate(float degrees, Vector2 pivot)
        {
            GUI.matrix =
                GUI.matrix
                * Matrix4x4.TRS(pivot, Quaternion.Euler(0, 0, degrees), Vector3.one)
                * Matrix4x4.Translate(-pivot);
        }

        void Line(float x, float y, float u, float v, float width, Color c)
        {
            if (Event.current.type != EventType.Repaint)
                return;
            var matrix = GUI.matrix;
            var delta = new Vector2(u - x, v - y);
            Rotate(Mathf.Atan2(delta.y, delta.x) * Mathf.Rad2Deg, new Vector2(x, y));
            Box(R(x, y - width / 2, delta.magnitude, width), c);
            GUI.matrix = matrix;
        }

        void T(
            Rect r,
            string t,
            int px,
            Color c,
            bool bold = false,
            TextAnchor anchor = TextAnchor.MiddleLeft
        )
        {
            if (Event.current.type != EventType.Repaint || string.IsNullOrEmpty(t))
                return;
            label.fontSize = px;
            label.fontStyle = bold ? FontStyle.Bold : FontStyle.Normal;
            label.normal.textColor = c;
            label.alignment = anchor;
            var content = new GUIContent(t);
            float measured = label.CalcSize(content).x;
            if (measured > r.width && measured > 0)
                label.fontSize = Math.Max(11, (int)(px * r.width / measured));
            GUI.Label(r, content, label);
        }

        float Animate(string key, bool active)
        {
            if (!motion)
                return active ? 1 : 0;
            hover.TryGetValue(key, out float f);
            if (Event.current.type == EventType.Repaint)
                hover[key] = f = Mathf.Lerp(
                    f,
                    active ? 1 : 0,
                    1 - Mathf.Exp(-18 * Time.unscaledDeltaTime)
                );
            return f;
        }

        bool Tap(Rect r)
        {
            if (!GUI.Button(r, GUIContent.none, GUIStyle.none))
                return false;
            GUI.FocusControl(null);
            numberKey = "";
            return true;
        }

        bool B(Rect r, string text, Color color = default, int size = 16)
        {
            bool hit = Tap(r);
            bool bright = color.a > 0 && color.grayscale > .51f;
            if (color.a == 0)
                color = soft;
            bool on = Hot(r);
            if (on && Input.GetMouseButton(0))
                r = Inset(r, 1);
            Round(r, on ? Color.Lerp(color, white, .13f) : color, 8);
            T(Inset(r, 3), text, size, bright ? bg : white, true, Mid);
            return hit;
        }

        string Field(Rect r, string value, int length, string key, int px = 17)
        {
            var focus = GUI.GetNameOfFocusedControl() == key;
            Stroke(
                r,
                focus ? mint
                    : Hot(r) ? muted
                    : line,
                bg,
                8
            );
            input.fontSize = px;
            GUI.SetNextControlName(key);
            return new string(
                GUI.TextField(R(r.x + 11, r.y, r.width - 22, r.height), value, length, input)
                    .Where(c => !char.IsControl(c) && c != '<' && c != '>')
                    .ToArray()
            );
        }

        void Edit(Rect r, string value, int length, string key, Action<string> set, int px = 17)
        {
            var updated = Field(r, value, length, key, px);
            if (updated != value)
            {
                MarkText(key);
                set(updated);
            }
        }

        string lastEdit;

        void MarkText(string key)
        {
            if (key != lastEdit)
            {
                Checkpoint();
                lastEdit = key;
            }
            Dirty = true;
            redo.Clear();
        }

        float Number(Rect r, float value, string key, Func<float, float> limit, float inc = .1f)
        {
            string text = numberKey == key ? buffer : Stat.F(value);
            float v = value;
            if (B(R(r.x, r.y, 34, r.height), "−"))
                v = limit(value - inc);
            var result = Field(R(r.x + 38, r.y, r.width - 76, r.height), text, 10, key, 16);
            if (GUI.GetNameOfFocusedControl() == key)
            {
                numberKey = key;
                buffer = result;
                if (
                    result != text
                    && float.TryParse(
                        result.Replace(',', '.'),
                        NumberStyles.AllowDecimalPoint | NumberStyles.AllowLeadingSign,
                        CultureInfo.InvariantCulture,
                        out var parsed
                    )
                )
                    v = limit(parsed);
            }
            else if (numberKey == key)
                numberKey = "";
            if (B(R(r.xMax - 34, r.y, 34, r.height), "+"))
                v = limit(value + inc);
            return v == value ? value : (float)Math.Round(v, 4);
        }

        void Msg(string s)
        {
            notice = s;
            until = Time.realtimeSinceStartup + 3.6f;
        }

        public void Error(Exception e)
        {
            Msg(e.Message);
            UnityEngine.Debug.LogWarning(e);
        }

        void Ask(string text, Action action)
        {
            question = text;
            pending = action;
            popup = 3;
        }

        void Checkpoint()
        {
            lastEdit = null;
            undo.Add(Data.Copy());
            redo.Clear();
            Dirty = true;
            if (undo.Count > 35)
                undo.RemoveAt(0);
            if (
                undo.Count > 2
                && undo.SelectMany(p => p.Cards)
                    .Select(c => c.Picture)
                    .Distinct()
                    .Sum(b => (long)b.Length)
                    > 72L * 1024 * 1024
            )
                undo.RemoveAt(0);
        }

        void History(bool future)
        {
            var a = future ? redo : undo;
            var b = future ? undo : redo;
            if (a.Count == 0)
                return;
            b.Add(Data.Copy());
            Data = a[a.Count - 1];
            if (
                stockEditing != null
                && !Data.Edits.Any(d => d.Id == stockEditing.Id && d.Code != null)
            )
                ReturnStock();
            a.RemoveAt(a.Count - 1);
            Dirty = true;
            lastEdit = null;
            selected = null;
            dragging = null;
            sim = null;
            popup = 0;
            GUI.FocusControl(null);
            numberKey = "";
        }

        void Navigate(int page)
        {
            stockEditing = null;
            Page = page;
            popup = tab = filter = 0;
            left = right = Vector2.zero;
            query = "";
            index = 0;
            ResetBoard();
            numberKey = "";
            lastEdit = null;
            GUI.FocusControl(null);
        }

        public void Dispose()
        {
            gallery.Clear();
            foreach (
                UnityEngine.Object t in new UnityEngine.Object[]
                {
                    font,
                    disc,
                    glow,
                    stars,
                    diamond,
                }
            )
                if (t)
                    UnityEngine.Object.Destroy(t);
        }

        Texture2D Radial(bool blur)
        {
            int n = blur ? 192 : 96;
            var t = new Texture2D(n, n, TextureFormat.RGBA32, false);
            t.wrapMode = TextureWrapMode.Clamp;
            var p = new Color32[n * n];
            for (int j = 0; j < p.Length; j++)
            {
                float x = (j % n + .5f) * 2 / n - 1,
                    y = (j / n + .5f) * 2 / n - 1,
                    r = Mathf.Sqrt(x * x + y * y);
                float a = blur
                    ? Mathf.Pow(Mathf.Clamp01(1 - r * r), 3)
                    : Mathf.Clamp01((1 - r) * n * .48f);
                p[j] = new Color(1, 1, 1, a);
            }
            t.SetPixels32(p);
            t.Apply(false, true);
            return t;
        }

        void Init()
        {
            if (label != null)
                return;
            disc = Radial(false);
            glow = Radial(true);
            diamond = new Texture2D(96, 96, TextureFormat.RGBA32, false);
            diamond.wrapMode = TextureWrapMode.Clamp;
            var mask = new Color32[96 * 96];
            for (int j = 0; j < mask.Length; j++)
            {
                float distance = Mathf.Abs(j % 96 - 47.5f) + Mathf.Abs(j / 96 - 47.5f);
                mask[j] = new Color(1, 1, 1, Mathf.Clamp01(48.5f - distance));
            }
            diamond.SetPixels32(mask);
            diamond.Apply(false, true);
            stars = new Texture2D(32, 32, TextureFormat.RGBA32, false);
            stars.wrapMode = TextureWrapMode.Repeat;
            Color32[] pixels = new Color32[1024];
            for (int i = 0; i < 1024; i++)
            {
                var x = i % 32 - 16;
                var y = i / 32 - 16;
                pixels[i] = new Color(1, 1, 1, Mathf.Clamp01(1.4f - Mathf.Sqrt(x * x + y * y)));
            }
            stars.SetPixels32(pixels);
            stars.Apply(false, true);
            font = Font.CreateDynamicFontFromOSFont(
                new[] { "Malgun Gothic", "맑은 고딕", "Arial" },
                24
            );
            label = new GUIStyle
            {
                font = font,
                clipping = TextClipping.Clip,
                richText = false,
            };
            input = new GUIStyle(label) { alignment = TextAnchor.MiddleLeft };
            input.normal.textColor =
                input.focused.textColor =
                input.active.textColor =
                input.hover.textColor =
                    white;
        }

        void Mark(float x, float y, Color color, float k = 1)
        {
            var ink = color == bg ? orange : bg;
            var mat = GUI.matrix;
            Rotate(-12, new Vector2(x, y));
            Stroke(R(x - 16 * k, y - 17 * k, 24 * k, 32 * k), color, ink, 4 * k, 2 * k);
            GUI.matrix = mat;
            Rotate(10, new Vector2(x, y));
            Round(R(x - 6 * k, y - 14 * k, 24 * k, 32 * k), color, 4 * k);
            Box(R(x - 1 * k, y, 14 * k, 3 * k), ink);
            Box(R(x + 4.5f * k, y - 5.5f * k, 3 * k, 14 * k), ink);
            GUI.matrix = mat;
        }

        static Rect LaunchRect(float k) =>
            R(Screen.width - 268 * k, Screen.height - 137 * k, 232 * k, 61 * k);

        public static bool OverLauncher(Vector2 pos)
        {
            float k = Mathf.Clamp(Screen.height / 900f, .7f, 2.6f);
            return Inset(LaunchRect(k), -4 * k).Contains(new Vector2(pos.x, Screen.height - pos.y));
        }

        public bool Launcher()
        {
            Init();
            float k = Mathf.Clamp(Screen.height / 900f, .7f, 2.6f);
            Rect r = LaunchRect(k);
            var f = Animate("launcher", Hot(r));
            r.y -= 4 * k * f;
            var col = Color.Lerp(C(0xFF991F), gold, f);
            Round(R(r.x, r.y + 4 * k, r.width, r.height), C(0x723510), 8 * k);
            Round(r, col, 8 * k);
            Mark(r.x + 33 * k, r.center.y, bg, .85f * k);
            T(R(r.x + 59 * k, r.y, 159 * k, r.height), "Card Editor", (int)(25 * k), bg, true, Mid);
            return Tap(r);
        }

        public void Draw()
        {
            Init();
            var prev = GUI.matrix;
            var enabled = GUI.enabled;
            var oldDepth = GUI.depth;
            float s = Math.Min(Screen.width / (float)W, Screen.height / (float)H);
            GUI.depth = -10000;
            Box(R(0, 0, Screen.width, Screen.height), bg);
            GUI.matrix = Matrix4x4.TRS(
                new Vector3((Screen.width - s * W) / 2, (Screen.height - s * H) / 2, 0),
                Quaternion.identity,
                new Vector3(s, s, 1)
            );
            try
            {
                var e = Event.current;
                bool typing = !string.IsNullOrEmpty(GUI.GetNameOfFocusedControl());
                if (e.type == EventType.KeyDown)
                {
                    if (e.keyCode == KeyCode.Escape)
                    {
                        e.Use();
                        if (popup != 0)
                            popup = 0;
                        else if (dragging != null)
                            CancelDrag();
                        else if (typing)
                            GUI.FocusControl(null);
                        else
                            Back();
                        return;
                    }
                    if (e.keyCode == KeyCode.Return && popup != 6)
                    {
                        GUI.FocusControl(null);
                        numberKey = "";
                        e.Use();
                    }
                    if (!typing && popup == 0 && dragging == null)
                    {
                        if (e.control && (e.keyCode == KeyCode.Z || e.keyCode == KeyCode.Y))
                        {
                            History(e.keyCode == KeyCode.Y || e.shift);
                            e.Use();
                        }
                        if (
                            Page == 1
                            && selected != null
                            && (stockEditing != null || Data.Cards.Count > 0)
                        )
                        {
                            if (e.keyCode == KeyCode.Delete)
                            {
                                DeleteNode();
                                e.Use();
                            }
                            else if (e.control && e.keyCode == KeyCode.D)
                            {
                                Duplicate();
                                e.Use();
                            }
                        }
                    }
                }
                if (e.type == EventType.MouseDown)
                {
                    numberKey = "";
                    lastEdit = null;
                }
                bool modal = popup != 0;
                GUI.enabled = !modal && dragging == null;
                Header();
                if (Page == 0)
                    Home();
                else if (Page == 1)
                    Custom();
                else
                    Originals();
                Box(R(22, 852, 1476, 1), soft);
                Circle(35, 876, 4, Dirty ? gold : mint);
                T(
                    R(50, 858, 520, 36),
                    Dirty ? "적용 전 변경 사항" : "적용된 팩   " + ActiveCode,
                    14,
                    Dirty ? gold : muted,
                    true
                );
                if (Page == 0 && Time.realtimeSinceStartup >= until)
                {
                    T(
                        R(345, 856, 452, 40),
                        "적용 중   ·   커스텀 "
                            + Registered
                            + "장"
                            + (
                                Offers > 0
                                    ? "      실제 등장   " + CustomOffers + " / " + Offers
                                    : ""
                            ),
                        15,
                        Registered == 0 ? muted : mint,
                        true,
                        End
                    );
                    if (B(R(830, 857, 165, 38), "추첨 확인", soft, 15))
                        Msg(Trial());
                }
                T(R(1202, 858, 288, 36), "Powered By Kixha's R.Q.H", 14, muted, false, End);
                GUI.enabled = true;
                if (modal && popup != 0)
                    Modal();
                if (Time.realtimeSinceStartup < until)
                {
                    if (Page == 0)
                    {
                        Round(R(361, 857, 798, 38), soft, 10);
                        T(R(375, 857, 770, 38), notice, 16, gold, true, Mid);
                    }
                    else
                    {
                        Round(R(384, 825, 752, 54), gold, 16);
                        T(R(402, 825, 716, 54), notice, 17, bg, true, Mid);
                    }
                }
            }
            catch (ExitGUIException)
            {
                throw;
            }
            catch (Exception e)
            {
                Error(e);
            }
            finally
            {
                GUI.matrix = prev;
                GUI.enabled = enabled;
                GUI.depth = oldDepth;
            }
        }

        void Back()
        {
            if (stockEditing != null)
                ReturnStock();
            else if (Page != 0)
                Navigate(0);
            else if (Dirty)
                Ask("변경한 카드팩을 적용하고 닫을까요?", () =>
                {
                    Apply(Data.Copy());
                    priorEdits.Clear();
                    Dirty = false;
                    Close();
                });
            else
                Close();
        }

        void Header()
        {
            Box(R(0, 0, W, 82), panel);
            Box(R(0, 81, W, 1), line);
            if (Page == 0)
            {
                Mark(47, 40, orange, 1.12f);
                T(R(81, 9, 225, 61), "Card Editor", 27, white, true);
            }
            else
            {
                if (B(R(24, 19, 80, 43), "‹  홈"))
                {
                    Navigate(0);
                    return;
                }
                T(R(124, 10, 190, 58), Page == 1 ? "블록 작업대" : "기존 카드", 23, white, true);
            }
            Edit(R(318, 18, 265, 45), Data.Title, 40, "pack", v => Data.Title = v, 18);
            if (B(R(593, 18, 90, 45), "+ 새 팩"))
                Ask("새 카드팩을 만들까요?", () =>
                {
                    Checkpoint();
                    Data = new Pack();
                    priorEdits.Clear();
                    Navigate(0);
                });
            if (B(R(711, 18, 64, 45), "↶", undo.Count == 0 ? panel : soft, 24))
                History(false);
            if (B(R(781, 18, 64, 45), "↷", redo.Count == 0 ? panel : soft, 24))
                History(true);
            if (B(R(876, 18, 106, 45), "Import"))
                Import();
            if (B(R(990, 18, 130, 45), "내보내기", soft))
            {
                var bytes = Data.EditorBytes();
                string path = Files.Pick(false, Data.Title);
                if (path != null)
                {
                    Pack.Save(path, bytes);
                    Msg("저장 완료    " + System.IO.Path.GetFileName(path));
                }
            }
            if (B(R(1130, 18, 187, 45), "저장 및 적용", mint, 17))
            {
                Apply(Data.Copy());
                priorEdits.Clear();
                Dirty = false;
                Msg("게임에 적용했습니다    " + ActiveCode);
            }
            if (B(R(1327, 18, 100, 45), motion ? "모션 켬" : "모션 끔", soft, 14))
                motion = !motion;
            if (B(R(1440, 18, 54, 45), "×", soft, 26))
            {
                stockEditing = null;
                Page = 0;
                Back();
            }
        }

        void Import()
        {
            string path = Files.Pick();
            if (path == null)
                return;
            var pack = Pack.Load(path);
            Plugin.UpgradeSources(pack, Library);
            Action load = () =>
            {
                Apply(pack.Copy());
                Checkpoint();
                Data = pack;
                priorEdits.Clear();
                Dirty = false;
                Navigate(0);
                gallery.Clear();
                Msg("가져오기 완료    " + ActiveCode);
            };
            if (Dirty)
                Ask("현재 편집을 멈추고 가져온 팩을 적용할까요?", load);
            else
                load();
        }

        void HeroArt(int i, float x, float y, Color ac, float f)
        {
            float t = motion ? Time.realtimeSinceStartup : 0;
            Tex(R(x - 220, y - 178, 440, 356), glow, Fade(ac, .17f + .12f * f));
            var old = GUI.matrix;
            for (int j = 0; j < 20; j++)
            {
                float a = 6.283f * j / 20 + t * .035f;
                float d = 124 + 21 * Mathf.Sin(j * 133);
                float px = x + Mathf.Cos(a) * d * 1.21f,
                    py = y + Mathf.Sin(a) * d * .82f;
                Circle(px, py, j % 4 == 0 ? 3 : 1.6f, Fade(ac, .5f));
            }
            y += Mathf.Sin(t * 1.6f + i) * 4 - f * 6;
            if (i == 0)
            {
                for (int n = -1; n <= 1; n++)
                {
                    Rotate(n * (20 + 5 * f) - 5, new Vector2(x, y + 95));
                    Stroke(
                        R(x - 66, y - 97, 132, 185),
                        n == 1 ? ac : Color.Lerp(bg, ac, .68f),
                        C(0x122D2E),
                        13,
                        3
                    );
                    if (n == 1)
                    {
                        Circle(x, y - 14, 42, ac);
                        Box(R(x - 24, y - 18, 48, 8), bg);
                        Box(R(x - 4, y - 38, 8, 48), bg);
                        Round(R(x - 38, y + 49, 76, 5), ac, 3);
                        Round(R(x - 22, y + 62, 44, 4), ac, 2);
                    }
                    GUI.matrix = old;
                }
            }
            else if (i == 1)
            {
                for (int j = 0; j < 3; j++)
                {
                    Rotate(-8 + j * 8, new Vector2(x, y + 35));
                    Stroke(R(x - 53, y - 86 - j * 8, 106, 131), ac, C(0x302844), 12, 3);
                    GUI.matrix = old;
                }
                Line(x, y - 64, x, y + 10, 10, ac);
                Line(x - 30, y - 17, x + 3, y + 15, 10, ac);
                Line(x + 30, y - 17, x - 3, y + 15, 10, ac);
                Round(R(x - 92, y + 34, 184, 51), ac, 11);
                Round(R(x - 39, y + 48, 78, 9), bg, 4);
            }
            else
            {
                Rotate(9 - f * 6, new Vector2(x, y));
                Stroke(R(x - 98, y - 94, 196, 188), ac, C(0x39241F), 21, 3);
                for (int j = 0; j < 3; j++)
                {
                    float u = x - 52 + 52 * j,
                        v = y + new[] { -29, 32, -9 }[j] + Mathf.Sin(t * 2 + j) * 6;
                    Round(R(u - 4, y - 61, 8, 122), C(0x965139), 4);
                    Round(R(u - 4, v, 8, y + 61 - v), ac, 4);
                    Circle(u, v, 16, ac);
                    Circle(u, v, 7, bg);
                }
                GUI.matrix = old;
            }
        }

        void Home()
        {
            T(R(53, 109, 770, 73), Data.Title, 42, white, true);
            T(
                R(860, 125, 604, 53),
                "커스텀  " + Data.Cards.Count + "     /     기존 카드 수정  " + Data.Edits.Count,
                19,
                muted,
                true,
                End
            );
            for (int i = 0; i < 3; i++)
            {
                Rect r = R(52 + i * 480, 215, 456, 393);
                float f = Animate("hero" + i, Hot(r));
                r.y -= f * 6;
                Color ac = new[] { mint, purple, orange }[i];
                Stroke(r, Color.Lerp(line, ac, f), Color.Lerp(panel, ac, f * .06f), 24, 2);
                HeroArt(i, r.center.x, r.y + 151, ac, f);
                T(
                    R(r.x + 29, r.y + 289, 330, 67),
                    new[] { "새 카드 추가", "Import", "기존 카드 수정" }[i],
                    32,
                    white,
                    true
                );
                Circle(r.xMax - 58, r.y + 325, 26, ac);
                T(R(r.xMax - 84, r.y + 296, 52, 52), "→", 26, bg, true, Mid);
                if (Tap(r))
                {
                    if (i == 1)
                        Import();
                    else
                        Navigate(i == 0 ? 1 : 2);
                    return;
                }
            }
            Stroke(R(52, 640, 1416, 175), line, panel, 20);
            T(
                R(86, 661, 320, 40),
                Dirty ? "편집 중인 카드 목록" : "매치 카드 목록",
                19,
                muted,
                true
            );
            T(R(86, 698, 340, 86), (Library.Count + Data.Cards.Count) + "장", 41, white, true);
            for (int j = 0; j < 3; j++)
            {
                var count =
                    Library.Count(o => o.Rarity == j) + Data.Cards.Count(c => c.Rarity == j);
                float x = 445 + j * 340;
                Box(R(x - 37, 675, 1, 104), line);
                Circle(x + 7, 695, 6, rColors[j]);
                T(R(x + 25, 675, 235, 40), rarities[j], 18, rColors[j], true);
                T(R(x, 712, 250, 65), count + "장", 29, white, true);
            }
        }

        void Originals()
        {
            Round(R(24, 105, 366, 726), panel, 18);
            Round(R(408, 105, 1088, 726), panel, 18);
            T(R(45, 119, 182, 47), "카드 목록", 22, white, true);
            T(R(230, 119, 136, 47), Library.Count + " 장", 16, muted, true, End);
            var q = Field(R(42, 177, 328, 45), query, 48, "stocksearch");
            if (query.Length == 0 && GUI.GetNameOfFocusedControl() != "stocksearch")
                T(R(58, 177, 280, 45), "이름으로 검색", 16, muted);
            if (query != q)
            {
                query = q;
                index = 0;
                left = right = Vector2.zero;
            }
            for (int j = 0; j < 2; j++)
                if (
                    B(
                        R(42 + j * 169, 234, 159, 39),
                        j == 0 ? "전체" : "팩에 추가됨  " + Data.Edits.Count,
                        filter == j ? orange : soft
                    )
                )
                {
                    filter = j;
                    index = 0;
                    left = right = Vector2.zero;
                }
            var entries = Library
                .Where(o =>
                    (filter == 0 || Data.Edits.Exists(d => d.Id == o.Id))
                    && (
                        o.Title.IndexOf(query, StringComparison.OrdinalIgnoreCase) >= 0
                        || o.Id.IndexOf(query, StringComparison.OrdinalIgnoreCase) >= 0
                    )
                )
                .OrderBy(o => o.Title)
                .ToList();
            index = Mathf.Clamp(index, 0, Math.Max(0, entries.Count - 1));
            left = GUI.BeginScrollView(
                R(40, 289, 337, 519),
                left,
                R(0, 0, 312, Math.Max(518, entries.Count * 52))
            );
            for (int i = 0; i < entries.Count; i++)
            {
                var item = entries[i];
                Rect r = R(0, i * 52, 309, 47);
                bool inPack = Data.Edits.Any(d => d.Id == item.Id);
                if (i == index || Hot(r))
                    Round(r, i == index ? C(0x493026) : soft);
                if (i == index)
                    Round(R(0, r.y + 7, 4, 33), orange, 2);
                T(R(18, r.y, 243, 47), item.Title, 17, i == index ? orange : white, true);
                if (inPack)
                    T(R(262, r.y, 35, 47), "✓", 18, mint, true, Mid);
                if (Tap(r))
                {
                    index = i;
                    numberKey = "";
                    GUI.FocusControl(null);
                    right.y = 0;
                    tab = 0;
                }
            }
            GUI.EndScrollView();
            if (entries.Count == 0)
            {
                T(
                    R(470, 339, 935, 80),
                    filter == 1 ? "팩에 추가한 카드가 없습니다" : "검색 결과가 없습니다",
                    24,
                    muted,
                    true,
                    Mid
                );
                return;
            }
            var o = entries[index];
            var edit = Data.Edits.Find(c => c.Id == o.Id);
            T(R(442, 121, 334, 64), o.Title, Size(o.Title, 28) > 330 ? 19 : 28, white, true);
            B(R(929, 131, 139, 47), "수치 수정", orange);
            if (B(R(1077, 131, 139, 47), "코드 수정", soft))
            {
                OpenStock(o);
                return;
            }
            var active = edit?.Values() ?? new Dictionary<int, float>();
            float Value(int k) =>
                active.TryGetValue(k, out var value) ? value
                : edit?.Code != null ? Stat.All[k].Default
                : o.Values[k];
            bool Changed(int k) => Value(k) != o.Values[k];
            if (
                B(
                    R(1260, 131, 203, 47),
                    edit == null ? "+  팩에 추가" : "팩에서 제외",
                    edit == null ? mint : orange
                )
            )
            {
                Checkpoint();
                if (edit == null)
                    Data.Edits.Add(o.Materialize(null));
                else
                    Data.Edits.Remove(edit);
                priorEdits.Remove(o.Id);
                return;
            }
            for (int i = 0; i < 5; i++)
                if (
                    B(
                        R(441 + i * 158, 200, 146, 41),
                        new[]
                        {
                            "전체",
                            "무기",
                            "캐릭터",
                            "방어",
                            "변경  " + o.Values.Keys.Count(Changed),
                        }[i],
                        tab == i ? white : soft
                    )
                )
                {
                    tab = i;
                    right.y = 0;
                }
            if (B(R(784, 131, 136, 47), "원본 연결", paint[10], 16))
            {
                LinkOriginal(o);
                return;
            }
            if (B(R(1245, 200, 218, 41), "새 카드로 복제", mint, 16))
            {
                CloneStock(o, edit);
                return;
            }
            if (B(R(1245, 252, 218, 41), "원본에 적용", soft, 16))
            {
                ApplyStock(o, edit);
                return;
            }
            var ids = o
                .Values.Keys.Where(k =>
                    tab == 0
                    || tab == 4 && Changed(k)
                    || tab > 0
                        && tab < 4
                        && Stat.All[k].Group
                            == new[] { "", "Gun", "CharacterStatModifiers", "Block" }[tab]
                )
                .OrderByDescending(k => Math.Abs(o.Values[k] - Stat.All[k].Default) > .0001f)
                .ThenBy(k => k)
                .ToList();
            foreach (var a in new[] { (455, "특성"), (785, "기본값"), (978, "적용값") })
                T(R(a.Item1, 255, 170, 39), a.Item2, 15, muted, true);
            right = GUI.BeginScrollView(
                R(439, 302, 1038, 505),
                right,
                R(0, 0, 1010, Math.Max(504, ids.Count * 69))
            );
            for (int i = 0; i < ids.Count; i++)
            {
                int id = ids[i];
                var st = Stat.All[id];
                float raw = o.Values[id];
                bool changed = Changed(id);
                int y = i * 69;
                Round(R(0, y, 1009, 61), !changed ? C(0x1C2334) : C(0x323037), 9);
                Circle(
                    22,
                    y + 31,
                    5,
                    st.Group == "Gun" ? orange
                        : st.Group == "Block" ? blue
                        : mint
                );
                T(R(41, y, 266, 61), st.Name, 18, white, true);
                T(R(345, y, 130, 61), st.Show(raw), 18, muted);
                T(R(482, y, 38, 61), changed ? "→" : "", 20, orange, true);
                float cur = Value(id);
                T(R(539, y, 36, 61), st.Multiply ? "×" : "+", 20, changed ? orange : white, true);
                float v = Number(
                    R(574, y + 9, 233, 43),
                    cur,
                    "s" + id,
                    st.Limit,
                    st.Integer ? 1 : .05f
                );
                if (st.Multiply && B(R(814, y + 9, 55, 43), "±", soft, 20))
                    v = -cur;
                if (B(R(876, y + 9, 116, 43), "초기화", soft, 15))
                    v = raw;
                if (v != cur)
                {
                    MarkText("s" + id);
                    edit = OpenNumbers(o, edit);
                    edit.SetNumber(id, v);
                }
            }
            GUI.EndScrollView();
            if (ids.Count == 0)
                T(
                    R(480, 465, 925, 60),
                    tab == 4 ? "변경한 특성이 없습니다" : "이 분류에 해당하는 특성이 없습니다",
                    19,
                    muted,
                    true,
                    Mid
                );
        }

        void Modal()
        {
            Box(R(0, 0, W, H), new Color(.02f, .025f, .05f, .83f));
            if (popup == 3)
            {
                Stroke(R(415, 300, 690, 297), line, panel, 22);
                T(R(447, 333, 626, 64), question, 24, white, true, Mid);
                if (
                    question.StartsWith("변경한")
                    && B(R(625, 413, 270, 39), "적용 없이 닫기", soft, 16)
                )
                {
                    popup = 0;
                    Close();
                    return;
                }
                if (B(R(454, 496, 292, 56), "취소"))
                    popup = 0;
                if (B(R(773, 496, 292, 56), "확인", mint))
                {
                    popup = 0;
                    pending();
                }
                return;
            }
            if (popup == 6)
            {
                EditBlock();
                return;
            }
            if (popup == 5)
            {
                Stroke(R(266, 167, 988, 564), line, panel, 24);
                T(R(304, 197, 716, 50), "시작할 카드 선택", 27, white, true);
                if (B(R(1140, 197, 74, 44), "닫기"))
                    popup = 0;
                for (int i = 0; i < 5; i++)
                {
                    int x = 305 + i * 184;
                    var r = R(x, 277, 168, 326);
                    Color a = new[] { white, mint, blue, orange, gold }[i];
                    Stroke(r, Hot(r) ? a : line, Hot(r) ? soft : bg, 16, 2);
                    if (i > 0)
                        GUI.DrawTexture(
                            R(x + 10, 311, 148, 148),
                            gallery.Get(new Design { Art = new[] { 0, 3, 0, 1, 2 }[i] })
                        );
                    else
                        T(R(x, 303, 168, 154), "+", 70, white, true, Mid);
                    T(
                        R(x + 7, 473, 154, 52),
                        new[] { "빈 카드", "에너지 회로", "반사 궤도", "비상 착륙", "혜성 폭풍" }[
                            i
                        ],
                        19,
                        a,
                        true,
                        Mid
                    );
                    T(
                        R(x + 10, 521, 148, 54),
                        new[]
                        {
                            "직접 조립",
                            "변수 · 분기",
                            "도탄 · 명중",
                            "방어 · 체력",
                            "탄창 · 발사",
                        }[i],
                        15,
                        muted,
                        false,
                        Mid
                    );
                    if (Tap(r))
                    {
                        NewCard(i);
                        return;
                    }
                }
                if (B(R(306, 631, 908, 56), "기본 예제 3장 한 번에 추가", soft))
                {
                    if (Data.Cards.Count > 97)
                    {
                        Msg("카드팩은 100장까지 가능합니다.");
                        return;
                    }
                    Checkpoint();
                    foreach (var d in Pack.Sample().Cards)
                    {
                        d.Title = Unique(d.Title);
                        Data.Cards.Add(d);
                    }
                    index = Data.Cards.Count - 3;
                    popup = 0;
                    ResetBoard();
                }
                return;
            }
            if (popup == 4)
            {
                Stroke(R(349, 123, 822, 654), line, panel, 22);
                T(
                    R(388, 143, 480, 58),
                    "내 카드   " + Data.Cards.Count + " / 100",
                    24,
                    white,
                    true
                );
                if (B(R(922, 150, 112, 44), "+  새 카드", mint))
                    popup = 5;
                if (B(R(1046, 150, 88, 44), "닫기"))
                    popup = 0;
                left = GUI.BeginScrollView(
                    R(388, 218, 749, 526),
                    left,
                    R(0, 0, 721, Math.Max(525, Data.Cards.Count * 86))
                );
                for (int i = 0; i < Data.Cards.Count; i++)
                {
                    var d = Data.Cards[i];
                    var r = R(0, i * 86, 714, 77);
                    Round(r, Hot(r) ? soft : bg, 12);
                    if (r.yMax >= left.y && r.y < left.y + 526)
                        GUI.DrawTexture(
                            R(9, r.y + 7, 63, 63),
                            gallery.Get(d),
                            ScaleMode.ScaleToFit
                        );
                    T(R(92, r.y, 359, 77), d.Title, 19, i == index ? mint : white, true);
                    T(R(470, r.y, 114, 77), rarities[d.Rarity], 16, rColors[d.Rarity], true, Mid);
                    T(
                        R(596, r.y, 96, 77),
                        i == index ? "편집 중" : "열기  →",
                        16,
                        muted,
                        true,
                        Mid
                    );
                    if (Tap(r))
                    {
                        index = i;
                        popup = 0;
                        ResetBoard();
                    }
                }
                GUI.EndScrollView();
            }
        }
    }
}
