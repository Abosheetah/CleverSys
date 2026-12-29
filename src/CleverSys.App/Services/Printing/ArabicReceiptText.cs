using System.Text;

namespace CleverSys.App.Services.Printing;

/// <summary>
/// تجهيز نص الإيصال للطابعة الحرارية قبل الترميز.
///
/// الطابعة بتطبع من الشمال لليمين ومش بتعمل bidi، فالسطر العربي لازم يتبعت بترتيب
/// بصري (أول حاجة تتطبع = آخر حاجة في القراءة) عشان يطلع مقروء صح على الورق.
/// الأرقام واللاتيني جوه السطر بيفضلوا بترتيبهم زي ما هم.
///
/// التشكيل (Arabic shaping): بيحصل جوه الطابعة نفسها. صفحة الترميز CP1256 اللي بنستخدمها
/// مفيهاش الحروف بأشكالها المتصلة (Presentation Forms-B)، فلو شكّلنا هنا هتتحول كلها
/// لعلامات استفهام. عشان كده إحنا بنظبط الترتيب بس، والطابعة بتوصل الحروف بنفسها.
/// </summary>
public static class ArabicReceiptText
{
    private enum SegmentKind
    {
        Rtl,
        Ltr,
        Neutral,
    }

    /// <summary>يحوّل نص متعدد السطور لترتيب بصري سطر بسطر. السطور اللي مفيهاش عربي بتفضل زي ما هي.</summary>
    public static string ToVisual(string text)
    {
        ArgumentNullException.ThrowIfNull(text);

        var lines = text.Split('\n');
        for (var i = 0; i < lines.Length; i++)
        {
            lines[i] = LineToVisual(lines[i]);
        }

        return string.Join('\n', lines);
    }

    private static string LineToVisual(string line)
    {
        if (line.Length == 0 || !ContainsArabic(line))
        {
            return line;
        }

        if (!ContainsControlCharacter(line))
        {
            return TransformLine(line);
        }

        // سطر فيه أوامر ESC/POS: الأوامر بتفضل في مكانها بالظبط، والأجزاء النصية بس هي اللي بتتعكس.
        var result = new StringBuilder(line.Length);
        var run = new StringBuilder();

        foreach (var ch in line)
        {
            if (ch < ' ' && ch != '\r')
            {
                Flush(result, run);
                result.Append(ch);
                continue;
            }

            run.Append(ch);
        }

        Flush(result, run);
        return result.ToString();
    }

    private static void Flush(StringBuilder result, StringBuilder run)
    {
        if (run.Length == 0)
        {
            return;
        }

        result.Append(TransformLine(run.ToString()));
        run.Clear();
    }

    private static bool ContainsControlCharacter(string line)
    {
        foreach (var ch in line)
        {
            if (ch < ' ' && ch != '\r')
            {
                return true;
            }
        }

        return false;
    }

    private static string TransformLine(string line)
    {
        if (line.Length == 0 || !ContainsArabic(line))
        {
            return line;
        }

        var carriageReturn = line.EndsWith('\r') ? "\r" : string.Empty;
        var core = carriageReturn.Length == 0 ? line : line[..^1];

        var leading = 0;
        while (leading < core.Length && core[leading] == ' ')
        {
            leading++;
        }

        var trailing = 0;
        while (trailing < core.Length - leading && core[^(trailing + 1)] == ' ')
        {
            trailing++;
        }

        var body = core.Substring(leading, core.Length - leading - trailing);
        if (body.Length == 0)
        {
            return line;
        }

        var segments = Split(body);
        var visual = new StringBuilder(body.Length);

        for (var i = segments.Count - 1; i >= 0; i--)
        {
            var (kind, value) = segments[i];
            visual.Append(kind switch
            {
                SegmentKind.Rtl => Reverse(value),
                SegmentKind.Neutral => Mirror(value),
                _ => value,
            });
        }

        return new string(' ', leading) + visual + new string(' ', trailing) + carriageReturn;
    }

    private static List<(SegmentKind Kind, string Value)> Split(string body)
    {
        var raw = new List<(SegmentKind Kind, string Value)>();
        var buffer = new StringBuilder();
        var kind = SegmentKind.Neutral;

        foreach (var ch in body)
        {
            var chKind = KindOf(ch);
            if (buffer.Length > 0 && chKind != kind)
            {
                raw.Add((kind, buffer.ToString()));
                buffer.Clear();
            }

            if (buffer.Length == 0)
            {
                kind = chKind;
            }

            buffer.Append(ch);
        }

        if (buffer.Length > 0)
        {
            raw.Add((kind, buffer.ToString()));
        }

        // الأرقام بفاصلة عشرية أو فاصلة آلاف ("1,500.50") لازم تفضل قطعة واحدة،
        // وإلا العكس بيفصلها لقطع ويقلب ترتيبها.
        var merged = new List<(SegmentKind Kind, string Value)>(raw.Count);
        for (var i = 0; i < raw.Count;)
        {
            var (segmentKind, value) = raw[i];
            if (segmentKind != SegmentKind.Ltr)
            {
                merged.Add((segmentKind, value));
                i++;
                continue;
            }

            var text = new StringBuilder(value);
            var next = i + 1;
            while (next + 1 < raw.Count
                   && raw[next].Kind == SegmentKind.Neutral
                   && raw[next].Value.Length > 0
                   && IsNumericSeparators(raw[next].Value)
                   && raw[next + 1].Kind == SegmentKind.Ltr)
            {
                text.Append(raw[next].Value).Append(raw[next + 1].Value);
                next += 2;
            }

            merged.Add((SegmentKind.Ltr, text.ToString()));
            i = next;
        }

        return merged;
    }

    private static bool IsNumericSeparators(string value)
    {
        foreach (var ch in value)
        {
            if (ch is not ('.' or ',' or ':' or '/' or '%' or '-'))
            {
                return false;
            }
        }

        return true;
    }

    private static SegmentKind KindOf(char ch)
    {
        if (IsArabic(ch))
        {
            return SegmentKind.Rtl;
        }

        if (char.IsLetterOrDigit(ch))
        {
            return SegmentKind.Ltr;
        }

        return SegmentKind.Neutral;
    }

    private static bool ContainsArabic(string text)
    {
        foreach (var ch in text)
        {
            if (IsArabic(ch))
            {
                return true;
            }
        }

        return false;
    }

    private static bool IsArabic(char ch) =>
        (ch >= '\u0600' && ch <= '\u06FF') ||
        (ch >= '\u0750' && ch <= '\u077F') ||
        (ch >= '\u08A0' && ch <= '\u08FF') ||
        (ch >= '\uFB50' && ch <= '\uFDFF') ||
        (ch >= '\uFE70' && ch <= '\uFEFF');

    private static string Reverse(string value)
    {
        var chars = value.ToCharArray();
        Array.Reverse(chars);
        return new string(chars);
    }

    /// <summary>علامات الترقيم المزدوجة تتقلب في السياق العربي (أقواس، علامات تنصيص).</summary>
    private static string Mirror(string value)
    {
        var chars = value.ToCharArray();
        for (var i = 0; i < chars.Length; i++)
        {
            chars[i] = chars[i] switch
            {
                '(' => ')',
                ')' => '(',
                '[' => ']',
                ']' => '[',
                '{' => '}',
                '}' => '{',
                '<' => '>',
                '>' => '<',
                '«' => '»',
                '»' => '«',
                _ => chars[i],
            };
        }

        return new string(chars);
    }
}
