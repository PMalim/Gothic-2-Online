namespace GothicOnline.Hosting;

/// <summary>Private copy of the binaries and dependency manifest for one attempted hot reload.</summary>
internal sealed class GamemodePackage(string directory, string assemblyPath) : IDisposable
{
    internal string AssemblyPath { get; } = assemblyPath;

    internal static GamemodePackage Capture(string assemblyPath)
    {
        if (!File.Exists(assemblyPath)) throw new FileNotFoundException("Gamemode assembly does not exist.", assemblyPath);
        string source = Path.GetDirectoryName(assemblyPath)!;
        string staging = Directory.CreateTempSubdirectory("g2o-gamemode-").FullName;
        var package = new GamemodePackage(staging, Path.Combine(staging, Path.GetFileName(assemblyPath)));
        try
        {
            var options = new EnumerationOptions { RecurseSubdirectories = true, AttributesToSkip = FileAttributes.ReparsePoint };
            foreach (string file in Directory.EnumerateFiles(source, "*", options))
            {
                if (file != assemblyPath && !IsPackageFile(Path.GetFileName(file))) continue;
                string destination = Path.Combine(staging, Path.GetRelativePath(source, file));
                Directory.CreateDirectory(Path.GetDirectoryName(destination)!);
                File.Copy(file, destination);
            }
            return package;
        }
        catch
        {
            package.Dispose();
            throw;
        }
    }

    private static bool IsPackageFile(string name) =>
        Path.GetExtension(name).ToLowerInvariant() is ".dll" or ".pdb" or ".so" or ".dylib"
        || name.Contains(".so.", StringComparison.Ordinal)
        || name.EndsWith(".deps.json", StringComparison.OrdinalIgnoreCase)
        || name.EndsWith(".runtimeconfig.json", StringComparison.OrdinalIgnoreCase);

    public void Dispose()
    {
        // A native or process-wide shared dependency may still be mapped by Windows.
        try { Directory.Delete(directory, recursive: true); }
        catch (IOException) { }
        catch (UnauthorizedAccessException) { }
    }
}
