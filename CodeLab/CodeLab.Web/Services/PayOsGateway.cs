using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
namespace CodeLab.Web.Services;
public record PaymentLink(string Id, string Url);
public record PaymentStatus(long OrderCode, decimal Amount, decimal AmountPaid, string Status, string Id);
public class PayOsGateway(HttpClient client, IConfiguration config)
{
    public bool Configured => new[] { "ClientId", "ApiKey", "ChecksumKey" }.All(k => !string.IsNullOrWhiteSpace(config["PayOS:" + k]));
    public static string Sign(string key, string text) => Convert.ToHexString(HMACSHA256.HashData(Encoding.UTF8.GetBytes(key), Encoding.UTF8.GetBytes(text))).ToLowerInvariant();
    private async Task<JsonElement> Request(HttpMethod method, string path, object? body = null)
    {
        if (!Configured)
            throw new InvalidOperationException("Chưa cấu hình khóa payOS trong User Secrets.");
        using var request = new HttpRequestMessage(method, path);
        request.Headers.Add("x-client-id", config["PayOS:ClientId"]);
        request.Headers.Add("x-api-key", config["PayOS:ApiKey"]);
        if (body != null)
            request.Content = JsonContent.Create(body);
        using var response = await client.SendAsync(request);
        response.EnsureSuccessStatusCode();
        using var json = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        var root = json.RootElement;
        if (root.GetProperty("code").GetString() != "00")
            throw new InvalidOperationException("payOS chưa xử lý được yêu cầu. Hãy kiểm tra trạng thái trước khi thử lại.");
        return root.GetProperty("data").Clone();
    }
    public async Task<PaymentLink> Create(long code, decimal amount, long localId, DateTime expires)
    {
        var origin = (config["PayOS:PublicBaseUrl"] ?? "").TrimEnd('/');
        if (!Uri.TryCreate(origin, UriKind.Absolute, out var publicUri)
            || publicUri.Scheme != Uri.UriSchemeHttps
            || !string.IsNullOrEmpty(publicUri.UserInfo)
            || !string.IsNullOrEmpty(publicUri.Query)
            || !string.IsNullOrEmpty(publicUri.Fragment))
        {
            throw new InvalidOperationException(
                "PayOS:PublicBaseUrl phải là địa chỉ HTTPS của website.");
        }
        var returnUrl = origin + "/DonHang/ChiTiet/" + localId;
        var cancelUrl = returnUrl;
        var description = "CODELAB";
        var signature = Sign(config["PayOS:ChecksumKey"]!, $"amount={amount.ToString("0", CultureInfo.InvariantCulture)}&cancelUrl={cancelUrl}&description={description}&orderCode={code}&returnUrl={returnUrl}");
        var data = await Request(HttpMethod.Post, "v2/payment-requests", new
        {
            orderCode = code,
            amount = (long)amount,
            description,
            cancelUrl,
            returnUrl,
            expiredAt = new DateTimeOffset(DateTime.SpecifyKind(expires, DateTimeKind.Utc)).ToUnixTimeSeconds(),
            signature
        });
        if (data.GetProperty("orderCode").GetInt64() != code || data.GetProperty("amount").GetDecimal() != amount)
            throw new InvalidOperationException("Mã hoặc số tiền từ payOS không khớp.");
        var url = data.GetProperty("checkoutUrl").GetString()!;
        if (!Uri.TryCreate(url, UriKind.Absolute, out var uri) || uri.Scheme != "https" || uri.Host != "pay.payos.vn")
            throw new InvalidOperationException("Địa chỉ thanh toán không hợp lệ.");
        return new(data.GetProperty("paymentLinkId").GetString()!, url);
    }
    public async Task<PaymentStatus> Get(long code)
    {
        var d = await Request(HttpMethod.Get, "v2/payment-requests/" + code);
        return new(d.GetProperty("orderCode").GetInt64(), d.GetProperty("amount").GetDecimal(), d.GetProperty("amountPaid").GetDecimal(), d.GetProperty("status").GetString()!, d.GetProperty("id").GetString()!);
    }
    public async Task Cancel(long code) => await Request(HttpMethod.Post, $"v2/payment-requests/{code}/cancel", new { cancellationReason = "Nguoi hoc huy don" });
    // Webhook payment-requests contains scalar fields; reject unsupported objects rather than guessing.
    public bool VerifyWebhook(JsonElement root, out long code)
    {
        code = 0;
        try
        {
            var data = root.GetProperty("data");
            var parts = new List<string>();
            foreach (var p in data.EnumerateObject().OrderBy(p => p.Name, StringComparer.Ordinal))
            {
                string value = p.Value.ValueKind switch
                {
                    JsonValueKind.String => p.Value.GetString() ?? "",
                    JsonValueKind.Null => "",
                    JsonValueKind.Number => p.Value.GetRawText(),
                    JsonValueKind.True => "true",
                    JsonValueKind.False => "false",
                    _ => throw new FormatException()
                };
                parts.Add(p.Name + "=" + value);
            }
            var expected = Convert.FromHexString(Sign(config["PayOS:ChecksumKey"] ?? "", string.Join("&", parts)));
            var actual = Convert.FromHexString(root.GetProperty("signature").GetString() ?? "");
            if (!Configured || !CryptographicOperations.FixedTimeEquals(expected, actual))
                return false;
            code = data.GetProperty("orderCode").GetInt64();
            return true;
        }
        catch (Exception e) when (e is FormatException or InvalidOperationException or KeyNotFoundException) { return false; }
    }
}
