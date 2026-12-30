using CleverSys.Api.Hosting;

namespace CleverSys.Api.Tests;

/// <summary>
/// منطق شاشة «خدمة الموبايل» بلا ويندوز حقيقي ولا شبكة: الحالة، التشغيل والإيقاف،
/// تغيير المنفذ، والتشغيل مع ويندوز.
/// </summary>
public sealed class MobileServiceControllerTests : IDisposable
{
    private readonly string _dir = Path.Combine(Path.GetTempPath(), "cleversys-service-controller", Guid.NewGuid().ToString("N"));
    private readonly string? _fakeExe;

    public MobileServiceControllerTests()
    {
        Directory.CreateDirectory(_dir);

        // بعض السيناريوهات بتحتاج ملف CleverSys.Api.exe موجود في مجلد التشغيل.
        _fakeExe = Path.Combine(AppContext.BaseDirectory, MobileApiExecutableLocator.ExecutableName);
        if (!File.Exists(_fakeExe))
        {
            File.WriteAllText(_fakeExe, string.Empty);
        }
    }

    public void Dispose()
    {
        try
        {
            if (_fakeExe is not null && File.Exists(_fakeExe))
            {
                File.Delete(_fakeExe);
            }
        }
        catch (IOException)
        {
            // مش مشكلة لو الملف مقفول.
        }

        try
        {
            Directory.Delete(_dir, recursive: true);
        }
        catch (IOException)
        {
            // نفس السبب.
        }
    }

    private MobileServiceController Create(
        FakeRuntime? runtime = null,
        FakeCommands? commands = null,
        int port = 5080)
    {
        runtime ??= new FakeRuntime();
        commands ??= new FakeCommands();
        var store = new MobileServiceSettingsStore(Path.Combine(_dir, "mobile-service.json"));
        store.Save(new MobileServiceSettings { Port = port });
        return new MobileServiceController(runtime, commands, store);
    }

    [Fact]
    public async Task Snapshot_reports_running_inside_the_app()
    {
        var runtime = new FakeRuntime { IsRunning = true };
        var controller = Create(runtime);

        var snapshot = await controller.GetSnapshotAsync();

        Assert.Equal(MobileServiceState.RunningInApp, snapshot.State);
        Assert.True(snapshot.IsRunning);
        Assert.Equal(5080, snapshot.Port);
    }

    [Fact]
    public async Task Snapshot_reports_the_reason_when_the_port_is_taken()
    {
        var commands = new FakeCommands { PortBusy = true };
        var controller = Create(commands: commands);

        var snapshot = await controller.GetSnapshotAsync();

        Assert.Equal(MobileServiceState.Stopped, snapshot.State);
        Assert.Contains("مشغول", snapshot.Reason);
    }

    [Fact]
    public async Task Start_refuses_when_the_port_is_taken_and_does_not_open_a_second_server()
    {
        var runtime = new FakeRuntime();
        var commands = new FakeCommands { PortBusy = true };
        var controller = Create(runtime, commands);

        var result = await controller.StartAsync();

        Assert.False(result.Ok);
        Assert.Contains("مشغول", result.Message);
        Assert.Equal(0, runtime.StartCalls);
    }

    [Fact]
    public async Task Start_opens_the_server_on_the_saved_port()
    {
        var runtime = new FakeRuntime();
        var controller = Create(runtime, port: 6002);

        var result = await controller.StartAsync();

        Assert.True(result.Ok, result.Message);
        Assert.Equal(1, runtime.StartCalls);
        Assert.Equal(6002, runtime.LastStartPort);
    }

    [Fact]
    public async Task Start_reports_the_server_error_as_is()
    {
        var runtime = new FakeRuntime { StartSucceeds = false, StartError = "المنفذ 5080 مشغول." };
        var controller = Create(runtime);

        var result = await controller.StartAsync();

        Assert.False(result.Ok);
        Assert.Equal("المنفذ 5080 مشغول.", result.Message);
    }

    [Fact]
    public async Task Start_prefers_an_existing_windows_task_over_a_second_copy()
    {
        var runtime = new FakeRuntime();
        var commands = new FakeCommands { TaskState = WindowsTaskState.Ready };
        var controller = Create(runtime, commands);

        var result = await controller.StartAsync();

        Assert.True(result.Ok, result.Message);
        Assert.True(commands.Started);
        Assert.Equal(0, runtime.StartCalls);
    }

    [Fact]
    public async Task Start_says_already_running_when_the_service_answers()
    {
        var runtime = new FakeRuntime();
        var commands = new FakeCommands { Health = true };
        var controller = Create(runtime, commands);

        var result = await controller.StartAsync();

        Assert.True(result.Ok);
        Assert.Contains("بالفعل", result.Message);
        Assert.Equal(0, runtime.StartCalls);
    }

    [Fact]
    public async Task Stop_stops_the_server_inside_the_app()
    {
        var runtime = new FakeRuntime { IsRunning = true };
        var controller = Create(runtime);

        var result = await controller.StopAsync();

        Assert.True(result.Ok);
        Assert.Equal(1, runtime.StopCalls);
    }

    [Fact]
    public async Task Stop_stops_the_windows_task_when_that_is_what_runs()
    {
        var commands = new FakeCommands { TaskState = WindowsTaskState.Running };
        var controller = Create(commands: commands);

        var result = await controller.StopAsync();

        Assert.True(result.Ok);
        Assert.True(commands.Stopped);
    }

