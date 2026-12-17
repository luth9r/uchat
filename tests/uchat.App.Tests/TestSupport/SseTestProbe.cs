using uchat.App.Models;
using uchat.App.Services;

namespace uchat.App.Tests.TestSupport;

internal sealed class SseTestProbe
{
    private readonly Lock _gate = new();
    private readonly List<SseConnectionState> _states = [];
    private readonly List<(string Type, string Data)> _events = [];
    private readonly List<(string EventType, TaskCompletionSource<string> Waiter)> _eventWaiters = [];
    private readonly List<(SseConnectionState State, TaskCompletionSource Waiter)> _stateWaiters = [];

    public SseTestProbe(SseEventClient client)
    {
        client.ConnectionStateChanged += OnStateChanged;
        client.EventReceived += OnEventReceived;
    }

    public IReadOnlyList<SseConnectionState> States
    {
        get
        {
            lock (_gate)
            {
                return [.. _states];
            }
        }
    }

    public IReadOnlyList<(string Type, string Data)> Events
    {
        get
        {
            lock (_gate)
            {
                return [.. _events];
            }
        }
    }

    public Task<string> WaitForEventAsync(string eventType, TimeSpan? timeout = null)
    {
        var effectiveTimeout = timeout ?? TimeSpan.FromSeconds(5);
        lock (_gate)
        {
            foreach (var (type, data) in _events)
            {
                if (type == eventType)
                {
                    return Task.FromResult(data);
                }
            }

            var tcs = new TaskCompletionSource<string>(TaskCreationOptions.RunContinuationsAsynchronously);
            _eventWaiters.Add((eventType, tcs));
            return tcs.Task.WaitAsync(effectiveTimeout);
        }
    }

    public Task WaitForStateAsync(SseConnectionState state, TimeSpan? timeout = null)
    {
        var effectiveTimeout = timeout ?? TimeSpan.FromSeconds(5);
        lock (_gate)
        {
            if (_states.Contains(state))
            {
                return Task.CompletedTask;
            }

            var tcs = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
            _stateWaiters.Add((state, tcs));
            return tcs.Task.WaitAsync(effectiveTimeout);
        }
    }

    private void OnStateChanged(SseConnectionState state)
    {
        lock (_gate)
        {
            _states.Add(state);
            for (var i = _stateWaiters.Count - 1; i >= 0; i--)
            {
                if (_stateWaiters[i].State == state)
                {
                    _stateWaiters[i].Waiter.TrySetResult();
                    _stateWaiters.RemoveAt(i);
                }
            }
        }
    }

    private void OnEventReceived(string type, string data)
    {
        lock (_gate)
        {
            _events.Add((type, data));
            for (var i = _eventWaiters.Count - 1; i >= 0; i--)
            {
                if (_eventWaiters[i].EventType == type)
                {
                    _eventWaiters[i].Waiter.TrySetResult(data);
                    _eventWaiters.RemoveAt(i);
                }
            }
        }
    }
}
