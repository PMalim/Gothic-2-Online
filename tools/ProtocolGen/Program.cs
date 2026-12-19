using System.Reflection;
using System.Runtime.Loader;
using GothicOnline.Cef;
using GothicOnline.Network;

// Generates the Squirrel client script for every [Message] type of a compiled gamemode.
bool includeCef = args.Contains("--cef", StringComparer.Ordinal);
string[] positional = args.Where(arg => arg != "--cef").ToArray();
if (positional.Length is < 2 or > 3 || args.Length - positional.Length > 1)
{
    Console.Error.WriteLine("Usage: ProtocolGen <gamemode.dll> <output.nut> [channel=250] [--cef]");
    return 2;
}
string assemblyPath = Path.GetFullPath(positional[0]);
string output = Path.GetFullPath(positional[1]);
byte channel = positional.Length == 3 ? byte.Parse(positional[2]) : (byte)250;
var resolver = new AssemblyDependencyResolver(assemblyPath);
AssemblyLoadContext.Default.Resolving += (context, name) =>
    resolver.ResolveAssemblyToPath(name) is { } path ? context.LoadFromAssemblyPath(path) : null;
Assembly gamemode = AssemblyLoadContext.Default.LoadFromAssemblyPath(assemblyPath);
string script = includeCef ? CefProtocol.Generate(gamemode, channel) : ProtocolScript.Generate(gamemode, channel);
Directory.CreateDirectory(Path.GetDirectoryName(output)!);
// Write only on change, so the G2O resource cache is not invalidated needlessly.
if (!File.Exists(output) || File.ReadAllText(output) != script) File.WriteAllText(output, script);
Console.WriteLine($"Protocol: {output}");
return 0;
