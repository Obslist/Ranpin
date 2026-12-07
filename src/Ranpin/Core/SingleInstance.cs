namespace Ranpin.Core;

public sealed class SingleInstance : IDisposable
{
    private Mutex? _mutex;
    private EventWaitHandle? _showEvent;
    private readonly Thread? _listener;

    public bool IsFirst { get; }
    public event Action? ShowRequested;

    public SingleInstance(string appId)
    {
        var mutexName = $@"Local\{appId}.Mutex";
        var eventName = $@"Local\{appId}.Show";

        _mutex = new Mutex(initiallyOwned: false, mutexName);
        try
        {
            IsFirst = _mutex.WaitOne(0);
        }
        catch (AbandonedMutexException)
        {
            // 上一个实例异常退出后留下的互斥量；当前进程接管。
            IsFirst = true;
        }

        if (IsFirst)
        {
            _showEvent = new EventWaitHandle(false, EventResetMode.AutoReset, eventName);
            _listener = new Thread(() =>
            {
                while (true)
                {
                    try
                    {
                        _showEvent.WaitOne();
                        ShowRequested?.Invoke();
                    }
                    catch
                    {
                        return;
                    }
                }
            })
            {
                IsBackground = true,
                Name = "Ranpin.ShowListener"
            };
            _listener.Start();
        }
        else
        {
            TrySignalExisting(eventName);
            _mutex.Dispose();
            _mutex = null;
        }
    }

    private static void TrySignalExisting(string eventName)
    {
        for (var i = 0; i < 8; i++)
        {
            try
            {
                using var handle = EventWaitHandle.OpenExisting(eventName);
                handle.Set();
                return;
            }
            catch
            {
                Thread.Sleep(80);
            }
        }
    }

    public void Dispose()
    {
        try
        {
            _showEvent?.Set();
        }
        catch
        {
            // 忽略。
        }

        _showEvent?.Dispose();
        _showEvent = null;

        if (_mutex != null)
        {
            try
            {
                _mutex.ReleaseMutex();
            }
            catch
            {
                // 未持有互斥量时忽略。
            }

            _mutex.Dispose();
            _mutex = null;
        }
    }
}
