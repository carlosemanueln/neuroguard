using System.Text.Json;

namespace NeuroGuard.Core.Classification;

/// <summary>
/// Modelo LDA (Análise Discriminante Linear) já treinado, pronto para ser salvo em JSON.
/// </summary>
/// <remarks>
/// Para cada estágio, o LDA calcula uma pontuação linear das características:
/// <c>pontuação = pesos · x + viés</c>. O estágio com a maior pontuação vence.
/// O arquivo JSON guarda só esses pesos e vieses, então o modelo é pequeno e legível.
/// </remarks>
/// <param name="Version">Versão do formato do arquivo.</param>
/// <param name="Description">Texto livre sobre como o modelo foi treinado (rastreabilidade).</param>
/// <param name="TrainingSamples">Quantas épocas foram usadas no treino.</param>
/// <param name="FeatureNames">Nome de cada característica (confere com <see cref="FeatureExtractor.FeatureNames"/>).</param>
/// <param name="Classes">Código de cada estágio ("W", "N1", ...), na ordem das linhas de <paramref name="Weights"/>.</param>
/// <param name="Weights">Pesos: uma linha por estágio, uma coluna por característica.</param>
/// <param name="Biases">Viés de cada estágio.</param>
public sealed record LdaModel(
    int Version,
    string Description,
    int TrainingSamples,
    IReadOnlyList<string> FeatureNames,
    IReadOnlyList<string> Classes,
    double[][] Weights,
    double[] Biases)
{
    /// <summary>Versão atual do formato do arquivo.</summary>
    public const int CurrentVersion = 1;

    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        WriteIndented = true,
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
    };

    /// <summary>Serializa o modelo para JSON.</summary>
    public string ToJson() => JsonSerializer.Serialize(this, JsonOptions);

    /// <summary>Reconstrói o modelo a partir de JSON.</summary>
    public static LdaModel FromJson(string json) =>
        JsonSerializer.Deserialize<LdaModel>(json, JsonOptions)
        ?? throw new InvalidDataException("O JSON do modelo está vazio.");

    /// <summary>Salva o modelo em um arquivo.</summary>
    public void Save(string path)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(path))!);
        File.WriteAllText(path, ToJson());
    }

    /// <summary>Carrega o modelo de um arquivo.</summary>
    public static LdaModel Load(string path) => FromJson(File.ReadAllText(path));
}
