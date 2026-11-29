using System.Text.RegularExpressions;

namespace FolderIcon;

// Search-and-replace on file and folder names (only the items given, never their contents or subfolders).
public sealed class RenameRow
{
    public string Path = "", Old = "", New = "", Note = ""; public bool IsDir;
    public enum State { Same, Change, Invalid, Clash, Missing, Skip }
    public State St;
    public bool WillRun => St == State.Change;
}

public sealed class RenameSpec
{
    public string Find = "", Repl = ""; public bool Regex, MatchCase, IncludeExt, AutoSuffix = true;
    public int AddMode;                 // 0 none, 1 remove the word, 2 add it at the start, 3 add it at the end
    public string AddText = "";
    public bool StripBracketSigns;      // remove only the ( ) [ ] { } signs and keep the words between them
    public bool Clean, StripBrackets, DateOutOfName = true, StripSite = true;
    public int CaseMode;                // 0 none, 1 UPPER, 2 lower, 3 First Letter Capital
    public int NumStart = 1, NumDigits = 2;
    public int FolderMode;              // a dropped folder: 0 = its files, 1 = its files and subfolders' files, 2 = the folder itself
}

public static class ArabicNumbers
{
    static readonly string[] U = { "", "واحد", "اتنين", "تلاتة", "اربعة", "خمسة", "ستة", "سبعة", "تمانية", "تسعة", "عشرة", "حداشر", "اتناشر", "تلاتاشر", "اربعتاشر", "خمستاشر", "ستاشر", "سبعتاشر", "تمنتاشر", "تسعتاشر" };
    static readonly string[] T = { "", "", "عشرين", "تلاتين", "اربعين", "خمسين", "ستين", "سبعين", "تمانين", "تسعين" };
    static readonly string[] O = { "", "الأول", "التاني", "التالت", "الرابع", "الخامس", "السادس", "السابع", "التامن", "التاسع", "العاشر" };
    public static string? Word(int n)
    {
        if (n < 1 || n > 99) return null;
        if (n < 20) return U[n];
        int t = n / 10, u = n % 10;
        return u == 0 ? T[t] : U[u] + " و" + T[t];
    }
    public static string? Ordinal(int n) => n >= 1 && n <= 10 ? O[n] : null;
}

public static class RenameEngine
{
    // ---- date written inside the old name ----
    static readonly Regex DateYmd = new(@"(?<!\d)((?:19|20)\d{2})[-._ /]?(0[1-9]|1[0-2])[-._ /]?(0[1-9]|[12]\d|3[01])(?!\d)", RegexOptions.CultureInvariant);
    static readonly Regex DateDmy = new(@"(?<!\d)(0[1-9]|[12]\d|3[01])[-._ /](0[1-9]|1[0-2])[-._ /]((?:19|20)\d{2})(?!\d)", RegexOptions.CultureInvariant);
    static readonly Regex YearOnly = new(@"(?<![\d])((?:19|20)\d{2})(?![\dpPiIkKxX])", RegexOptions.CultureInvariant);

    // Finds the date in a name. Returns the text as written, the span it covers and how many dates were seen.
    public static (string text, int index, int length, int count)? FindDate(string name)
    {
        var ms = new List<Match>();
        foreach (Match m in DateYmd.Matches(name)) ms.Add(m);
        foreach (Match m in DateDmy.Matches(name)) ms.Add(m);
        if (ms.Count > 0) { var f = ms.OrderBy(m => m.Index).First(); return (f.Value, f.Index, f.Length, ms.Count); }
        var ys = YearOnly.Matches(name).Cast<Match>().ToList();
        if (ys.Count == 0) return null;
        var l = ys[^1]; return (l.Value, l.Index, l.Length, ys.Count);
    }

