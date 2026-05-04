using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using NetSync.App.Protos;

namespace NetSync.App;

public class NetworkService : IHostedService
{
    private readonly Random _random = new();
    private readonly ICommunicate _communicator;
    private readonly ILogger<NetworkService> _logger;
    private readonly IOptions<NetSyncOptions> _options;
    private readonly Task _listenTask = null!;
    private readonly Task _discoveryTask = null!;
    private Task _handoutTask = null!;
    private CancellationTokenSource _cts = null!;

    public NetworkService(ICommunicate communicator, ILogger<NetworkService> logger, IOptions<NetSyncOptions> options)
    {
        _communicator = communicator;
        _logger = logger;
        _options = options;
        if (_options.Value.ManualStart)
        {
            _options.Value.Start += ct => StartAsync(ct).Wait();
            _options.Value.Stop += () => StopAsync().Wait();
        }
    }

    private async Task KeepAlive(CancellationToken token)
    {
        await Task.Delay(200, token);
        if (_communicator.EndPoint != null)
        {
            await _communicator.Bud(
                new DiscoveryShout { Id = _communicator.UniqueId, Address = _communicator.EndPoint.ToString() }, token);
        }

        await Task.Delay(1000, token);
        while (token.IsCancellationRequested == false)
        {
            await _communicator.Bud(new DiscoveryPing { Id = _communicator.UniqueId }, token);
            await Task.Delay(_random.Next(15000, 30000), token);
        }
    }

    async Task IHostedService.StartAsync(CancellationToken cancellationToken)
    {
        if (_options.Value.ManualStart) return;
        await StartAsync(cancellationToken);
    }

    public async Task StartAsync(CancellationToken cancellationToken)
    {
        _cts = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        try
        {
            await _communicator.Prepare(_cts.Token);
            _handoutTask = KeepAlive(_cts.Token);
        }
        catch (Exception e)
        {
            _logger.LogCritical(e, "Error in NetworkService");
        }
    }

    async Task IHostedService.StopAsync(CancellationToken cancellationToken)
    {
        await StopAsync();
    }

    public async Task StopAsync()
    {
        try
        {
            await _cts.CancelAsync();
            await Task.WhenAny(_listenTask, _discoveryTask, _handoutTask);
        }
        catch (OperationCanceledException)
        {
        }
    }
}