using System.Text.Json;
using GothicOnline;
using GothicOnline.Api;

namespace BridgeTests;

/// <summary>Exercises the bindings on the official server via tools/Scripts/test-g2o.ps1.</summary>
public sealed class G2OBindingsGamemode : IGamemode
{
    public void Start(Server server)
    {
        Check(server.Compatibility.BindingVersion == "0.4.2.0", "The binding version is incorrect.");
        Check(Guid.TryParseExact(server.Api.Shared.UuidV4(), "D", out var v4) && v4.Version == 4, "Expected a UUID v4.");
        Check(Guid.TryParseExact(server.Api.Shared.UuidV7(), "D", out var v7) && v7.Version == 7, "Expected a UUID v7.");
        CheckCounter(server);
        CheckJson(server.Api.Json);
        CheckServerDescription(server.Api.Server);
        _ = server.Api.Sky.Raining;
        server.Log("G2O_BINDINGS_OK");
    }

    private static void CheckServerDescription(ServerApi api)
    {
        string original = api.GetServerDescription();
        string maximum = new('x', 8192);
        try
        {
            Check(api.SetServerDescription(maximum), "G2O rejected an 8192-byte description.");
            Check(api.GetServerDescription() == maximum, "G2O changed an 8192-byte description.");
            Check(!api.SetServerDescription(maximum + "x"), "G2O accepted an 8193-byte description.");
            Check(api.GetServerDescription() == maximum, "A rejected description replaced the previous value.");
        }
        finally
        {
            api.SetServerDescription(original);
        }
    }

    private static void CheckCounter(Server server)
    {
        ApiConstants constants = server.Api.Constants;
        Check(constants.PrecisionUnitNanoseconds == 0 && constants.PrecisionUnitMicroseconds == 1
            && constants.PrecisionUnitMilliseconds == 2, "Native precision constants changed.");
        using var counter = new PerformanceCounter(server);
        counter.Start();
        Thread.Sleep(20);
        counter.Stop();
        long nanoseconds = counter.Count(PrecisionUnit.Nanoseconds);
        Check(nanoseconds > 0 && counter.Duration(PrecisionUnit.Nanoseconds) == nanoseconds,
            "The performance counter duration differs from count.");
        Check(counter.Count(PrecisionUnit.Microseconds) == nanoseconds / 1000
            && counter.Duration(PrecisionUnit.Milliseconds) == nanoseconds / 1_000_000, "Precision conversion is incorrect.");
    }

    private static void CheckJson(JsonApi json)
    {
        const string key = "caf\u00E9";
        const string value = "\u010Cau";
        using var utf8 = json.ParseUtf8("{\"" + key + "\":[\"" + value + "\",4]}");
        using var utf8Array = utf8.Table[key];
        Check(utf8Array.Array[0].Text == value && utf8Array.Array[1].Integer == 4, "UTF-8 JSON did not preserve its key and values.");
        var dumped = json.DumpUtf8(utf8, indent: 2, ensureAscii: true);
        Check(dumped.All(char.IsAscii) && dumped.Contains('\n'), "UTF-8 JSON ignored the formatting options.");
        using var document = JsonDocument.Parse(dumped);
        Check(document.RootElement.GetProperty(key)[0].GetString() == value, "UTF-8 JSON dump corrupted Unicode.");
        using var nativeUtf8 = JsonDocument.Parse(json.DumpUtf8(utf8));
        Check(nativeUtf8.RootElement.GetProperty(key)[0].GetString() == value, "UTF-8 JSON dump corrupted raw Unicode.");

        using var ansi = json.ParseAnsi("[\"" + key + "\",42]");
        Check(ansi.Array[0].Text == key && ansi.Array[1].Integer == 42, "ANSI JSON did not preserve its values.");
        using var roundTrip = json.ParseAnsi(json.DumpAnsi(ansi));
        Check(roundTrip.Array[0].Text == key, "ANSI JSON round trip corrupted text.");
        string ascii = json.DumpAnsi(ansi, ensureAscii: true);
        Check(ascii.All(char.IsAscii), "ANSI JSON did not escape non-ASCII characters.");
        using var ansiEscapes = json.ParseAnsi(ascii);
        Check(ansiEscapes.Array[0].Text == key, "ANSI JSON Unicode escape corrupted text.");
        try { using var invalid = json.ParseUtf8("["); }
        catch (GothicApiException) { return; }
        throw new InvalidOperationException("G2O accepted malformed JSON.");
    }

    private static void Check(bool condition, string message)
    {
        if (!condition) throw new InvalidOperationException(message);
    }
}