    static readonly Regex EpRx = new(@"(?:(?<![A-Za-z])[Ee][Pp]?(?:isode)?[ ._-]?|الحلقة\s*|حلقة\s*)(\d{1,3})(?!\d)", RegexOptions.CultureInvariant);
    static readonly Regex AnyNum = new(@"(?<!\d)(\d{1,3})(?!\d)(?![pPiIkKxX]\b)", RegexOptions.CultureInvariant);
    // The number written in the old name: after E / Ep / Episode / الحلقة, else the last short number (dates and resolutions are ignored).
    public static string? FindNumber(string name)
    {
        var e = EpRx.Matches(name); if (e.Count > 0) return e[^1].Groups[1].Value;
        var d = FindDate(name); string rest = d != null ? name.Remove(d.Value.index, d.Value.length) : name;
        var m = AnyNum.Matches(rest); return m.Count > 0 ? m[^1].Groups[1].Value : null;
    }

    static readonly Regex ResRx = new(@"(?<![\dA-Za-z])(\d{3,4}[pPiI]|[248][kK])(?![A-Za-z])", RegexOptions.CultureInvariant);
    public static string? FindResolution(string name) { var m = ResRx.Match(name); return m.Success ? m.Value : null; }

    static readonly Regex Marker = new(@"[ ._\-\[(]*(?:[Ss]\d{1,2}[ ._-]?[Ee]\d{1,3}|(?<![A-Za-z])[Ee][Pp]?(?:isode)?[ ._-]?\d{1,3}(?!\d)|الحلقة|حلقة|(?<![\d])(?:19|20)\d{2}(?![\dpPiIkKxX])|\d{3,4}[pPiI](?![A-Za-z])|(?<![A-Za-z\d])[248][kK](?![A-Za-z])|\s-\s)", RegexOptions.CultureInvariant);
    static readonly Regex Site = new(@"^\s*(?:www\.)?[\w-]+\.(?:com|net|org|tv|io|cc|me|info|to|co|xyz|site|club|vip)\b[\s._-]*", RegexOptions.CultureInvariant | RegexOptions.IgnoreCase);
    // The series name: the part before the first episode / year / resolution marker, cleaned.
    public static string Title(string name)
    {
        string t = Regex.Replace(name, @"\[[^\]]*\]|\{[^}]*\}", " ");
        t = Site.Replace(t, "");
        var m = Marker.Match(t); if (m.Success && m.Index > 0) t = t.Substring(0, m.Index);
        t = Regex.Replace(t, @"\([^)]*\)", " ");
        t = Regex.Replace(t, @"[._]+", " ");
        return Tidy(t).Trim(' ', '-', '_', '.');
    }

    public static string RemoveWords(string s, string list, bool matchCase)
    {
        foreach (var w in list.Split(new[] { ',', '،', '|', ';' }, StringSplitOptions.RemoveEmptyEntries).Select(x => x.Trim()).Where(x => x.Length > 0))
            s = Regex.Replace(s, Regex.Escape(w), "", matchCase ? RegexOptions.None : RegexOptions.IgnoreCase);
        return Tidy(s);
    }

    // Turns dropped paths into the items to rename: a folder gives its files (or itself, by mode).
    public const int MaxItems = 3000;
    public static List<string> Expand(IEnumerable<string> dropped, int folderMode)
    {
        var res = new List<string>();
        foreach (var raw in dropped)
        {
            string p = raw.TrimEnd('\\', '/');
            if (Directory.Exists(p) && folderMode < 2)
            {
                try
                {
                    foreach (var f in Directory.EnumerateFiles(p, "*", folderMode == 1 ? SearchOption.AllDirectories : SearchOption.TopDirectoryOnly))
                    {
                        var a = File.GetAttributes(f); if ((a & (FileAttributes.Hidden | FileAttributes.System)) != 0) continue;
                        res.Add(f); if (res.Count >= MaxItems) return res;
                    }
                }
                catch { }
            }
            else res.Add(p);
        }
        return res;
    }

