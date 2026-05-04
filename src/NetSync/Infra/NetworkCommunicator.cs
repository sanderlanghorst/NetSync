using System.Net;
using System.Net.Sockets;
using Google.Protobuf;
using Google.Protobuf.WellKnownTypes;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace NetSync.Infra;

internal class NetworkCommunicator : ICommunicate
{
    private readonly ILogger<NetworkCommunicator> _logger;
    private readonly TcpListener _tcpListener;
    private UdpClient _udpChannel = null!;
    public string UniqueId { get; private set; }

    private readonly IOptions<NetSyncOptions> _options;

    public List<Client> Clients { get; } = [];
    public IPEndPoint? EndPoint { get; private set; }

    public NetworkCommunicator(IOptions<NetSyncOptions> options, ILogger<NetworkCommunicator> logger)
    {
        _logger = logger;
        _tcpListener = new TcpListener(IPAddress.Any, 0);
        _options = options;
        _logger = logger;
        UniqueId = Guid.CreateVersion7().ToString("N").Substring(16, 16);
    }

    public event EventHandler<IMessage>? WhenBudding;

    public async Task Bud(IMessage message, CancellationToken cancellationToken)
    {
        var serializedMessage = Any.Pack(message).Serialize();
        var broadcastEndPoint = new IPEndPoint(IPAddress.Broadcast, _options.Value.DiscoveryPort);
        await _udpChannel.SendAsync(serializedMessage, serializedMessage.Length, broadcastEndPoint);
    }

    public async Task Prepare(CancellationToken cancellationToken)
    {
        _tcpListener.Start();
        var endPoint = (IPEndPoint)_tcpListener.LocalEndpoint;
        cancellationToken.Register(() => _tcpListener.Stop());

        var localInterfaces = await Dns.GetHostAddressesAsync(Dns.GetHostName(), cancellationToken);
        var localInterface =
            localInterfaces.FirstOrDefault(i => i.AddressFamily == endPoint.AddressFamily)
            ?? localInterfaces.First();
        EndPoint = new IPEndPoint(localInterface, endPoint.Port);

        cancellationToken.Register(() => _tcpListener.Stop());
        _logger.LogInformation("Listening on port {0}", EndPoint!.Port);
        _logger.LogInformation("I am {Id}", UniqueId);
        _udpChannel = new UdpClient();
        _udpChannel.EnableBroadcast = true;
        _udpChannel.Client.SetSocketOption(SocketOptionLevel.Socket, SocketOptionName.ReuseAddress, true);
        _udpChannel.Client.Bind(new IPEndPoint(IPAddress.Any, _options.Value.DiscoveryPort));
        var listenTask = ListenUdpTask(cancellationToken);
        var tcpListenTask = ListenTcpTask(cancellationToken);
        cancellationToken.Register(() =>
        {
            _udpChannel.Close();
            _tcpListener.Stop();
        });

        await Task.WhenAll(listenTask, tcpListenTask);
    }

    private async Task ListenUdpTask(CancellationToken cancellationToken)
    {
        _logger.LogInformation("Listening on port " + _options.Value.DiscoveryPort);

        while (!cancellationToken.IsCancellationRequested)
        {
            try
            {
                var response = await _udpChannel.ReceiveAsync(cancellationToken);
                var any = Any.Parser.ParseFrom(response.Buffer);
                var message = any.ToRegisteredType();
                // filter out own messages

                WhenBudding?.Invoke(this, message);
            }
            catch (SocketException e)
            {
                _logger.LogError(e, e.Message);
            }
        }
    }

    private async Task ListenTcpTask(CancellationToken cancellationToken)
    {
        while (cancellationToken.IsCancellationRequested == false)
        {
            try
            {
                var client = await _tcpListener.AcceptTcpClientAsync(cancellationToken);
                var bytes = await client.GetStream().ReadAllBytesAsync();
                var any = Any.Parser.ParseFrom(bytes);
                var message = any.ToRegisteredType();

                WhenAbsorbing?.Invoke(this, message);
                client.Close();
            }
            catch (Exception e)
            {
                _logger.LogError(e, e.Message);
            }
        }
    }

    public event EventHandler<IMessage>? WhenAbsorbing;

    public async Task Distribute<T>(T message, CancellationToken cancellationToken)
        where T : IMessage<T>
    {
        var sendingTasks = Clients.ToList().Select(async e => await SendMessage(e, message, cancellationToken))
            .ToArray();
        await Task.WhenAll(sendingTasks);
    }

    public async Task Distribute<T>(T message, Client endPoint, CancellationToken cancellationToken)
        where T : IMessage<T>
    {
        var sendingTasks = Clients.Where(e => Equals(e, endPoint)).ToList()
            .Select(async e => await SendMessage(e, message, cancellationToken))
            .ToArray();
        await Task.WhenAll(sendingTasks);
    }

    private async Task SendMessage<T>(Client endPoint, T message, CancellationToken cancellationToken)
        where T : IMessage<T>
    {
        try
        {
            var client = new TcpClient();
            await client.ConnectAsync(endPoint.Endpoint, cancellationToken);
            var m = Any.Pack(message);
            var bytes = m.Serialize();
            await client.GetStream().WriteAsync(bytes, 0, bytes.Length, cancellationToken);
            client.Close();
        }
        catch (SocketException e)
        {
            if (e.SocketErrorCode == SocketError.ConnectionRefused ||
                e.SocketErrorCode == SocketError.HostNotFound ||
                e.SocketErrorCode == SocketError.NetworkUnreachable ||
                e.SocketErrorCode == SocketError.TimedOut)
            {
                Clients.Remove(endPoint);
                _logger.LogDebug($"Removed endpoint {endPoint} due to error: {e.SocketErrorCode}");
            }
        }
        catch (Exception e)
        {
            _logger.LogError(e, e.Message);
        }
    }
}