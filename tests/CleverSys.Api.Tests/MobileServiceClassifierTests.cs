using CleverSys.Api.Hosting;

namespace CleverSys.Api.Tests;

/// <summary>
/// قرار الحالة اللي الشاشة بتعرضه: شغالة جوّه البرنامج / شغالة كخدمة / بتقوم / واقفة،
/// والسبب العربي لما تكون واقفة.
/// </summary>
public sealed class MobileServiceClassifierTests
{
    private static MobileServiceSnapshot Classify(
        bool runningInApp = false,
        bool health = false,
        WindowsTaskState task = WindowsTaskState.NotRegistered,
        bool portBusy = false,
        bool startWithWindows = false,
        int port = 5080) =>
        MobileServiceClassifier.Classify(runningInApp, port, health, task, portBusy, startWithWindows);

    [Fact]
    public void Running_inside_the_app()
    {
        var snapshot = Classify(runningInApp: true);

        Assert.Equal(MobileServiceState.RunningInApp, snapshot.State);
        Assert.Equal("شغالة", snapshot.StatusText);
        Assert.True(snapshot.IsRunning);
        Assert.Null(snapshot.Reason);
    }

    [Fact]
    public void Running_as_a_windows_service()
    {
        var snapshot = Classify(health: true, task: WindowsTaskState.Running);

        Assert.Equal(MobileServiceState.RunningAsService, snapshot.State);
        Assert.True(snapshot.IsRunning);
        Assert.Contains("خدمة ويندوز", snapshot.Detail);
    }

    [Fact]
    public void Starting_when_the_task_runs_but_the_port_does_not_answer_yet()
    {
        var snapshot = Classify(task: WindowsTaskState.Running);

        Assert.Equal(MobileServiceState.Starting, snapshot.State);
        Assert.Equal("بتقوم", snapshot.StatusText);
        Assert.False(snapshot.IsRunning);
    }

    [Fact]
    public void Stopped_because_the_port_is_taken_by_another_program()
    {
        var snapshot = Classify(portBusy: true);

        Assert.Equal(MobileServiceState.Stopped, snapshot.State);
        Assert.Contains("مشغول", snapshot.Reason);
        Assert.True(snapshot.PortBusy);
    }

    [Fact]
    public void Stopped_with_a_ready_task_says_press_start()
    {
        var snapshot = Classify(task: WindowsTaskState.Ready);

        Assert.Equal(MobileServiceState.Stopped, snapshot.State);
        Assert.Contains("واقفة", snapshot.Reason);
    }

    [Fact]
    public void Stopped_with_a_disabled_task_says_it_is_disabled()
    {
        var snapshot = Classify(task: WindowsTaskState.Disabled);

        Assert.Contains("متعطّلة", snapshot.Reason);
    }

    [Fact]
    public void Autostart_on_but_no_task_explains_the_missing_task()
    {
        var snapshot = Classify(task: WindowsTaskState.NotRegistered, startWithWindows: true);

        Assert.Contains("مش موجودة", snapshot.Reason);
    }

    [Fact]
    public void Plain_stopped_state_tells_the_user_to_press_start()
    {
        var snapshot = Classify();

        Assert.Equal(MobileServiceState.Stopped, snapshot.State);
        Assert.Contains("تشغيل", snapshot.Reason);
    }
}