    static readonly Regex SiteBracket = new(@"^\s*[\[(][^\])]*\.[A-Za-z]{2,}[^\])]*[\])][\s._-]*", RegexOptions.CultureInvariant);
    static readonly Regex SeasonRx = new(@"(?<![A-Za-z\d])[Ss](\d{1,2})[ ._-]?[Ee]\d{1,3}", RegexOptions.CultureInvariant);
    // The site tag at the start of the name: "[Cima-Now.CoM] " or "Cima-Now.CoM " (a bracket holding a domain, or a bare domain).
    public static string StripSiteTag(string s) { var t = SiteBracket.Replace(s, ""); if (t == s) t = Site.Replace(s, ""); return t.Length == 0 ? s : t; }
    static string CleanEmpty(string s)
    {
        s = Regex.Replace(s, @"\(\s*\)|\[\s*\]", "");
        s = Regex.Replace(s, @"(\s*-\s*){2,}", " - ");
        s = Regex.Replace(s, @"\s+-\s*$|^\s*-\s+", "");
        return Tidy(s).Trim();
    }

    static readonly Regex DateTok = new(@"\{(created|modified|today)(?::([A-Za-z\-._ /:]{1,20}))?\}", RegexOptions.CultureInvariant);

    static string Tidy(string s) => Regex.Replace(s, @"\s{2,}", " ").Trim();

    static string RemoveSpan(string name, int index, int length)
    {   // also takes the brackets around it ("(2024)", "[2024]")
        int a = index, b = index + length;
        if (a > 0 && b < name.Length && ((name[a - 1] == '(' && name[b] == ')') || (name[a - 1] == '[' && name[b] == ']') || (name[a - 1] == '{' && name[b] == '}'))) { a--; b++; }
        return Tidy(name.Remove(a, b - a));
    }

    public static string TitleCase(string s)
    {
        var sb = new System.Text.StringBuilder(); bool start = true;
        foreach (char c in s)
        {
            if (char.IsLetter(c)) { sb.Append(start ? char.ToUpperInvariant(c) : char.ToLowerInvariant(c)); start = false; }
            else { sb.Append(c); if (c == ' ' || c == '-' || c == '_' || c == '.' || c == '(' || c == '[') start = true; }
        }
        return sb.ToString();
    }

    static readonly Regex Num = new(@"\\\{#\\\}|\{#\}", RegexOptions.CultureInvariant);

    // Builds the pattern: {#} in the Find box stands for a number that is carried into the replacement.
    static string BuildPattern(RenameSpec sp)
    {
        if (sp.Regex) return sp.Find.Replace("{#}", @"(?<num>\d+)");
        return string.Join(@"(?<num>\d+)", sp.Find.Split("{#}").Select(Regex.Escape));
    }

