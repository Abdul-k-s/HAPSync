using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using HAPSync.Models;
using HAPSync.Utils;

namespace HAPSync.Import;

public class LoadParseResult
{
    public List<HAPLoadData> Records { get; set; } = new();
    public List<string> RowErrors { get; set; } = new();
    public LoadUnit? DetectedCoolingUnit { get; set; }
    public LoadUnit? DetectedHeatingUnit { get; set; }
    public AirflowUnit? DetectedAirflowUnit { get; set; }
}

public class LoadFileParser
{
    public static List<HAPLoadData> ParseCsv(string filePath) => Parse(filePath).Records;

    public static LoadParseResult Parse(string filePath) => ParseContent(File.ReadAllText(filePath));

    public static LoadParseResult ParseContent(string content)
    {
        var result = new LoadParseResult();
        if (string.IsNullOrWhiteSpace(content)) return result;

        content = content.TrimStart('\uFEFF');
        var lines = content.Replace("\r\n", "\n").Replace('\r', '\n').Split('\n');
        int headerLineIdx = Array.FindIndex(lines, l => !string.IsNullOrWhiteSpace(l));
        if (headerLineIdx < 0) return result;

        char delimiter = DetectDelimiter(lines[headerLineIdx]);
        var rawHeaders = ParseLine(lines[headerLineIdx], delimiter);
        var headers = rawHeaders.Select(h => h.Trim().ToLowerInvariant()).ToList();

        int gbxmlIdx = FindBestHeader(headers,
            ["gbxml id", "gbxmlid", "space id", "spaceid", "element id", "elementid", "cadobjectid", "id"],
            ["gbxml", "cad object", "element id", "space id"]);
        int numberIdx = FindBestHeader(headers,
            ["space number", "room number", "number", "no", "no.", "space no", "space no."],
            ["space number", "room number", "space no", "room no"]);
        int nameIdx = FindBestHeader(headers,
            ["space name", "room name", "name", "space"],
            ["space name", "room name"],
            ["number", "no.", "id", "type"]);
        int coolingIdx = FindBestHeader(headers,
            ["cooling load", "peak cooling", "total cooling", "design cooling load", "cooling"],
            ["total cooling", "peak cooling", "cooling load", "sensible cooling", "cool"]);
        int heatingIdx = FindBestHeader(headers,
            ["heating load", "peak heating", "total heating", "design heating load", "heating"],
            ["total heating", "peak heating", "heating load", "heat"]);
        int airIdx = FindBestHeader(headers,
            ["supply airflow", "supply air", "airflow", "design airflow", "cfm", "l/s"],
            ["supply airflow", "supply air", "design airflow", "air flow", "airflow", "cfm", "l/s"],
            ["exhaust", "return", "outdoor", "oa ", "ventilation"]);

        if (coolingIdx >= 0) result.DetectedCoolingUnit = DetectLoadUnit(rawHeaders[coolingIdx]);
        if (heatingIdx >= 0) result.DetectedHeatingUnit = DetectLoadUnit(rawHeaders[heatingIdx]);
        if (airIdx >= 0) result.DetectedAirflowUnit = DetectAirflowUnit(rawHeaders[airIdx]);

        for (int i = headerLineIdx + 1; i < lines.Length; i++)
        {
            if (string.IsNullOrWhiteSpace(lines[i])) continue;

            int lineNum = i + 1;
            var cols = ParseLine(lines[i], delimiter);
            var data = new HAPLoadData();

            if (nameIdx >= 0 && nameIdx < cols.Length) data.SpaceName = cols[nameIdx].Trim();
            if (numberIdx >= 0 && numberIdx < cols.Length) data.SpaceNumber = cols[numberIdx].Trim();
            if (gbxmlIdx >= 0 && gbxmlIdx < cols.Length) data.GbXmlId = cols[gbxmlIdx].Trim();

            if (string.IsNullOrWhiteSpace(data.SpaceName) &&
                string.IsNullOrWhiteSpace(data.SpaceNumber) &&
                string.IsNullOrWhiteSpace(data.GbXmlId))
            {
                result.RowErrors.Add($"Line {lineNum}: Missing space identifier (Name, Number, or ID). Row skipped.");
                continue;
            }

            if (coolingIdx >= 0 && coolingIdx < cols.Length && !string.IsNullOrWhiteSpace(cols[coolingIdx]))
            {
                if (TryParseCultureSafeNumber(cols[coolingIdx], out double cool)) data.CoolingLoad = cool;
                else result.RowErrors.Add($"Line {lineNum}: Invalid cooling load value '{cols[coolingIdx].Trim()}'.");
            }

            if (heatingIdx >= 0 && heatingIdx < cols.Length && !string.IsNullOrWhiteSpace(cols[heatingIdx]))
            {
                if (TryParseCultureSafeNumber(cols[heatingIdx], out double heat)) data.HeatingLoad = heat;
                else result.RowErrors.Add($"Line {lineNum}: Invalid heating load value '{cols[heatingIdx].Trim()}'.");
            }

            if (airIdx >= 0 && airIdx < cols.Length && !string.IsNullOrWhiteSpace(cols[airIdx]))
            {
                if (TryParseCultureSafeNumber(cols[airIdx], out double air)) data.Airflow = air;
                else result.RowErrors.Add($"Line {lineNum}: Invalid airflow value '{cols[airIdx].Trim()}'.");
            }

            result.Records.Add(data);
        }

        return result;
    }

