using System.Text.Json;
using System.Text.Json.Serialization.Metadata;

namespace GothicOnline;

public sealed partial class Server
{
    // Keep metadata for collectible game-mode types out of the framework's shared options.
    private readonly JsonSerializerOptions configurationJsonOptions = new(JsonSerializerDefaults.Web)
    {
        RespectNullableAnnotations = true,
        RespectRequiredConstructorParameters = true,
    };

    /// <summary>Directory of the deployed game-mode assembly, including during hot reload and rollback.</summary>
    public string GamemodeDirectory { get; }

    /// <summary>Resolves a relative file path within the deployed game-mode directory.</summary>
    public string GetGamemodePath(string relativePath)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(relativePath);
        if (Path.IsPathRooted(relativePath)) throw new ArgumentException("Expected a relative path.", nameof(relativePath));
        string fullPath = Path.GetFullPath(relativePath, GamemodeDirectory);
        string relative = Path.GetRelativePath(GamemodeDirectory, fullPath);
        if (relative is "." or ".." || relative.StartsWith(".." + Path.DirectorySeparatorChar, StringComparison.Ordinal)
            || Path.IsPathRooted(relative))
            throw new ArgumentException("Expected a path inside the game-mode directory.", nameof(relativePath));
        return fullPath;
    }

    /// <summary>Reads a JSON file from the deployed game-mode directory. Invalid JSON fails startup when called from Start.</summary>
    public T LoadConfiguration<T>(string relativePath, JsonSerializerOptions? options = null) =>
        ReadConfiguration(relativePath, file => JsonSerializer.Deserialize<T>(file, options ?? configurationJsonOptions));

    /// <summary>Reads a JSON file using supplied metadata. Use source-generated metadata for collectible game-mode types.</summary>
    public T LoadConfiguration<T>(string relativePath, JsonTypeInfo<T> typeInfo)
    {
        ArgumentNullException.ThrowIfNull(typeInfo);
        return ReadConfiguration(relativePath, file => JsonSerializer.Deserialize(file, typeInfo));
    }

    private T ReadConfiguration<T>(string relativePath, Func<Stream, T?> read)
    {
        string path = GetGamemodePath(relativePath);
        using var file = File.OpenRead(path);
        try
        {
            return read(file) ?? throw new JsonException("Expected a configuration value.");
        }
        catch (JsonException error)
        {
            throw new InvalidDataException($"Invalid game-mode configuration file '{path}'.", error);
        }
    }
}
