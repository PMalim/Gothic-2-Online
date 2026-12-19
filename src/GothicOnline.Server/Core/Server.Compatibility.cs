namespace GothicOnline;

public sealed partial class Server
{
    /// <summary>SDK, .NET and native bridge information.</summary>
    public ServerCompatibility Compatibility { get; }

    /// <summary>Checks for a callable G2O or Squirrel function. Returns null with a legacy native bridge.</summary>
    public bool? SupportsG2OFunction(string name)
    {
        CheckThread();
        Validate.Identifier(name);
        return Compatibility.FunctionProbe
            ? BridgeValues.Convert<bool>(Invoke(Operation.HasFunction, 0, name, []))
            : null;
    }

    private void RequireCoreFunctions()
    {
        foreach (string name in new[] { "addEventHandler", "removeEventHandler" })
            if (SupportsG2OFunction(name) == false)
                throw new NotSupportedException($"G2O compatibility check failed: required function '{name}' is missing.");
    }

    internal void ReportCompatibility() =>
        Log($"Compatibility: SDK {Compatibility.SdkVersion}, native bridge ABI {Compatibility.NativeBridgeAbi}, " +
            $"{Compatibility.Runtime} {Compatibility.Architecture}, G2O bindings {Compatibility.BindingVersion}, " +
            $"core functions {(Compatibility.FunctionProbe ? "verified" : "unchecked (legacy bridge)")}, buffered snapshots {Compatibility.BufferedSnapshots}.");
}