    static string Tokens(string repl, string stem, string full, RenameSpec sp, int index, string? numText, out string? note)
    {
        note = null; string r = repl;
        if (r.Contains("{date}"))
        {
            var d = FindDate(stem);
            if (d == null) { note = "no date in the name, left empty"; r = r.Replace("{name}", stem).Replace("{date}", ""); goto afterDate; }
            string name = sp.DateOutOfName ? RemoveSpan(stem, d.Value.index, d.Value.length) : stem;
            r = r.Replace("{name}", name).Replace("{date}", d.Value.text);
            if (d.Value.count > 1) note = d.Value.count + " dates found";
        }
        else r = r.Replace("{name}", stem);
        afterDate:
        if (r.Contains("{num"))
        {
            string? en = FindNumber(stem);
            if (en == null) { note ??= "no number in the name, left empty"; r = Regex.Replace(r, @"\{num(:\w+)?\}", ""); }
            else
            {
                int n = int.Parse(en); string? word = ArabicNumbers.Word(n), ord = ArabicNumbers.Ordinal(n);
                r = r.Replace("{num:word}", word ?? n.ToString()).Replace("{num:ordinal}", ord ?? n.ToString()).Replace("{num:plain}", n.ToString()).Replace("{num}", en);
            }
        }
        r = r.Replace("{n}", (sp.NumStart + index).ToString().PadLeft(sp.NumDigits, '0'));
        if (r.Contains("{created") || r.Contains("{modified") || r.Contains("{today"))
            r = DateTok.Replace(r, m =>
            {
                DateTime dt; string k = m.Groups[1].Value;
                try { dt = k == "today" ? DateTime.Now : k == "created" ? File.GetCreationTime(full) : File.GetLastWriteTime(full); } catch { return ""; }
                string fmt = m.Groups[2].Success && m.Groups[2].Value.Length > 0 ? m.Groups[2].Value : "yyyy-MM-dd";
                try { return dt.ToString(fmt, System.Globalization.CultureInfo.InvariantCulture).Replace('/', '-').Replace(':', '-').Trim(); } catch { return ""; }
            });
        if (r.Contains("{ext}")) r = r.Replace("{ext}", System.IO.Path.GetExtension(full).TrimStart('.'));
        if (r.Contains("{folder}")) r = r.Replace("{folder}", System.IO.Path.GetFileName(System.IO.Path.GetDirectoryName(full) ?? "") ?? "");
        if (r.Contains("{size}")) { string sz = ""; try { if (File.Exists(full)) { long b = new FileInfo(full).Length; sz = b >= 1L << 30 ? (b / (double)(1L << 30)).ToString("0.#", System.Globalization.CultureInfo.InvariantCulture) + "GB" : b >= 1L << 20 ? (b >> 20) + "MB" : Math.Max(1, b >> 10) + "KB"; } } catch { } r = r.Replace("{size}", sz); }
        if (r.Contains("{codec}") || r.Contains("{bitrate}"))
        {
            var (codec, br) = MediaInfo.Codec(full);
            if (codec == null && r.Contains("{codec}")) note ??= "no codec, left empty"; if (br == null && r.Contains("{bitrate}")) note ??= "no bitrate, left empty";
            r = r.Replace("{codec}", codec ?? "").Replace("{bitrate}", br ?? "");
        }
        if (r.Contains("{season}")) { var sm = SeasonRx.Match(stem); r = r.Replace("{season}", sm.Success ? sm.Groups[1].Value.PadLeft(2, '0') : ""); }
        if (r.Contains("{ep}")) { var sm2 = SeasonRx.Match(stem); string? en2 = FindNumber(stem); r = r.Replace("{ep}", en2 == null ? "" : (sm2.Success ? "S" + sm2.Groups[1].Value.PadLeft(2, '0') : "") + "E" + en2.PadLeft(2, '0')); }
        if (r.Contains("{title}")) r = r.Replace("{title}", Title(stem));
        if (r.Contains("{resolution}")) { var fr = FindResolution(stem); if (fr != null) r = r.Replace("{resolution}", fr); }
        if (r.Contains("{duration}") || r.Contains("{resolution}"))
        {
            var (dur, res) = MediaInfo.Read(full);
            if (r.Contains("{duration}")) { if (dur == null) note ??= "no duration, left empty"; r = r.Replace("{duration}", dur ?? ""); }
            if (r.Contains("{resolution}")) { if (res == null) note ??= "no resolution, left empty"; r = r.Replace("{resolution}", res ?? ""); }
        }
        if (numText != null)
        {
            string digits = numText; int n = int.Parse(numText);
            string? word = ArabicNumbers.Word(n), ord = ArabicNumbers.Ordinal(n);
            if (r.Contains("{#:word}") && word == null) note = "number over 99 kept as digits";
            if (r.Contains("{#:ordinal}") && ord == null) note = "ordinal only up to 10, kept as digits";
            r = r.Replace("{#:word}", word ?? n.ToString()).Replace("{#:ordinal}", ord ?? n.ToString()).Replace("{#:plain}", n.ToString()).Replace("{#}", digits);
        }
        return r;
    }

