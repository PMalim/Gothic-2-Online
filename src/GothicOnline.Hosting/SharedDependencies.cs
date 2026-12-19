using System.Reflection;
using System.Runtime.Loader;

namespace GothicOnline.Hosting;

/// <summary>
/// [SharedDependency] assemblies live in the default context for the whole process, so their global
/// registrations (ActivitySource, Meter, timers) do not keep a reloaded gamemode context alive.
/// Their own dependencies are resolved from the directory of the gamemode that requested them.
/// </summary>
internal static class SharedDependencies
{
    private static readonly object gate = new();
    private static readonly Dictionary<string, Assembly> loaded = new(StringComparer.OrdinalIgnoreCase);
    private static AssemblyDependencyResolver? current;
    private static bool hooked;

    internal static Assembly? Load(AssemblyName name, AssemblyDependencyResolver resolver)
    {
        lock (gate)
        {
            current = resolver;
            if (!hooked) { AssemblyLoadContext.Default.Resolving += Resolve; hooked = true; }
            if (loaded.TryGetValue(name.Name!, out var existing))
            {
                if (name.Version is not null && existing.GetName().Version < name.Version)
                    throw new FileLoadException($"Shared dependency {name.Name} {existing.GetName().Version} is already loaded; the gamemode needs {name.Version}. Restart the server to update it.");
                return existing;
            }
            string? path = resolver.ResolveAssemblyToPath(name);
            if (path is null) return null;
            var assembly = AssemblyLoadContext.Default.LoadFromAssemblyPath(path);
            loaded[name.Name!] = assembly;
            return assembly;
        }
    }
    private static Assembly? Resolve(AssemblyLoadContext context, AssemblyName name)
    {
        lock (gate)
        {
            if (name.Name is not null && loaded.TryGetValue(name.Name, out var existing)) return existing;
            string? path = current?.ResolveAssemblyToPath(name);
            if (path is null) return null;
            var assembly = context.LoadFromAssemblyPath(path);
            if (name.Name is not null) loaded[name.Name] = assembly;
            return assembly;
        }
    }
}
