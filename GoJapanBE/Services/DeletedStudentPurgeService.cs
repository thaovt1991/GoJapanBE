namespace GoJapanBE.Services;

/// <summary>
/// Job nền chạy mỗi ngày: xóa vĩnh viễn tài khoản học viên đã xóa mềm quá
/// <see cref="AdminUserService.SoftDeleteRetentionDays"/> ngày mà Admin không khôi phục.
/// </summary>
public class DeletedStudentPurgeService : BackgroundService
{
    private static readonly TimeSpan Interval = TimeSpan.FromHours(24);
    private static readonly TimeSpan InitialDelay = TimeSpan.FromMinutes(5);

    private readonly IServiceScopeFactory _scopeFactory;
    private readonly ILogger<DeletedStudentPurgeService> _logger;

    public DeletedStudentPurgeService(IServiceScopeFactory scopeFactory, ILogger<DeletedStudentPurgeService> logger)
    {
        _scopeFactory = scopeFactory;
        _logger = logger;
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        try
        {
            await Task.Delay(InitialDelay, stoppingToken);
            using var timer = new PeriodicTimer(Interval);
            do
            {
                try
                {
                    // IAdminUserService là Scoped → tạo scope riêng cho mỗi lần chạy
                    using var scope = _scopeFactory.CreateScope();
                    var service = scope.ServiceProvider.GetRequiredService<IAdminUserService>();
                    var count = await service.PurgeExpiredAsync(stoppingToken);
                    _logger.LogInformation("Dọn tài khoản đã xóa: đã xóa vĩnh viễn {Count} tài khoản quá hạn.", count);
                }
                catch (Exception ex) when (ex is not OperationCanceledException)
                {
                    _logger.LogError(ex, "Dọn tài khoản đã xóa thất bại.");
                }
            }
            while (await timer.WaitForNextTickAsync(stoppingToken));
        }
        catch (OperationCanceledException)
        {
            // Ứng dụng dừng.
        }
    }
}