    public static List<RenameRow> Plan(IEnumerable<string> paths, RenameSpec sp, out string? patternError)
    {
        patternError = CheckPattern(BuildPattern(sp), true);
        if (sp.Find.Length > 0 && patternError != null && !sp.Regex) patternError = null;
        var rows = new List<RenameRow>(); var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var raw in paths)
        {
            string p = raw.TrimEnd('\\', '/'); if (!seen.Add(p)) continue;
            bool dir = Directory.Exists(p);
            var r = new RenameRow { Path = p, IsDir = dir, Old = System.IO.Path.GetFileName(p) }; r.New = r.Old;
            if (!dir && !File.Exists(p)) { r.St = RenameRow.State.Missing; r.Note = "not found"; }
            rows.Add(r);
        }
        rows = rows.OrderBy(r => r.Old, new NaturalComparer()).ToList();
        Regex? rx = null;
        if (patternError == null && sp.Find.Length > 0)
            rx = new Regex(BuildPattern(sp), (sp.MatchCase ? RegexOptions.None : RegexOptions.IgnoreCase) | RegexOptions.CultureInvariant, TimeSpan.FromSeconds(1));
        int idx = 0;
        foreach (var r in rows.Where(x => x.St != RenameRow.State.Missing))
        {
            int myIndex = idx++;
            string stem = r.Old, ext = "";
            if (!sp.IncludeExt && !r.IsDir) { ext = System.IO.Path.GetExtension(r.Old); stem = r.Old.Substring(0, r.Old.Length - ext.Length); }
            if (sp.StripSite) stem = StripSiteTag(stem);
            if (sp.AddMode == 1 && sp.AddText.Length > 0) stem = RemoveWords(stem, sp.AddText, sp.MatchCase);
            string cur = stem; string? note = null;
            try
            {
                if (rx != null)
                {
                    cur = rx.Replace(stem, m =>
                    {
                        string? num = m.Groups["num"].Success ? m.Groups["num"].Value : null;
                        string t = Tokens(sp.Repl, stem, r.Path, sp, myIndex, num, out var nn); if (nn != null) note = nn;
                        t = t.Replace("$", "$$");
                        return sp.Regex ? m.Result(sp.Repl.Contains("$") ? Tokens(sp.Repl, stem, r.Path, sp, myIndex, num, out _).Replace("$$", "$") : t) : t.Replace("$$", "$");
                    });
                }
                else if (sp.Find.Length == 0 && IsClear(sp.Repl)) cur = "";   // "clear": drop the name, keep the extension
                else if (sp.Find.Length == 0 && sp.Repl.Length > 0)
                    cur = Tokens(sp.Repl, stem, r.Path, sp, myIndex, null, out note);
                if (sp.StripBracketSigns) cur = Tidy(Regex.Replace(cur, @"[\[\](){}]", ""));
                if (sp.StripBrackets) cur = Tidy(Regex.Replace(cur, @"\[[^\]]*\]|\([^)]*\)|\{[^}]*\}", ""));
                if (sp.Clean) cur = Tidy(Regex.Replace(cur, @"[._\-]+", " "));
                if (sp.AddMode > 0 && sp.AddText.Length > 0)
                {
                    if (sp.AddMode == 1) cur = RemoveWords(cur, sp.AddText, sp.MatchCase);
                    else if (sp.AddMode == 2) cur = sp.AddText + cur; else cur = cur + sp.AddText;
                }
                if (cur != stem) cur = sp.Repl.Contains('{') ? CleanEmpty(cur) : Tidy(cur);
                cur = sp.CaseMode switch { 1 => cur.ToUpperInvariant(), 2 => cur.ToLowerInvariant(), 3 => TitleCase(cur), _ => cur };
            }
            catch (RegexMatchTimeoutException) { r.St = RenameRow.State.Invalid; r.Note = "pattern too slow"; continue; }
            catch (Exception ex) { r.St = RenameRow.State.Invalid; r.Note = ex.Message.Length > 60 ? ex.Message.Substring(0, 60) : ex.Message; continue; }
            r.New = cur + ext; r.Note = note ?? "";
            if (r.New == r.Old) { r.St = RenameRow.State.Same; continue; }
            var bad = (cur.Length == 0 && ext.Length > 0 && sp.Find.Length == 0 && IsClear(sp.Repl)) ? null : BadName(r.New); if (bad != null) { r.St = RenameRow.State.Invalid; r.Note = bad; continue; }
            r.St = RenameRow.State.Change;
        }
        ResolveClashes(rows, sp.AutoSuffix);
        return rows;
    }

    // The shortcut word "clear" (or {clear}) in box 2: every name becomes empty and only the extension stays.
    public static bool IsClear(string repl) { string t = repl.Trim(); return t.Equals("clear", StringComparison.OrdinalIgnoreCase) || t.Equals("{clear}", StringComparison.OrdinalIgnoreCase); }

    // What a formula gives for one sample name. No file is touched, so tokens that read the file (size, length, dates of the file) stay empty.
    public static string Preview(string sampleName, string formula)
    {
        var sp = new RenameSpec { Repl = formula }; string ext = System.IO.Path.GetExtension(sampleName); string stem = sampleName.Substring(0, sampleName.Length - ext.Length);
        if (sp.StripSite) stem = StripSiteTag(stem);
        if (IsClear(formula)) return ext.Length > 0 ? ext : "(empty)";
        try { string cur = Tokens(formula, stem, System.IO.Path.Combine(System.IO.Path.GetTempPath(), "icona-sample", sampleName), sp, 0, null, out _); cur = CleanEmpty(cur); return cur.Length == 0 ? "(empty)" : cur + ext; }
        catch { return "(empty)"; }
    }

    static readonly string[] Reserved = { "CON", "PRN", "AUX", "NUL", "COM1", "COM2", "COM3", "COM4", "COM5", "COM6", "COM7", "COM8", "COM9", "LPT1", "LPT2", "LPT3", "LPT4", "LPT5", "LPT6", "LPT7", "LPT8", "LPT9" };

    // Returns null when the pattern is fine, else the reason (shown in red under the fields).
    public static string? CheckPattern(string find, bool regex)
    {
        if (!regex || find.Length == 0) return null;
        try { _ = new Regex(find, RegexOptions.CultureInvariant, TimeSpan.FromSeconds(1)); return null; }
        catch (ArgumentException ex) { return ex.Message; }
    }

    public static string? BadName(string n)
    {
        if (n.Length == 0) return "empty name";
        if (n.IndexOfAny(System.IO.Path.GetInvalidFileNameChars()) >= 0) return "characters not allowed in names";
        if (n.EndsWith('.') || n.EndsWith(' ')) return "ends with a dot or space";
        string stem = n.Split('.')[0].Trim().ToUpperInvariant();
        if (Reserved.Contains(stem)) return "reserved Windows name";
        if (n.Length > 255) return "name too long";
        return null;
    }

    public static List<RenameRow> Plan(IEnumerable<string> paths, string find, string repl, bool regex, bool matchCase, bool includeExt, bool autoSuffix, out string? patternError)
        => Plan(paths, new RenameSpec { Find = find, Repl = repl, Regex = regex, MatchCase = matchCase, IncludeExt = includeExt, AutoSuffix = autoSuffix }, out patternError);

    static void ResolveClashes(List<RenameRow> rows, bool autoSuffix)
    {
        var taken = new Dictionary<string, HashSet<string>>(StringComparer.OrdinalIgnoreCase);
        // clashes: against existing entries in the folder (a name the batch frees is still treated as taken, to stay safe) and against earlier rows
        foreach (var r in rows.Where(x => x.St == RenameRow.State.Change))
        {
            string dirp = System.IO.Path.GetDirectoryName(r.Path) ?? "";
            if (!taken.TryGetValue(dirp, out var set)) { set = new(StringComparer.OrdinalIgnoreCase); taken[dirp] = set; try { foreach (var e in Directory.EnumerateFileSystemEntries(dirp)) set.Add(System.IO.Path.GetFileName(e)); } catch { } }
            bool caseOnly = string.Equals(r.Old, r.New, StringComparison.OrdinalIgnoreCase);
            if (caseOnly) { set.Add(r.New); continue; }
            if (!set.Contains(r.New)) { set.Add(r.New); continue; }
            if (!autoSuffix) { r.St = RenameRow.State.Clash; r.Note = "a file with that name exists or is used twice"; continue; }
            string stem = r.New, ext = ""; if (!r.IsDir) { ext = System.IO.Path.GetExtension(r.New); stem = r.New.Substring(0, r.New.Length - ext.Length); }
            for (int n = 2; n < 10000; n++) { string cand = stem + " (" + n + ")" + ext; if (!set.Contains(cand)) { r.New = cand; set.Add(cand); r.Note = "numbered"; break; } }
        }
    }

    // Runs the rows that will change. Every item on its own; a failure is listed and the rest go on. Undo gets the ones that worked.
    public static (int done, List<string> problems) Apply(IEnumerable<RenameRow> rows, bool record = true)
    {
        int done = 0; var problems = new List<string>(); var items = new List<UndoItem>();
        foreach (var r in rows.Where(x => x.WillRun))
        {
            try
            {
                string to = System.IO.Path.Combine(System.IO.Path.GetDirectoryName(r.Path)!, r.New);
                bool caseOnly = string.Equals(r.Path, to, StringComparison.OrdinalIgnoreCase);
                if (!caseOnly && (File.Exists(to) || Directory.Exists(to))) throw new IOException("a file with that name appeared");
                if (caseOnly)
                {   // a name that differs only by letter case goes through a temporary name, which works on every file system
                    string tmp = r.Path + ".icona-" + Guid.NewGuid().ToString("N").Substring(0, 8);
                    if (r.IsDir) { Directory.Move(r.Path, tmp); Directory.Move(tmp, to); } else { File.Move(r.Path, tmp); File.Move(tmp, to); }
                }
                else if (r.IsDir) Directory.Move(r.Path, to); else File.Move(r.Path, to);
                items.Add(new UndoItem { Kind = "rename", Folder = to, VideoFrom = r.Path, VideoNow = to }); done++;
            }
            catch (Exception ex) { problems.Add(r.Old + ": " + ex.Message); }
        }
        if (record && items.Count > 0) UndoLog.Add("rename", items);
        return (done, problems);
    }
}

