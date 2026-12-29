using System.Diagnostics;
using CleverSys.Application.Features.Backup;
using MediatR;
using Microsoft.Extensions.DependencyInjection;

namespace CleverSys.Infrastructure.Services;

/// <summary>
/// مشغّل النسخة اليومية: بيسأل كل نص ساعة «هل فات يوم من غير نسخة؟»، والرد نفسه في
/// الأمر RunDailyBackupIfDue — يعني ما فيش نسختين في نفس اليوم مهما اتكرر الفحص.
/// </summary>
public sealed class DailyBackupScheduler(IServiceScopeFactory scopeFactory) : IDisposable
{
    private static readonly TimeSpan CheckInterval = TimeSpan.FromMinutes(30);

    private CancellationTokenSource? _cancellation;
    private Task? _loop;

    public void Start()
    {
        if (_loop is not null)
        {
            return;
        }

        _cancellation = new CancellationTokenSource();
        _loop = Task.Run(() => LoopAsync(_cancellation.Token));
    }

    private async Task LoopAsync(CancellationToken ct)
    {
        while (!ct.IsCancellationRequested)
        {
            try
            {
                using var scope = scopeFactory.CreateScope();
                var sender = scope.ServiceProvider.GetRequiredService<ISender>();
                await sender.Send(new RunDailyBackupIfDueCommand(), ct);
            }
            catch (OperationCanceledException)
            {
                return;
            }
            catch (Exception ex)
            {
                Debug.WriteLine($"[CleverSys] النسخ الاحتياطي اليومي: {ex.Message}");
            }

            try
            {
                await Task.Delay(CheckInterval, ct);
            }
            catch (OperationCanceledException)
            {
                return;
            }
        }
    }

    public void Dispose()
    {
        _cancellation?.Cancel();
        _cancellation?.Dispose();
    }
}
