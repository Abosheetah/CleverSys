namespace CleverSys.App.Services;

/// <summary>
/// بثّ حدث تغيّر عدد الإشعارات غير المقروءة بين صفحة الإشعارات والقائمة الجانبية.
/// </summary>
public interface INotificationEvents
{
    event Action? Changed;
    void Notify();
}

public sealed class NotificationEvents : INotificationEvents
{
    public event Action? Changed;

    public void Notify() => Changed?.Invoke();
}