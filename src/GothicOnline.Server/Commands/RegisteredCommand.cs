using System.Globalization;
using System.Reflection;
using System.Text;

namespace GothicOnline.Commands;

internal sealed class RegisteredCommand
{
    internal required MethodInfo Method { get; init; }
    internal required object? Target { get; init; }
    internal required CommandInfo Info { get; init; }
    internal required ParameterInfo[] Parameters { get; init; }
    internal required bool HasRest { get; init; }
    internal IEnumerable<string> Names => Info.Aliases.Prepend(Info.Name);

    internal static RegisteredCommand Create(MethodInfo method, object? target, CommandAttribute attribute)
    {
        string where = $"{method.DeclaringType?.Name}.{method.Name}";
        Validate.Identifier(attribute.Name);
        foreach (string alias in attribute.Aliases) Validate.Identifier(alias);
        var parameters = method.GetParameters();
        if (parameters.Length == 0 || parameters[0].ParameterType != typeof(Player))
            throw new ArgumentException($"Command {where}: the first parameter must be Player (the caller).");
        if (method.ReturnType != typeof(void) && method.ReturnType != typeof(string) && !typeof(Task).IsAssignableFrom(method.ReturnType))
            throw new ArgumentException($"Command {where}: return void, string or Task.");
        var arguments = parameters.Skip(1).ToArray();
        bool rest = false;
        for (int i = 0; i < arguments.Length; i++)
        {
            var parameter = arguments[i];
            if (parameter.GetCustomAttribute<RestAttribute>() is not null)
            {
                if (i != arguments.Length - 1 || parameter.ParameterType != typeof(string))
                    throw new ArgumentException($"Command {where}: [Rest] must be the last parameter and a string.");
                rest = true;
            }
            if (!CommandArgumentParser.Supports(parameter.ParameterType))
                throw new ArgumentException($"Command {where}: unsupported parameter type {parameter.ParameterType.Name} ({parameter.Name}).");
            if (i > 0 && Optional(arguments[i - 1]) && !Optional(parameter))
                throw new ArgumentException($"Command {where}: required parameter {parameter.Name} follows an optional one.");
        }
        string usage = "/" + attribute.Name + string.Concat(arguments.Select(p =>
            Optional(p) ? $" [{p.Name}{(p.HasDefaultValue && p.DefaultValue is not null ? "=" + Convert.ToString(p.DefaultValue, CultureInfo.InvariantCulture) : "")}]"
            : p.GetCustomAttribute<RestAttribute>() is not null ? $" <{p.Name}...>" : $" <{p.Name}>"));
        return new RegisteredCommand
        {
            Method = method, Target = target, Parameters = arguments, HasRest = rest,
            Info = new CommandInfo(attribute.Name, attribute.Aliases, attribute.Description, attribute.Permission, usage),
        };
    }

    internal static bool Optional(ParameterInfo parameter) =>
        parameter.HasDefaultValue || Nullable.GetUnderlyingType(parameter.ParameterType) is not null
        || (!parameter.ParameterType.IsValueType && new NullabilityInfoContext().Create(parameter).WriteState == NullabilityState.Nullable);

    internal object?[] Parse(Server server, Player caller, string text)
    {
        var tokens = Tokenize(text, HasRest ? Parameters.Length : int.MaxValue);
        if (tokens.Count > Parameters.Length) throw new CommandArgumentException(CommandArgumentError.TooManyArguments);
        var values = new object?[Parameters.Length + 1];
        values[0] = caller;
        for (int i = 0; i < Parameters.Length; i++)
        {
            var parameter = Parameters[i];
            if (i >= tokens.Count)
            {
                if (!Optional(parameter)) throw new CommandArgumentException(CommandArgumentError.MissingValue) { Parameter = parameter.Name };
                values[i + 1] = parameter.HasDefaultValue ? parameter.DefaultValue : null;
                continue;
            }
            try { values[i + 1] = CommandArgumentParser.Parse(server, parameter.ParameterType, tokens[i]); }
            catch (CommandArgumentException error)
            {
                error.Parameter = parameter.Name;
                throw;
            }
            catch (OverflowException)
            { throw new CommandArgumentException(CommandArgumentError.OutOfRange) { Parameter = parameter.Name }; }
            catch (Exception error) when (error is FormatException or ArgumentException or KeyNotFoundException)
            { throw new CommandArgumentException(CommandArgumentError.InvalidValue, innerException: error) { Parameter = parameter.Name }; }
        }
        return values;
    }

    // Splits on whitespace, honours "quoted text"; the last allowed token keeps the rest of the line.
    private static List<string> Tokenize(string text, int maximum)
    {
        var tokens = new List<string>();
        int i = 0;
        while (i < text.Length)
        {
            while (i < text.Length && char.IsWhiteSpace(text[i])) i++;
            if (i >= text.Length) break;
            if (tokens.Count == maximum - 1) { tokens.Add(text[i..].TrimEnd()); break; }
            var token = new StringBuilder();
            if (text[i] == '"')
            {
                i++;
                while (i < text.Length && text[i] != '"') token.Append(text[i++]);
                i++;
            }
            else while (i < text.Length && !char.IsWhiteSpace(text[i])) token.Append(text[i++]);
            tokens.Add(token.ToString());
        }
        return tokens;
    }
}