    [Fact]
    public async Task Save_port_rejects_an_invalid_number()
    {
        var controller = Create();

        var result = await controller.SavePortAsync("abc");

        Assert.False(result.Ok);
        Assert.Contains("رقم", result.Message);
    }

    [Fact]
    public async Task Save_port_keeps_the_new_port_when_the_service_is_stopped()
    {
        var runtime = new FakeRuntime();
        var controller = Create(runtime);

        var result = await controller.SavePortAsync("6005");

        Assert.True(result.Ok, result.Message);
        Assert.Equal(0, runtime.StartCalls);

        var snapshot = await controller.GetSnapshotAsync();
        Assert.Equal(6005, snapshot.Port);
    }

    [Fact]
    public async Task Save_port_restarts_a_running_server_on_the_new_port()
    {
        var runtime = new FakeRuntime { IsRunning = true };
        var controller = Create(runtime);

        var result = await controller.SavePortAsync("6006");

        Assert.True(result.Ok, result.Message);
        Assert.Equal(1, runtime.StopCalls);
        Assert.Equal(6006, runtime.LastStartPort);
    }

    [Fact]
    public async Task Save_port_restarts_the_windows_task_when_it_was_running()
    {
        var commands = new FakeCommands { TaskState = WindowsTaskState.Running };
        var controller = Create(commands: commands);

        var result = await controller.SavePortAsync("6008");

        Assert.True(result.Ok, result.Message);
        Assert.True(commands.Registered);
        Assert.Equal(6008, commands.RegisteredPort);
        Assert.True(commands.Stopped);
        Assert.True(commands.Started);
    }

    [Fact]
    public async Task Autostart_registers_the_windows_task_on_the_saved_port()
    {
        var commands = new FakeCommands();
        var controller = Create(commands: commands, port: 6007);

        var result = await controller.SetStartWithWindowsAsync(true);

        Assert.True(result.Ok, result.Message);
        Assert.True(commands.Registered);
        Assert.Equal(6007, commands.RegisteredPort);
        Assert.EndsWith(MobileApiExecutableLocator.ExecutableName, commands.RegisteredExe);
    }

    [Fact]
    public async Task Autostart_off_unregisters_the_task()
    {
        var commands = new FakeCommands { TaskState = WindowsTaskState.Ready };
        var controller = Create(commands: commands);

        var result = await controller.SetStartWithWindowsAsync(false);

        Assert.True(result.Ok, result.Message);
        Assert.True(commands.Unregistered);
    }

    [Fact]
    public async Task Autostart_failure_is_reported_in_arabic_and_not_saved()
    {
        var commands = new FakeCommands
        {
            RegisterError = new InvalidOperationException("تعذر تسجيل مهمة التشغيل مع ويندوز. شغّل البرنامج كمسؤول (Run as administrator) وجرّب تاني."),
        };
        var controller = Create(commands: commands);

        var result = await controller.SetStartWithWindowsAsync(true);

        Assert.False(result.Ok);
        Assert.Contains("مسؤول", result.Message);

        var snapshot = await controller.GetSnapshotAsync();
        Assert.False(snapshot.StartWithWindows);
    }

    private sealed class FakeRuntime : IMobileApiRuntime
    {
        public bool IsRunning { get; set; }

        public int Port { get; set; } = 5080;

        public bool StartSucceeds { get; set; } = true;

        public string? StartError { get; set; }

        public int StartCalls { get; private set; }

        public int StopCalls { get; private set; }

        public int LastStartPort { get; private set; }

        public Task<MobileServerStartResult> StartAsync(int port, CancellationToken ct = default)
        {
            StartCalls++;
            LastStartPort = port;

            if (!StartSucceeds)
            {
                return Task.FromResult(new MobileServerStartResult(false, StartError));
            }

            IsRunning = true;
            Port = port;
            return Task.FromResult(new MobileServerStartResult(true, null));
        }

        public Task StopAsync(CancellationToken ct = default)
        {
            StopCalls++;
            IsRunning = false;
            return Task.CompletedTask;
        }
    }

    private sealed class FakeCommands : IMobileServiceCommands
    {
        public bool Health { get; set; }

        public bool PortBusy { get; set; }

        public WindowsTaskState TaskState { get; set; } = WindowsTaskState.NotRegistered;

        public bool Registered { get; private set; }

        public bool Unregistered { get; private set; }

        public bool Started { get; private set; }

        public bool Stopped { get; private set; }

        public int RegisteredPort { get; private set; }

        public string? RegisteredExe { get; private set; }

        public Exception? RegisterError { get; set; }

        public Task<bool> HealthRespondsAsync(int port, CancellationToken ct = default) => Task.FromResult(Health);

        public bool IsPortBusy(int port) => PortBusy;

        public WindowsTaskState QueryTask() => TaskState;

        public void RegisterTask(string apiExePath, string workingDirectory, int port)
        {
            if (RegisterError is not null)
            {
                throw RegisterError;
            }

            Registered = true;
            RegisteredExe = apiExePath;
            RegisteredPort = port;
            TaskState = WindowsTaskState.Ready;
        }

        public void UnregisterTask()
        {
            Unregistered = true;
            TaskState = WindowsTaskState.NotRegistered;
        }

        public void StartTask()
        {
            Started = true;
            TaskState = WindowsTaskState.Running;
            // المهمة لما تقوم الخدمة بترد على المنفذ — ده اللي بيتحقق منه المتحكم بعد التشغيل.
            Health = true;
        }

        public void StopTask()
        {
            Stopped = true;
            TaskState = WindowsTaskState.Ready;
        }
    }
}
