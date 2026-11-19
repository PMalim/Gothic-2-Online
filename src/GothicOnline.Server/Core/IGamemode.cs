namespace GothicOnline;

public interface IGamemode
{
    void Start(Server server);
    void Stop() { }
}

/// <summary>
/// Ładuje wskazaną zależność trybu (i jej zależności) raz, do wspólnego kontekstu hosta, zamiast do kontekstu
/// przeładowywanego przy hot-reloadzie. Potrzebne dla bibliotek, które rejestrują się w globalnym stanie .NET
/// (np. sterowniki baz danych: ActivitySource, Meter, timery puli) — w kontekście trybu blokowałyby jego zwolnienie
/// i każde przeładowanie zostawiałoby w pamięci starą wersję. Zmiana wersji takiej biblioteki wymaga restartu serwera.
/// Nie oznaczaj tak bibliotek, które cache'ują typy trybu (np. Dapper) — te mają być przeładowywane razem z nim.
/// </summary>
/// <example><code>[assembly: SharedDependency("MySqlConnector")]</code></example>
[AttributeUsage(AttributeTargets.Assembly, AllowMultiple = true)]
public sealed class SharedDependencyAttribute(string assemblyName) : Attribute
{
    public string AssemblyName { get; } = assemblyName;
}
