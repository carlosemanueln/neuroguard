namespace NeuroGuard.Tools;

/// <summary>
/// Lê as opções da linha de comando no formato <c>--nome valor</c> ou <c>--bandeira</c>.
/// </summary>
internal sealed class CommandLineOptions
{
    private readonly Dictionary<string, string> _values = new(StringComparer.Ordinal);
    private readonly HashSet<string> _flags = new(StringComparer.Ordinal);

    public static CommandLineOptions Parse(IEnumerable<string> args)
    {
        var options = new CommandLineOptions();
        string[] tokens = args.ToArray();

        for (int i = 0; i < tokens.Length; i++)
        {
            if (!tokens[i].StartsWith("--", StringComparison.Ordinal))
            {
                throw new ArgumentException($"Argumento inesperado: '{tokens[i]}'.");
            }

            string name = tokens[i][2..];
            bool hasValue = i + 1 < tokens.Length && !tokens[i + 1].StartsWith("--", StringComparison.Ordinal);
            if (hasValue)
            {
                options._values[name] = tokens[++i];
            }
            else
            {
                options._flags.Add(name);
            }
        }
        return options;
    }

    /// <summary>Valor da opção, ou null se não foi informada.</summary>
    public string? Get(string name) => _values.GetValueOrDefault(name);

    /// <summary>Valor da opção, ou o padrão se não foi informada.</summary>
    public string Get(string name, string defaultValue) => Get(name) ?? defaultValue;

    /// <summary>Indica se a bandeira (opção sem valor) foi informada.</summary>
    public bool HasFlag(string name) => _flags.Contains(name);
}