    public static char DetectDelimiter(string headerLine)
    {
        int commas = CountUnquoted(headerLine, ',');
        int semicolons = CountUnquoted(headerLine, ';');
        int tabs = CountUnquoted(headerLine, '\t');

        if (tabs > commas && tabs >= semicolons) return '\t';
        if (semicolons > commas && semicolons > tabs) return ';';
        return ',';
    }

    private static int CountUnquoted(string line, char target)
    {
        bool inQuotes = false;
        int count = 0;
        foreach (char c in line)
        {
            if (c == '"') inQuotes = !inQuotes;
            else if (c == target && !inQuotes) count++;
        }
        return count;
    }

    private static int FindBestHeader(List<string> headers, string[] exact, string[] phrases, string[]? exclude = null)
    {
        bool IsExcluded(string h) => exclude != null && exclude.Any(ex => h.Contains(ex, StringComparison.OrdinalIgnoreCase));

        for (int i = 0; i < headers.Count; i++)
        {
            if (IsExcluded(headers[i])) continue;
            string stripped = Regex.Replace(headers[i], @"\s*\([^)]*\)", "").Trim();
            if (exact.Any(e => stripped.Equals(e, StringComparison.OrdinalIgnoreCase)))
                return i;
        }

        foreach (var phrase in phrases)
        {
            for (int i = 0; i < headers.Count; i++)
            {
                if (IsExcluded(headers[i])) continue;
                if (headers[i].Contains(phrase, StringComparison.OrdinalIgnoreCase))
                    return i;
            }
        }

        return -1;
    }

    public static LoadUnit? DetectLoadUnit(string header)
    {
        string h = header.ToLowerInvariant();
        if (h.Contains("(tons)") || h.Contains("(ton)") || Regex.IsMatch(h, @"\btons?\b")) return LoadUnit.Tons;
        if (h.Contains("(mbh)") || h.Contains("kbtu/h") || h.Contains("mbtu/h") || Regex.IsMatch(h, @"\bmbh\b")) return LoadUnit.MBH;
        if (h.Contains("btu/h") || h.Contains("btuh") || h.Contains("btu/hr")) return LoadUnit.BtuPerHour;
        if (h.Contains("(kw)") || Regex.IsMatch(h, @"\bkw\b")) return LoadUnit.kW;
        if (h.Contains("(w)") || h.Contains("(watts)") || Regex.IsMatch(h, @"\bwatts?\b")) return LoadUnit.W;
        return null;
    }

    public static AirflowUnit? DetectAirflowUnit(string header)
    {
        string h = header.ToLowerInvariant();
        if (h.Contains("l/s") || h.Contains("lps") || h.Contains("liters/s")) return AirflowUnit.LitersPerSecond;
        if (h.Contains("cfm") || h.Contains("ft3/min")) return AirflowUnit.CFM;
        return null;
    }

    public static bool TryParseCultureSafeNumber(string raw, out double value)
    {
        value = 0;
        if (string.IsNullOrWhiteSpace(raw)) return false;

        string s = raw.Trim();
        var match = Regex.Match(s, @"^[+-]?[\d\s.,]+");
        if (!match.Success) return false;

        s = match.Value.Replace(" ", "");
        int lastComma = s.LastIndexOf(',');
        int lastDot = s.LastIndexOf('.');

        if (lastComma >= 0 && lastDot >= 0)
        {
            s = lastComma > lastDot ? s.Replace(".", "").Replace(',', '.') : s.Replace(",", "");
        }
        else if (lastComma >= 0)
        {
            int digitsAfterComma = s.Length - lastComma - 1;
            int commaCount = s.Count(c => c == ',');
            s = (commaCount == 1 && digitsAfterComma != 3) ? s.Replace(',', '.') : s.Replace(",", "");
        }

        return double.TryParse(s, NumberStyles.Float, CultureInfo.InvariantCulture, out value);
    }

    private static string[] ParseLine(string line, char delimiter)
    {
        var result = new List<string>();
        bool inQuotes = false;
        var current = new StringBuilder();

        for (int i = 0; i < line.Length; i++)
        {
            if (line[i] == '"')
            {
                if (inQuotes && i + 1 < line.Length && line[i + 1] == '"')
                {
                    current.Append('"');
                    i++;
                }
                else
                {
                    inQuotes = !inQuotes;
                }
            }
            else if (line[i] == delimiter && !inQuotes)
            {
                result.Add(current.ToString());
                current.Clear();
            }
            else
            {
                current.Append(line[i]);
            }
        }
        result.Add(current.ToString());
        return result.ToArray();
    }
}
