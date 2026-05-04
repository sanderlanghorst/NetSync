using System.Net;
using Google.Protobuf;

namespace NetSync;

// TODO: I should not work with IMessage, but rather with a domain type
public interface ICommunicate
{
    /// <summary>
    /// The unique identifier for the communicator instance.
    /// </summary>
    public string UniqueId { get; }
    
    /// <summary>
    ///     When a budding message is received, this event is triggered.
    /// </summary>
    event EventHandler<IMessage> WhenBudding;

    /// <summary>
    ///     Sends a budding message into the void, for discovery purposes.
    /// </summary>
    /// <param name="message"></param>
    /// <param name="cancellationToken"></param>
    /// <returns></returns>
    Task Bud(IMessage message, CancellationToken cancellationToken);

    /// <summary>
    ///     Starts the communicator and prepares it for receiving messages.
    /// </summary>
    /// <param name="cancellationToken"></param>
    /// <returns></returns>
    Task Prepare(CancellationToken cancellationToken);

    /// <summary>
    ///     When a direct message is being received, this event is triggered.
    /// </summary>
    event EventHandler<IMessage> WhenAbsorbing;

    /// <summary>
    ///     Sends a message to all connected clients.
    /// </summary>
    /// <param name="message"></param>
    /// <param name="cancellationToken"></param>
    /// <typeparam name="T"></typeparam>
    /// <returns></returns>
    Task Distribute<T>(T message, CancellationToken cancellationToken) where T : IMessage<T>;

    /// <summary>
    ///     Sends a message to a specific client.
    /// </summary>
    /// <param name="message"></param>
    /// <param name="endPoint"></param>
    /// <param name="cancellationToken"></param>
    /// <typeparam name="T"></typeparam>
    /// <returns></returns>
    Task Distribute<T>(T message, Client endPoint, CancellationToken cancellationToken) where T : IMessage<T>;

    /// <summary>
    ///     The list of clients that are currently connected to the communicator.
    /// </summary>
    List<Client> Clients { get; }

    /// <summary>
    ///     The endpoint of the communicator, which is used for sending and receiving messages.
    /// </summary>
    IPEndPoint? EndPoint { get; }
}