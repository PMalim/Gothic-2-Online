using System.Reflection;
using System.Runtime.Loader;

namespace GothicOnline.Hosting;

internal sealed class GamemodeContext(string assemblyPath, bool inMemory) : AssemblyLoadContext(isCollectible: true)
{
    private readonly AssemblyDependencyResolver resolver = new(assemblyPath);
    private HashSet<string> shared = [];
    internal Assembly LoadMain(string path) => LoadFile(path);
    internal void ShareDependencies(IEnumerable<string> names) => shared = new(names, StringComparer.OrdinalIgnoreCase);
    protected override Assembly? Load(AssemblyName name)
    {
        if (name.Name is { } sharedName && shared.Contains(sharedName)) return SharedDependencies.Load(name, resolver);
        // One shared contract even when a gamemode publishes its own copy.
        Assembly contract = typeof(IGamemode).Assembly;
        AssemblyName current = contract.GetName();
        if (name.Name == current.Name)
        {
            if (name.Version?.Major != current.Version?.Major || name.Version?.Minor != current.Version?.Minor)
                throw new FileLoadException($"Gamemode references SDK {name.Version}, but the host has {current.Version}. Rebuild and redeploy the gamemode against this SDK.");
            return contract;
        }
        string? path = resolver.ResolveAssemblyToPath(name);
        return path is null ? null : LoadFile(path);
    }
    private Assembly LoadFile(string path)
    {
        if (!inMemory) return LoadFromAssemblyPath(path);
        // Read fully and close the file: the build can overwrite it while this version runs.
        using var assembly = new MemoryStream(File.ReadAllBytes(path));
        string symbols = Path.ChangeExtension(path, ".pdb");
        if (!File.Exists(symbols)) return LoadFromStream(assembly);
        using var pdb = new MemoryStream(File.ReadAllBytes(symbols));
        return LoadFromStream(assembly, pdb);
    }
    protected override nint LoadUnmanagedDll(string name)
    {
        string? path = resolver.ResolveUnmanagedDllToPath(name);
        return path is null ? 0 : LoadUnmanagedDllFromPath(path);
    }
}
