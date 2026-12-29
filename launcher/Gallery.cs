using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace Sts2Launcher
{
    // Lower-case names: they are the keys in gallery.json and character.json.
    /// <summary>Two archives next to a character: cards and items (small), animations (larger, fetched afterwards).</summary>
    public class GalleryRef { public string data = "", data_sha256 = "", motion = "", motion_sha256 = ""; public long data_size, motion_size; }
    public class Tip { public string title = "", text = ""; }
    public class DeckLine { public string id = ""; public int count = 1; }
    public class GCard
    {
        public string id = "", name = "", type = "", rarity = "", target = "", cost = "", cost_up = "", star = "", star_up = "", text = "", text_up = "", img = "";
        public int chains, chains_up, steam, steam_up, ammo, ammo_up;
        public bool mp, can_upgrade; public List<string> keywords = new List<string>(); public List<Tip> tips = new List<Tip>(), tips_up = new List<Tip>();
    }
    public class GItem { public string id = "", name = "", rarity = "", text = "", flavor = "", img = ""; public List<Tip> tips = new List<Tip>(); }
    public class GClip { public string name = "", file = ""; public double fps = 30; public int count, cols, w, h, x, y; public bool loop; }
    /// <summary>Written by hand by the author, characters/[Id]/about.json. Everything in it is optional.</summary>
    public class About
    {
        public string story = "";
        /// <summary>Ending of the animation names: name of the form. The first form has the empty ending.</summary>
        public Dictionary<string, string> forms = new Dictionary<string, string>();
        /// <summary>Ending of a form: the animation of turning into it.</summary>
        public Dictionary<string, string> enter = new Dictionary<string, string>();
        public Dictionary<string, string> clips = new Dictionary<string, string>();
        public List<Tip> mechanics = new List<Tip>();
    }
    public class GalleryData
    {
        public int format = 1, hp, gold, energy;
        public string id = "", mod = "", name = "", description = "", color = "";
        public List<DeckLine> deck = new List<DeckLine>(); public List<string> start_relics = new List<string>();
        public List<GCard> cards = new List<GCard>(); public List<GItem> relics = new List<GItem>(), potions = new List<GItem>();
        public List<GClip> clips = new List<GClip>(); public Dictionary<string, string> icons = new Dictionary<string, string>(); public About about = new About();
    }

    /// <summary>What the page of a character shows, unpacked in the launcher's cache.</summary>
    public class Gallery
    {
        public const string Mod = "LauncherGallery"; const double MotionScale = .8;
        public string Dir; public GalleryData Data;
        public bool HasMotion => Data.clips.Count > 0 && Directory.Exists(Path.Combine(Dir, "anim"));

        static string Root => Path.Combine(Files.Data, "cache", "gallery");
        static string Remote(Hero h) => Path.Combine(Root, h.id + "-" + h.gallery.data_sha256.Substring(0, Math.Min(16, h.gallery.data_sha256.Length)));
        static string Local(string id, string version) => Path.Combine(Root, "local-" + id + "-" + version);

        public static bool Published(Hero h) => h.gallery != null;
        /// <summary>From the cache, else from the author's repository. Null: the author has published nothing and nothing was read from the game.</summary>
        public static async Task<Gallery> Load(Hero h, InstalledMod m, Action<string, double> say)
        {
            if (!Published(h)) { var here = m == null || !Files.GoodPath(m.Version) ? null : Local(h.id, m.Version); return here != null && File.Exists(Path.Combine(here, "gallery.json")) ? await Task.Run(() => Open(here)) : null; }
            var dir = Remote(h);
            if (!File.Exists(Path.Combine(dir, "gallery.json")))
            {
                foreach (var old in Directory.Exists(Root) ? Directory.GetDirectories(Root, h.id + "-*") : new string[0]) try { Directory.Delete(old, true); } catch (Exception e) { Files.Log("gallery: " + e.Message); }
                await Fetch(h, h.gallery.data, h.gallery.data_sha256, h.gallery.data_size, dir, say);
            }
            return await Task.Run(() => Open(dir));
        }
        /// <summary>The animations are larger: they come after the page is already on screen.</summary>
        public async Task LoadMotion(Hero h, Action<string, double> say)
        {
            if (HasMotion || Data.clips.Count == 0 || h.gallery == null || h.gallery.motion == "") return;
            await Fetch(h, h.gallery.motion, h.gallery.motion_sha256, h.gallery.motion_size, Path.Combine(Dir, "anim"), say);
        }
        static async Task Fetch(Hero h, string path, string sha, long size, string to, Action<string, double> say)
        {
            var temp = Path.Combine(Root, ".get-" + Guid.NewGuid().ToString("N")); Directory.CreateDirectory(temp); long done = 0;
            try
            {
                var zip = Path.Combine(temp, "a.zip");
                using (var f = File.Create(zip)) await new Source(h.From).Fetch(path, f, n => { done += n; say("", size > 0 ? Math.Min(1, (double)done / size) : -1); });
                if (!string.Equals(await Task.Run(() => Files.Hash(zip)), sha, StringComparison.OrdinalIgnoreCase)) throw new Oops("Картки завантажилися з помилкою. Спробуй ще раз пізніше.");
                await Task.Run(() => { Launcher.Unzip(zip, Path.Combine(temp, "x")); if (Directory.Exists(to)) Directory.Delete(to, true); Directory.CreateDirectory(Path.GetDirectoryName(to)); Directory.Move(Path.Combine(temp, "x"), to); });
            }
            finally { try { Directory.Delete(temp, true); } catch (Exception e) { Files.Log("gallery temp: " + e.Message); } }
        }
        static readonly System.Text.RegularExpressions.Regex PriceLine = new System.Text.RegularExpressions.Regex(@"^\[gold\](?:Ціна в Ланцюгах|(?:Chain cost|Cost in Chains))\s*[—–:-]\s*(\d+|X)\[/gold\]\s*", System.Text.RegularExpressions.RegexOptions.IgnoreCase);
        /// <summary>The card shows its price in chains as a badge. Published cards also carry it as the first line of the text: the line goes, and its number is used when the card has none.</summary>
        internal static string TakePrice(string text, ref int chains)
        {
            var m = PriceLine.Match(text ?? ""); if (!m.Success) return text;
            if (chains == 0) chains = m.Groups[1].Value.ToUpperInvariant() == "X" ? -1 : int.Parse(m.Groups[1].Value);
            return text.Substring(m.Length);
        }
        static Gallery Open(string dir)
        {
            var d = Json.Read<GalleryData>(File.ReadAllText(Path.Combine(dir, "gallery.json")));
            if (d == null || d.format > 1) throw new Oops("Ці картки потребують новішої версії лаунчера.");
            d.about = d.about ?? new About(); d.about.forms = d.about.forms ?? new Dictionary<string, string>(); d.about.enter = d.about.enter ?? new Dictionary<string, string>(); d.about.clips = d.about.clips ?? new Dictionary<string, string>(); d.about.mechanics = d.about.mechanics ?? new List<Tip>();
            d.cards = d.cards ?? new List<GCard>(); d.relics = d.relics ?? new List<GItem>(); d.potions = d.potions ?? new List<GItem>(); d.icons = d.icons ?? new Dictionary<string, string>(); d.deck = d.deck ?? new List<DeckLine>(); d.start_relics = d.start_relics ?? new List<string>();
            d.clips = (d.clips ?? new List<GClip>()).Where(c => Files.GoodPath(c.file) && c.count > 0 && c.count < 1000 && c.cols > 0 && c.w > 0 && c.h > 0 && c.w < 4000 && c.h < 4000 && c.fps > 0).ToList();
            foreach (var c in d.cards) { c.tips = c.tips ?? new List<Tip>(); c.tips_up = c.tips_up ?? c.tips; c.keywords = c.keywords ?? new List<string>(); c.text = TakePrice(c.text, ref c.chains); c.text_up = TakePrice(c.text_up, ref c.chains_up); }
            foreach (var c in d.relics.Concat(d.potions)) c.tips = c.tips ?? new List<Tip>();
            return new Gallery { Dir = dir, Data = d };
        }

        // ---------- pictures ----------
        readonly Dictionary<string, BitmapSource> _pictures = new Dictionary<string, BitmapSource>();
        /// <summary>May be called from any thread; the picture is frozen. Null when it is missing or damaged.</summary>
        public BitmapSource Picture(string file, int width = 0)
        {
            if (string.IsNullOrEmpty(file)) return null; var key = file + "|" + width;
            lock (_pictures) { BitmapSource have; if (_pictures.TryGetValue(key, out have)) return have; }
            BitmapSource b = null;
            try { if (Files.GoodPath(file) && File.Exists(Path.Combine(Dir, file))) b = Read(Path.Combine(Dir, file), width); } catch (Exception e) { Files.Log("picture " + file + ": " + e.Message); }
            lock (_pictures) _pictures[key] = b; return b;
        }
        public static BitmapSource Read(string file, int width = 0)
        {
            var b = new BitmapImage(); b.BeginInit(); b.CacheOption = BitmapCacheOption.OnLoad; b.CreateOptions = BitmapCreateOptions.IgnoreImageCache; if (width > 0) b.DecodePixelWidth = width; b.UriSource = new Uri(file); b.EndInit(); b.Freeze(); return b;
        }
        static readonly List<KeyValuePair<string, BitmapSource[]>> _clips = new List<KeyValuePair<string, BitmapSource[]>>();
        /// <summary>All frames of an animation. A few recent ones stay in memory.</summary>
        public Task<BitmapSource[]> Frames(GClip c) => Task.Run(() =>
        {
            var file = Path.Combine(Dir, c.file); lock (_clips) { var i = _clips.FindIndex(x => x.Key == file); if (i >= 0) { var x = _clips[i]; _clips.RemoveAt(i); _clips.Add(x); return x.Value; } }
            var color = new FormatConvertedBitmap(Read(file), PixelFormats.Bgr32, null, 0); var mask = new FormatConvertedBitmap(Read(Path.ChangeExtension(file, ".a.jpg")), PixelFormats.Gray8, null, 0);
            color.Freeze(); mask.Freeze();
            var frames = new BitmapSource[c.count];
            Parallel.For(0, c.count, new ParallelOptions { MaxDegreeOfParallelism = 4 }, i =>
            {
                var r = new Int32Rect(i % c.cols * c.w, i / c.cols * c.h, c.w, c.h); var p = new byte[c.w * c.h * 4]; var a = new byte[c.w * c.h];
                color.CopyPixels(r, p, c.w * 4, 0); mask.CopyPixels(r, a, c.w, 0);
                for (int k = 0, q = 0; k < a.Length; k++, q += 4)
                {   // the colour is stored already multiplied by the opacity
                    byte o = a[k] < 6 ? (byte)0 : a[k]; if (p[q] > o) p[q] = o; if (p[q + 1] > o) p[q + 1] = o; if (p[q + 2] > o) p[q + 2] = o; p[q + 3] = o;
                }
                var b = BitmapSource.Create(c.w, c.h, 96, 96, PixelFormats.Pbgra32, null, p, c.w * 4); b.Freeze(); frames[i] = b;
            });
            lock (_clips) { _clips.Add(new KeyValuePair<string, BitmapSource[]>(file, frames)); if (_clips.Count > 5) _clips.RemoveAt(0); }
            return frames;
        });

        // ---------- reading a character out of the game ----------
        static CancellationTokenSource _stop; static Task _reading; static Action _undo;
        /// <summary>The game's engine is being read out of sight right now.</summary>
        public static bool Reading => _stop != null;
        /// <summary>Ends the reading, if there is one, and waits until the mods are as they were.</summary>
        public static async Task Stop() { var t = _reading; _stop?.Cancel(); if (t != null) try { await t; } catch { } }
        /// <summary>The window is closing: there is no time to wait, the engine ends with the launcher.</summary>
        public static void Abandon() { _stop?.Cancel(); for (int i = 0; i < 25 && _undo != null; i++) { Thread.Sleep(100); try { _undo?.Invoke(); } catch { } } }
        /// <summary>A helper left behind by a reading that was cut off.</summary>
        public static void Sweep(Launcher l) { try { if (!Reading && Launcher.IsGame(l.Set.Game) && !Launcher.Running() && Directory.Exists(Path.Combine(l.Mods, Mod))) Directory.Delete(Path.Combine(l.Mods, Mod), true); } catch (Exception e) { Files.Log("gallery sweep: " + e.Message); } }
        static Task<string> Export(Launcher l, string id, Action<string, double> say, bool all)
        {
            if (Reading) throw new Oops("Лаунчер уже зчитує картки. Зачекай, доки він закінчить."); var t = Export2(l, id, say, all); _reading = t; return t;
        }
        /// <summary>The game's engine works out of sight with the helper mod: one copy writes the cards, another draws the animations. Returns the folder with the raw export.</summary>
        static async Task<string> Export2(Launcher l, string id, Action<string, double> say, bool all)
        {
            if (!Launcher.IsGame(l.Set.Game)) throw new Oops("Гру не знайдено. Вкажи теку Slay the Spire 2 у налаштуваннях."); var m = l.Installed().FirstOrDefault(x => x.Id == id); if (m == null) throw new Oops("Спершу завантаж цього персонажа.");
            var stop = _stop = new CancellationTokenSource(); bool was = m.On; var to = Path.Combine(Root, ".export"); var mod = Path.Combine(l.Mods, Mod);
            _undo = () => { if (Directory.Exists(mod)) Directory.Delete(mod, true); l.Turn(m, was); _undo = null; };
            try
            {
                if (Directory.Exists(to)) Directory.Delete(to, true); foreach (var part in new[] { "cards", "clips" }) Directory.CreateDirectory(Path.Combine(to, part));
                l.Turn(m, true); Directory.CreateDirectory(mod); Launcher.Embedded(Mod + ".dll", mod); Launcher.Embedded(Mod + ".json", mod);
                say("Зчитую картки й анімації у фоні…", -1); var mods = new[] { id, Mod };
                Func<string, bool, Task> read = (part, draw) => Quiet.Run(l.Set.Game, $"launcher-gallery \"{Path.Combine(to, part)}\" {id} {part}", draw, l.Set.Driver, mods, "read-" + part + ".log", stop.Token);
                var clips = read("clips", true); try { await read("cards", false); } catch { stop.Cancel(); try { await clips; } catch { } throw; }
                if (!File.Exists(Path.Combine(to, "cards", "finished.txt"))) { stop.Cancel(); try { await clips; } catch { } throw new Oops("Гра не віддала карток. Перевір, чи персонаж підходить до твоєї версії гри. Подробиці в LauncherData\\read-cards.log."); }
                var from = Pick(Path.Combine(to, "cards"), id); say("Картки вже є, домальовую анімації…", -1);
                try
                {
                    await clips; var moving = Pick(Path.Combine(to, "clips"), id); var d = Json.Read<GalleryData>(File.ReadAllText(Path.Combine(from, "gallery.json")));
                    d.clips = Json.Read<GalleryData>(File.ReadAllText(Path.Combine(moving, "gallery.json"))).clips; var anim = Path.Combine(from, "anim"); if (Directory.Exists(anim)) Directory.Delete(anim, true); Directory.Move(Path.Combine(moving, "anim"), anim);
                    File.WriteAllText(Path.Combine(from, "gallery.json"), Json.Write(d));
                }
                catch (Exception e) when (!all && !(e is OperationCanceledException)) { Files.Log("no animations: " + e); } // the cards are worth showing without them
                return Path.Combine(to, "cards");
            }
            catch (OperationCanceledException) { throw new Oops("Зчитування зупинено."); }
            finally
            {
                for (int i = 0; i < 10 && _undo != null; i++) try { _undo(); } catch (Exception e) { if (i == 9) Files.Log("gallery mod: " + e.Message); await Task.Delay(300); }
                _undo = null; _stop = null; _reading = null;
            }
        }
        static string Pick(string export, string id)
        {
            foreach (var f in Directory.GetDirectories(export).Select(d => Path.Combine(d, "gallery.json")).Where(File.Exists))
                if (string.Equals(Json.Read<GalleryData>(File.ReadAllText(f)).mod, id, StringComparison.OrdinalIgnoreCase)) return Path.GetDirectoryName(f);
            throw new Oops("Гра не знайшла в цьому моді персонажа.");
        }
        /// <summary>For characters whose author has published no cards: read them from the installed mod, for this computer only.</summary>
        public static async Task ReadHere(Launcher l, Hero h, Action<string, double> say)
        {
            var raw = await Export(l, h.id, say, false); var m = l.Installed().First(x => x.Id == h.id); if (!Files.GoodPath(m.Version)) throw new Oops("Неправильний номер версії мода: " + m.Version);
            say("Готую картинки…", -1); await Task.Run(() => { var to = Local(h.id, m.Version); if (Directory.Exists(to)) Directory.Delete(to, true); Compact(Pick(raw, h.id), to, null, true); Directory.Delete(Path.GetDirectoryName(raw), true); });
        }
        /// <summary>For authors: reads the installed character and puts both archives next to it in a copy of the repository.</summary>
        public static async Task Publish(Launcher l, string repo, string id, Action<string, double> say)
        {
            var dir = Path.Combine(repo, "characters", id); var info = Path.Combine(dir, "character.json"); if (!File.Exists(info)) throw new Oops("У репозиторії немає персонажа " + id + ".");
            var h = Json.Read<Hero>(File.ReadAllText(info)); var m = l.Installed().FirstOrDefault(x => x.Id == id);
            if (m == null || m.Version != h.version) throw new Oops($"Щоб зчитати картки, у грі має стояти та сама версія персонажа ({h.version}).");
            var raw = await Export(l, id, say, true); say("Готую картинки…", -1);
            await Task.Run(() =>
            {
                var about = Path.Combine(dir, "about.json"); var temp = Path.Combine(Root, ".pack"); if (Directory.Exists(temp)) Directory.Delete(temp, true);
                Compact(Pick(raw, id), temp, File.Exists(about) ? Json.Read<About>(File.ReadAllText(about)) : null, false);
                var r = new GalleryRef { data = $"characters/{id}/gallery.zip" }; var anim = Path.Combine(temp, "anim");
                if (Directory.Exists(anim)) { r.motion = $"characters/{id}/motion.zip"; Zip(anim, Path.Combine(repo, r.motion)); r.motion_sha256 = Files.Hash(Path.Combine(repo, r.motion)); r.motion_size = new FileInfo(Path.Combine(repo, r.motion)).Length; Directory.Delete(anim, true); }
                Zip(temp, Path.Combine(repo, r.data)); r.data_sha256 = Files.Hash(Path.Combine(repo, r.data)); r.data_size = new FileInfo(Path.Combine(repo, r.data)).Length;
                h.gallery = r; File.WriteAllText(info, Json.Write(h)); Sts2Launcher.Publish.Rebuild(repo); Directory.Delete(temp, true); Directory.Delete(Path.GetDirectoryName(raw), true);
            });
        }
        /// <summary>The same content always gives the same archive, so git stores a new copy only after a real change.</summary>
        static void Zip(string dir, string file)
        {
            if (File.Exists(file)) File.Delete(file); var root = Path.GetFullPath(dir).TrimEnd('\\') + "\\";
            using (var z = ZipFile.Open(file, ZipArchiveMode.Create))
                foreach (var f in Directory.GetFiles(root, "*", SearchOption.AllDirectories).OrderBy(x => x, StringComparer.Ordinal))
                {
                    var e = z.CreateEntry(f.Substring(root.Length).Replace('\\', '/'), CompressionLevel.Optimal); e.LastWriteTime = new DateTimeOffset(2020, 1, 1, 0, 0, 0, TimeSpan.Zero);
                    using (var a = File.OpenRead(f)) using (var b = e.Open()) a.CopyTo(b);
                }
        }
        /// <summary>Raw export to the form the launcher reads: smaller pictures, animations as JPEG colour plus JPEG opacity.</summary>
        static void Compact(string from, string to, About about, bool everything)
        {
            var d = Json.Read<GalleryData>(File.ReadAllText(Path.Combine(from, "gallery.json"))); var temp = to + ".tmp"; if (Directory.Exists(temp)) Directory.Delete(temp, true);
            foreach (var n in new[] { "cards", "items", "icons", "anim" }) Directory.CreateDirectory(Path.Combine(temp, n));
            if (about != null) d.about = about;
            // the game's own small icons are never published: the launcher draws its own
            if (!everything) foreach (var k in d.icons.Keys.Where(k => k.Contains("/sprite_fonts/")).ToList()) d.icons.Remove(k);
            foreach (var c in d.cards) if (File.Exists(Path.Combine(from, c.img))) Jpeg(Read(Path.Combine(from, c.img), 560), Path.Combine(temp, c.img), 84); else c.img = "";
            foreach (var f in d.relics.Concat(d.potions).Select(x => x.img).Concat(d.icons.Values)) if (File.Exists(Path.Combine(from, f))) File.Copy(Path.Combine(from, f), Path.Combine(temp, f), true);
            Parallel.ForEach(d.clips, new ParallelOptions { MaxDegreeOfParallelism = 3 }, c =>
            {
                var raw = Path.Combine(from, c.file); if (!File.Exists(raw)) { c.count = 0; return; }
                int w = (int)Math.Round(c.w * MotionScale), h = (int)Math.Round(c.h * MotionScale), rows = (c.count + c.cols - 1) / c.cols, W = w * c.cols, H = h * rows;
                // straight channels, scaled as they are: the game's picture is already multiplied by its opacity
                var src = new FormatConvertedBitmap(Read(raw), PixelFormats.Bgra32, null, 0); int sw = src.PixelWidth, sh = src.PixelHeight; var px = new byte[sw * sh * 4]; src.CopyPixels(px, sw * 4, 0);
                var rgb = new byte[W * H * 3]; var al = new byte[W * H];
                for (int y = 0; y < H; y++)
                    for (int x = 0; x < W; x++)
                    {
                        // sample inside the own frame only
                        int fx = x / w * c.w, fy = y / h * c.h; double u = (x % w + .5) * c.w / w - .5, v = (y % h + .5) * c.h / h - .5;
                        int u0 = Math.Max(0, (int)u), v0 = Math.Max(0, (int)v), u1 = Math.Min(c.w - 1, u0 + 1), v1 = Math.Min(c.h - 1, v0 + 1); double a = Math.Max(0, u - u0), b = Math.Max(0, v - v0);
                        int i00 = ((fy + v0) * sw + fx + u0) * 4, i10 = ((fy + v0) * sw + fx + u1) * 4, i01 = ((fy + v1) * sw + fx + u0) * 4, i11 = ((fy + v1) * sw + fx + u1) * 4, o = y * W + x;
                        for (int k = 0; k < 4; k++)
                        {
                            double s = (px[i00 + k] * (1 - a) + px[i10 + k] * a) * (1 - b) + (px[i01 + k] * (1 - a) + px[i11 + k] * a) * b;
                            if (k == 3) al[o] = (byte)Math.Round(s); else rgb[o * 3 + k] = (byte)Math.Round(s);
                        }
                    }
                c.file = Path.ChangeExtension(c.file, ".jpg"); var file = Path.Combine(temp, c.file);
                Jpeg(BitmapSource.Create(W, H, 96, 96, PixelFormats.Bgr24, null, rgb, W * 3), file, 82); Jpeg(BitmapSource.Create(W, H, 96, 96, PixelFormats.Gray8, null, al, W), Path.ChangeExtension(file, ".a.jpg"), 78);
                c.x = (int)Math.Round(c.x * MotionScale); c.y = (int)Math.Round(c.y * MotionScale); c.w = w; c.h = h;
            });
            d.clips.RemoveAll(c => c.count == 0); if (d.clips.Count == 0) Directory.Delete(Path.Combine(temp, "anim"));
            File.WriteAllText(Path.Combine(temp, "gallery.json"), Json.Write(d)); if (Directory.Exists(to)) Directory.Delete(to, true); Directory.Move(temp, to);
        }
        static void Jpeg(BitmapSource b, string file, int quality) { var e = new JpegBitmapEncoder { QualityLevel = quality }; e.Frames.Add(BitmapFrame.Create(b)); using (var f = File.Create(file)) e.Save(f); }
    }
}
