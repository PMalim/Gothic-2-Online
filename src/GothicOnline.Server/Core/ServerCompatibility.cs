using System.Reflection;
using System.Runtime.InteropServices;

namespace GothicOnline;

/// <summary>Runtime and native bridge information for this server session.</summary>
public sealed record ServerCompatibility(int NativeBridgeAbi)
{
    public string SdkVersion { get; } = typeof(Server).Assembly
        .GetCustomAttribute<AssemblyInformationalVersionAttribute>()!.InformationalVersion;
    public string Runtime { get; } = RuntimeInformation.FrameworkDescription;
    public Architecture Architecture { get; } = RuntimeInformation.ProcessArchitecture;
    public string BindingVersion => Api.ApiBindingInfo.Version;
    public bool BufferedSnapshots => NativeBridgeAbi >= 5;
    public bool FunctionProbe => NativeBridgeAbi >= 6;
}
