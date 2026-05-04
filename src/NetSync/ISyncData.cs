namespace NetSync;

public interface ISyncData
{
    Task Set<T>(string key, T? value, CancellationToken cancellationToken);
    T? Get<T>(string key);
    ICollection<string> List();

    void Clear();
}