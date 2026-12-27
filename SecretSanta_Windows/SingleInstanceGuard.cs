using System.Runtime.InteropServices;

namespace SecretSanta.Desktop;

internal sealed class SingleInstanceGuard : IDisposable
{
    private const string MutexName = @"Local\SecretSantaDesktop";
    private const string ActivationEventName = @"Local\SecretSantaDesktopActivation";

    private readonly Mutex _mutex;
    private readonly EventWaitHandle _activationEvent;
    private readonly EventWaitHandle _stopEvent = new(false, EventResetMode.AutoReset);
    private readonly Thread _listenerThread;
    private readonly Lock _sync = new();
    private Form? _mainForm;
    private bool _activationPending;
    private bool _mainFormShown;
    private bool _disposed;

    private SingleInstanceGuard(Mutex mutex)
    {
        _mutex = mutex;
        _activationEvent = new EventWaitHandle(false, EventResetMode.AutoReset, ActivationEventName);
        _listenerThread = new Thread(ListenForActivation)
        {
            IsBackground = true,
            Name = "Secret Santa activation listener"
        };
        _listenerThread.Start();
    }

    public static SingleInstanceGuard? TryAcquire()
    {
        var mutex = new Mutex(false, MutexName);
        bool acquired;
        try
        {
            acquired = mutex.WaitOne(0);
        }
        catch (AbandonedMutexException)
        {
            acquired = true;
        }

        if (!acquired)
        {
            mutex.Dispose();
            return null;
        }

        return new SingleInstanceGuard(mutex);
    }

    public static void ActivateExistingInstance()
    {
        for (var attempt = 0; attempt < 8; attempt++)
        {
            try
            {
                using var activationEvent = EventWaitHandle.OpenExisting(ActivationEventName);
                activationEvent.Set();
                return;
            }
            catch (WaitHandleCannotBeOpenedException)
            {
                Thread.Sleep(50);
            }
            catch (UnauthorizedAccessException)
            {
                return;
            }
        }
    }

    public void Attach(Form mainForm)
    {
        lock (_sync)
        {
            _mainForm = mainForm;
            _mainForm.Shown += MainForm_Shown;
            _mainForm.FormClosed += MainForm_FormClosed;
        }
    }

    public void Dispose()
    {
        lock (_sync)
        {
            if (_disposed) return;
            _disposed = true;
        }

        _stopEvent.Set();
        _listenerThread.Join(TimeSpan.FromSeconds(1));
        _stopEvent.Dispose();
        _activationEvent.Dispose();
        _mutex.ReleaseMutex();
        _mutex.Dispose();
    }

    private void ListenForActivation()
    {
        WaitHandle[] handles = [_activationEvent, _stopEvent];
        while (WaitHandle.WaitAny(handles) == 0)
        {
            QueueActivation();
        }
    }

    private void MainForm_Shown(object? sender, EventArgs e)
    {
        bool activate;
        lock (_sync)
        {
            _mainFormShown = true;
            activate = _activationPending;
            _activationPending = false;
        }

        if (activate)
        {
            QueueActivation();
        }
    }

    private void MainForm_FormClosed(object? sender, FormClosedEventArgs e)
    {
        lock (_sync)
        {
            _mainForm = null;
            _mainFormShown = false;
        }
    }

    private void QueueActivation()
    {
        Form? form;
        lock (_sync)
        {
            if (_disposed) return;
            form = _mainForm;
            if (form == null || !_mainFormShown)
            {
                _activationPending = true;
                return;
            }
        }

        try
        {
            if (!form.IsDisposed)
            {
                form.BeginInvoke(ActivateMainForm, form);
            }
        }
        catch (InvalidOperationException)
        {
            // The window may have closed or disposed between the check and the UI dispatch.
        }
    }

    private static void ActivateMainForm(Form form)
    {
        if (form.IsDisposed) return;

        if (form.WindowState == FormWindowState.Minimized)
        {
            ShowWindow(form.Handle, SwRestore);
            form.WindowState = FormWindowState.Normal;
        }

        var foregroundWindow = GetForegroundWindow();
        var foregroundThread = GetWindowThreadProcessId(foregroundWindow, out _);
        var currentThread = GetCurrentThreadId();
        var attached = foregroundThread != currentThread
            && AttachThreadInput(currentThread, foregroundThread, true);

        try
        {
            var wasTopMost = form.TopMost;
            form.TopMost = true;
            try
            {
                form.Show();
                form.Activate();
                BringWindowToTop(form.Handle);
                SetForegroundWindow(form.Handle);
            }
            finally
            {
                form.TopMost = wasTopMost;
            }
        }
        finally
        {
            if (attached)
            {
                AttachThreadInput(currentThread, foregroundThread, false);
            }
        }
    }

    private const int SwRestore = 9;

    [DllImport("user32.dll")]
    private static extern bool ShowWindow(IntPtr window, int command);

    [DllImport("user32.dll")]
    private static extern bool BringWindowToTop(IntPtr window);

    [DllImport("user32.dll")]
    private static extern bool SetForegroundWindow(IntPtr window);

    [DllImport("user32.dll")]
    private static extern IntPtr GetForegroundWindow();

    [DllImport("user32.dll")]
    private static extern uint GetWindowThreadProcessId(IntPtr window, out uint processId);

    [DllImport("user32.dll")]
    private static extern bool AttachThreadInput(uint attach, uint attachTo, bool attachState);

    [DllImport("kernel32.dll")]
    private static extern uint GetCurrentThreadId();
}