public sealed class NaturalComparer : IComparer<string>
{
    public int Compare(string? a, string? b)
    {
        a ??= ""; b ??= ""; int i = 0, j = 0;
        while (i < a.Length && j < b.Length)
        {
            if (char.IsDigit(a[i]) && char.IsDigit(b[j]))
            {
                int si = i, sj = j; while (i < a.Length && char.IsDigit(a[i])) i++; while (j < b.Length && char.IsDigit(b[j])) j++;
                var x = a.Substring(si, i - si).TrimStart('0'); var y = b.Substring(sj, j - sj).TrimStart('0');
                int c = x.Length != y.Length ? x.Length.CompareTo(y.Length) : string.CompareOrdinal(x, y); if (c != 0) return c;
            }
            else { int c = char.ToUpperInvariant(a[i]).CompareTo(char.ToUpperInvariant(b[j])); if (c != 0) return c; i++; j++; }
        }
        return (a.Length - i).CompareTo(b.Length - j);
    }
}

// Duration and picture size of a media file, written so they are valid in a file name (03m25s, 1080p).
public static class MediaInfo
{
    public static (string? codec, string? bitrate) Codec(string path)
    {
        try
        {
            using var f = TagLib.File.Create(path);
            string? c = null; foreach (var cd in f.Properties.Codecs) { if (cd is TagLib.IVideoCodec v) { c = v.Description; break; } }
            c ??= f.Properties.Codecs.FirstOrDefault()?.Description;
            if (c != null) c = Regex.Replace(c, @"[^\w.\- ]", "").Trim(); if (string.IsNullOrEmpty(c)) c = null;
            int kb = f.Properties.AudioBitrate; return (c, kb > 0 ? kb + "kbps" : null);
        }
        catch { return (null, null); }
    }
    static readonly Dictionary<string, (string? d, string? r)> cache = new();
    public static (string? duration, string? resolution) Read(string path)
    {
        lock (cache) { if (cache.TryGetValue(path, out var c)) return c; if (cache.Count > 5000) cache.Clear(); }
        var res = Read2(path); lock (cache) cache[path] = res; return res;
    }
    static (string? duration, string? resolution) Read2(string path)
    {
        string? dur = null, res = null;
        try
        {
            using var f = TagLib.File.Create(path);
            var ts = f.Properties.Duration;
            if (ts.TotalSeconds >= 1) dur = ts.TotalHours >= 1 ? $"{(int)ts.TotalHours}h{ts.Minutes:00}m{ts.Seconds:00}s" : $"{ts.Minutes:00}m{ts.Seconds:00}s";
            int h = f.Properties.VideoHeight; if (h > 0) res = h + "p";
        }
        catch { }
        return (dur, res);
    }
}
