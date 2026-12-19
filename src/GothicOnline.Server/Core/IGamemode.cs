namespace GothicOnline;

/// <summary>Entry point for a C# game mode loaded by the server plugin.</summary>
public interface IGamemode
{
    /// <summary>Registers game logic and initializes game-mode state on the game thread.</summary>
    void Start(Server server);
    /// <summary>Completes game-mode cleanup before the plugin releases SDK resources.</summary>
    void Stop() { }
}

/// <summary>
/// Loads a dependency into the host's shared context. Use this for libraries that register
/// process-wide state, such as a database driver's connection pool. Changing the version
/// of a shared dependency requires a server restart. Dependencies that cache game-mode
/// types should stay in the game mode's own load context.
/// </summary>
/// <example><code>[assembly: SharedDependency("MySqlConnector")]</code></example>
[AttributeUsage(AttributeTargets.Assembly, AllowMultiple = true)]
public sealed class SharedDependencyAttribute(string assemblyName) : Attribute
{
    public string AssemblyName { get; } = assemblyName;
}
