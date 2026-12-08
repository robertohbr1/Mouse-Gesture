namespace MouseKeyb;

/// <summary>
/// Interface for managing Windows startup registration.
/// </summary>
public interface IStartupRegistry
{
    void SetStartup(string appName, string executablePath);
    void RemoveStartup(string appName);
}
