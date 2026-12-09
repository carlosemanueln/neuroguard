using NeuroGuard.Tools;
using NeuroGuard.Tools.Commands;

const string Usage = """
    NeuroGuard.Tools - treino e avaliação do classificador de estágios do sono.

    Uso:
      dotnet run --project backend/NeuroGuard.Tools -- <comando> [opções]

    Comandos:
      crossval    Validação cruzada "deixe uma gravação de fora" (só no conjunto de desenvolvimento).
                  Serve para escolher configurações sem encostar nos dados de teste.
      train       Treina o modelo final e o salva em JSON.
      evaluate    Avalia um modelo treinado em um conjunto de dados.

    Opções:
      --dataset <nome>      Conjunto de dados (padrão: sleep-edf-dev).
      --data <pasta>        Pasta data/processed (padrão: detectada a partir do repositório).
      --model <arquivo>     Arquivo do modelo (padrão: backend/NeuroGuard.Api/Models/lda-model.json).
      --report <arquivo>    Onde gravar o relatório em Markdown (padrão: docs/results/...).
      --empirical-priors    (train) Usa a frequência de cada estágio como probabilidade a priori.
      --final               (evaluate) Confirma que este é o teste final de um conjunto de teste.
    """;

if (args.Length == 0 || args[0] is "-h" or "--help")
{
    Console.WriteLine(Usage);
    return 0;
}

try
{
    CommandLineOptions options = CommandLineOptions.Parse(args.Skip(1));
    switch (args[0])
    {
        case "crossval":
            return CrossValidateCommand.Run(options);
        case "train":
            return TrainCommand.Run(options);
        case "evaluate":
            return EvaluateCommand.Run(options);
        default:
            Console.Error.WriteLine($"Comando desconhecido: '{args[0]}'.\n");
            Console.Error.WriteLine(Usage);
            return 2;
    }
}
catch (Exception ex) when (ex is ArgumentException or FileNotFoundException or InvalidDataException or InvalidOperationException)
{
    // Erros esperados (uso incorreto, dados ausentes): mensagem curta, sem pilha de chamadas.
    Console.Error.WriteLine($"Erro: {ex.Message}");
    return 1;
}
