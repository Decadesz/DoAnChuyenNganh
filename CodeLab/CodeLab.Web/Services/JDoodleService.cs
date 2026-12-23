using System.Globalization;
using System.Text.Json;
using System.Text.RegularExpressions;
using CodeLab.Web.Models;

namespace CodeLab.Web.Services;

public record LanChay(string TrangThai, string Output, decimal? Ms, decimal? KB);

public class JDoodleService(HttpClient http, IConfiguration config)
{
    public bool Configured => !string.IsNullOrWhiteSpace(config["JDoodle:ClientId"])
        && !string.IsNullOrWhiteSpace(config["JDoodle:ClientSecret"]);

    private static decimal? So(JsonElement json, string key)
    {
        if (json.TryGetProperty(key, out var value)
            && decimal.TryParse(value.ToString(), NumberStyles.Float, CultureInfo.InvariantCulture, out var number)
            && number >= 0 && number < 100000000000m)
            return number;
        return null;
    }

    // JDoodle có thể ghép log build .NET vào đầu stdout của C#.
    // Chỉ bỏ đúng một khối build thành công. Giữ nguyên mọi dòng sau thời gian build.
    private static readonly Regex DauBuildCSharp = new(
        @"\A(?:[ \t]*(?:/home/Program\.cs\([0-9]+,[0-9]+\): warning CS[0-9]+:[^\r\n]*|Build succeeded\.)?[ \t]*\r?\n)*" +
        @"[ \t]*[0-9]+ Warning\(s\)[ \t]*\r?\n[ \t]*0 Error\(s\)[ \t]*\r?\n" +
        @"(?:[ \t]*\r?\n)*[ \t]*Time Elapsed [0-9]+:[0-9]{2}:[0-9]{2}(?:[.,][0-9]+)?[ \t]*\r?\n",
        RegexOptions.NonBacktracking | RegexOptions.CultureInvariant);

    internal static string TachDauRa(string ngonNgu, string output)
    {
        if (!string.Equals(ngonNgu, "csharp", StringComparison.OrdinalIgnoreCase))
            return output;

        var log = DauBuildCSharp.Match(output);
        return log.Success ? output[log.Length..] : output;
    }

    public static bool Khop(string a, string b, string kieu)
    {
        a = a.ReplaceLineEndings("\n");
        b = b.ReplaceLineEndings("\n");
        return kieu switch
        {
            "Exact" => a == b,
            "TrimEnd" => a.TrimEnd() == b.TrimEnd(),
            "Tokens" => a.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries)
                .SequenceEqual(b.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries)),
            _ => false
        };
    }

    public async Task<LanChay> Chay(BaiNop nop, KetQuaKiemThu test, CancellationToken token)
    {
        var loi = new LanChay("ServiceError", "Chưa nhận đủ dữ liệu từ dịch vụ chấm bài.", null, null);
        if (!Configured) return loi;
        try
        {
            // Chỉ gửi mã nguồn, ngôn ngữ và đầu vào. Đáp án được so sánh ở máy chủ CodeLab.
            using var response = await http.PostAsJsonAsync("https://api.jdoodle.com/v1/execute", new
            {
                clientId = config["JDoodle:ClientId"],
                clientSecret = config["JDoodle:ClientSecret"],
                script = nop.MaNguon,
                language = nop.MaJDoodleLucNop,
                versionIndex = nop.PhienBanJDoodleLucNop.ToString(CultureInfo.InvariantCulture),
                stdin = test.DauVaoLucCham.ReplaceLineEndings("\n")
            }, token);
            if (!response.IsSuccessStatusCode) return loi;
            using var json = JsonDocument.Parse(await response.Content.ReadAsStringAsync(token));
            var data = json.RootElement;
            if (So(data, "statusCode") != 200 || !data.TryGetProperty("output", out var field)
                || field.ValueKind != JsonValueKind.String) return loi;
            var output = field.GetString()!;
            var ms = So(data, "cpuTime") * 1000m;
            var kb = So(data, "memory");
            if (ms == null || kb == null)
                return loi with { Output = string.IsNullOrWhiteSpace(output) ? loi.Output : output };
            output = TachDauRa(nop.MaJDoodleLucNop, output);
            var state = ms > nop.GioiHanThoiGianMsLucNop ? "TimeLimit"
                : kb > nop.GioiHanBoNhoKBLucNop ? "MemoryLimit"
                : Khop(output, test.DauRaMongDoiLucCham, nop.KieuSoSanhLucNop) ? "Passed" : "WrongAnswer";
            return new(state, output, ms, kb);
        }
        catch (Exception ex) when (ex is HttpRequestException or OperationCanceledException or JsonException or InvalidOperationException or IOException)
        {
            return loi;
        }
    }
}
