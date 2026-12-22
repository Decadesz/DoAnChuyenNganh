namespace CodeLab.Web.Services;

public sealed class DonHangHetHanService(IServiceScopeFactory scopes, ILogger<DonHangHetHanService> logger) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        using var timer = new PeriodicTimer(TimeSpan.FromMinutes(1));
        do
        {
            try
            {
                // Mỗi lượt quét dùng một DbContext riêng.
                await using var scope = scopes.CreateAsyncScope();
                var payments = scope.ServiceProvider.GetRequiredService<PaymentService>();
                await payments.ExpireUnusedOrders();
            }
            catch (Exception ex) when (!stoppingToken.IsCancellationRequested)
            {
                logger.LogError(ex, "Không cập nhật được đơn hết hạn. Sẽ thử lại sau một phút.");
            }
        }
        while (await timer.WaitForNextTickAsync(stoppingToken));
    }
}
