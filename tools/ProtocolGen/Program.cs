using System.Reflection;
using System.Runtime.Loader;
using GothicOnline.Network;

// Generates the Squirrel client script for every [Message] type of a compiled gamemode.
// Usage: ProtocolGen <gamemode.dll> <output.nut> [channel=250]
if (args.Length is < 2 or > 3)
{
    Console.Error.WriteLine("Usage: ProtocolGen <gamemode.dll> <output.nut> [channel=250]");
    return 2;
}
string assemblyPath = Path.GetFullPath(args[0]);
string output = Path.GetFullPath(args[1]);
byte channel = args.Length == 3 ? byte.Parse(args[2]) : (byte)250;
var resolver = new AssemblyDependencyResolver(assemblyPath);
AssemblyLoadContext.Default.Resolving += (context, name) =>
    resolver.ResolveAssemblyToPath(name) is { } path ? context.LoadFromAssemblyPath(path) : null;
Assembly gamemode = AssemblyLoadContext.Default.LoadFromAssemblyPath(assemblyPath);
string script = ProtocolScript.Generate(gamemode, channel);
Directory.CreateDirectory(Path.GetDirectoryName(output)!);
// Write only on change, so the G2O resource cache is not invalidated needlessly.
if (!File.Exists(output) || File.ReadAllText(output) != script) File.WriteAllText(output, script);
Console.WriteLine($"Protocol: {output}");
return 0;
