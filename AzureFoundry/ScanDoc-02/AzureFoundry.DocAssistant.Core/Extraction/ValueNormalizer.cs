using System.Globalization;
using System.Text.RegularExpressions;

namespace AzureFoundry.DocAssistant.Core.Extraction;


public static partial class ValueNormalizer
{
    private static readonly Dictionary<string, int> _months = new(StringComparer.OrdinalIgnoreCase)
    {
        ["januari"] = 1,
        ["jan"] = 1,
        ["january"] = 1,
        ["februari"] = 2,
        ["feb"] = 2,
        ["february"] = 2,
        ["pebruari"] = 2,
        ["maret"] = 3,
        ["mar"] = 3,
        ["march"] = 3,
        ["april"] = 4,
        ["apr"] = 4,
        ["mei"] = 5,
        ["may"] = 5,
        ["juni"] = 6,
        ["jun"] = 6,
        ["june"] = 6,
        ["juli"] = 7,
        ["jul"] = 7,
        ["july"] = 7,
        ["agustus"] = 8,
        ["agu"] = 8,
        ["agt"] = 8,
        ["aug"] = 8,
        ["august"] = 8,
        ["september"] = 9,
        ["sep"] = 9,
        ["sept"] = 9,
        ["oktober"] = 10,
        ["okt"] = 10,
        ["oct"] = 10,
        ["october"] = 10,
        ["november"] = 11,
        ["nov"] = 11,
        ["nopember"] = 11,
        ["desember"] = 12,
        ["des"] = 12,
        ["dec"] = 12,
        ["december"] = 12,
    };

  
    public static string? Normalize(FieldType type, string? raw)
    {
        var text = raw?.Trim();
        if (string.IsNullOrEmpty(text))
        {
            return null;
        }

        switch (type)
        {
            case FieldType.Date:
                return TryParseDate(text, out var date) ? FormatDate(date) : text;

            case FieldType.Number:
            case FieldType.Money:
                return TryParseNumber(text, out var number) ? FormatCanonical(number) : text;

            default:
                return text;
        }
    }

    public static string FormatDate(DateOnly date) => date.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);

    public static string FormatCanonical(decimal number) => number.ToString("0.##########", CultureInfo.InvariantCulture);

   
    public static string FormatDisplay(decimal number) =>
        number.ToString("#,##0.##", CultureInfo.InvariantCulture)
            .Replace(',', '\u0001').Replace('.', ',').Replace('\u0001', '.');

    public static bool TryParseDate(string? value, out DateOnly date)
    {
        date = default;
        var text = value?.Trim();
        if (string.IsNullOrEmpty(text))
        {
            return false;
        }

      
        var m = YearFirstRegex().Match(text);
        if (m.Success)
        {
            return Compose(
                int.Parse(m.Groups[1].Value, CultureInfo.InvariantCulture),
                int.Parse(m.Groups[2].Value, CultureInfo.InvariantCulture),
                int.Parse(m.Groups[3].Value, CultureInfo.InvariantCulture), out date);
        }

        // 09/10/2026, 9-10-26, 09.10.2026 (day first, the common Indonesian convention)
        m = DayFirstRegex().Match(text);
        if (m.Success)
        {
            var year = FullYear(m.Groups[3].Value);
            return Compose(year, int.Parse(m.Groups[2].Value, CultureInfo.InvariantCulture),
                int.Parse(m.Groups[1].Value, CultureInfo.InvariantCulture), out date);
        }

        // 9 Oktober 2026, 9 Okt 2026
        m = DayMonthNameRegex().Match(text);
        if (m.Success && _months.TryGetValue(m.Groups[2].Value, out var month1))
        {
            return Compose(int.Parse(m.Groups[3].Value, CultureInfo.InvariantCulture), month1,
                int.Parse(m.Groups[1].Value, CultureInfo.InvariantCulture), out date);
        }

        // Jul 1, 2025 / July 1 2025
        m = MonthNameDayRegex().Match(text);
        if (m.Success && _months.TryGetValue(m.Groups[1].Value, out var month2))
        {
            return Compose(int.Parse(m.Groups[3].Value, CultureInfo.InvariantCulture), month2,
                int.Parse(m.Groups[2].Value, CultureInfo.InvariantCulture), out date);
        }

        return false;
    }

    public static bool TryParseNumber(string? value, out decimal number)
    {
        number = 0;
        var text = value?.Trim();
        if (string.IsNullOrEmpty(text))
        {
            return false;
        }

        var negative = text.StartsWith('(') && text.EndsWith(')') || text.StartsWith('-');
        var clean = new string([.. text.Where(c => char.IsDigit(c) || c is '.' or ',')]);
        if (clean.Length == 0 || !clean.Any(char.IsDigit))
        {
            return false;
        }

     
        var remainder = CurrencySymbolRegex().Replace(text, "");
        if (remainder.Any(char.IsLetter))
        {
            return false;
        }

        var dots = clean.Count(c => c == '.');
        var commas = clean.Count(c => c == ',');
        string canonical;

        if (dots > 0 && commas > 0)
        {
            var decimalChar = clean.LastIndexOf('.') > clean.LastIndexOf(',') ? '.' : ',';
            var thousandsChar = decimalChar == '.' ? ',' : '.';
            canonical = clean.Replace(thousandsChar.ToString(), "").Replace(decimalChar, '.');
        }
        else if (dots + commas == 0)
        {
            canonical = clean;
        }
        else
        {
            var separator = dots > 0 ? '.' : ',';
            var count = Math.Max(dots, commas);
            var lastIndex = clean.LastIndexOf(separator);
            var digitsAfter = clean.Length - lastIndex - 1;
            var integerPart = clean[..clean.IndexOf(separator)];

            var isThousands = count > 1 || (digitsAfter == 3 && integerPart != "0" && integerPart.Length > 0);
            canonical = isThousands ? clean.Replace(separator.ToString(), "") : clean.Replace(separator, '.');
        }

        if (!decimal.TryParse(canonical, NumberStyles.Number, CultureInfo.InvariantCulture, out var result))
        {
            return false;
        }

        number = negative ? -result : result;
        return true;
    }

    private static bool Compose(int year, int month, int day, out DateOnly date)
    {
        date = default;
        if (year is < 1 or > 9999 || month is < 1 or > 12 || day < 1 || day > DateTime.DaysInMonth(year, month))
        {
            return false;
        }

        date = new DateOnly(year, month, day);
        return true;
    }

    private static int FullYear(string text)
    {
        var year = int.Parse(text, CultureInfo.InvariantCulture);
        return text.Length == 2 ? (year <= 69 ? 2000 + year : 1900 + year) : year;
    }

    [GeneratedRegex(@"^(\d{4})[/\-.](\d{1,2})[/\-.](\d{1,2})$")]
    private static partial Regex YearFirstRegex();

    [GeneratedRegex(@"^(\d{1,2})[/\-.](\d{1,2})[/\-.](\d{4}|\d{2})$")]
    private static partial Regex DayFirstRegex();

    [GeneratedRegex(@"^(\d{1,2})\s+([A-Za-z]+)\.?\s+(\d{4})$")]
    private static partial Regex DayMonthNameRegex();

    [GeneratedRegex(@"^([A-Za-z]+)\.?\s+(\d{1,2}),?\s+(\d{4})$")]
    private static partial Regex MonthNameDayRegex();

    [GeneratedRegex(@"(?i)(?<![a-z])(rp|idr|usd|sgd|eur|myr)(?![a-z])\.?|[$€£]")]
    private static partial Regex CurrencySymbolRegex();
}
