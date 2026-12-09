using System.Globalization;
using System.Text;
using NeuroGuard.Core.Evaluation;

namespace NeuroGuard.Tools;

/// <summary>Resultado da avaliação de uma gravação.</summary>
internal sealed record RecordingResult(string Id, ClassificationReport Report);

/// <summary>
/// Transforma os resultados em texto para o console e em Markdown para os relatórios em docs/results.
/// </summary>
internal static class ReportFormatter
{
    private static readonly string[] StageCodes = ["W", "N1", "N2", "N3", "R"];

    private static string Pct(double value) => $"{value * 100:F1}%";

    private static string Num(double value) => value.ToString("F3", CultureInfo.InvariantCulture);

    /// <summary>
    /// Acurácia de um "classificador" que sempre responde o estágio mais comum.
    /// Serve de referência: um sistema útil precisa superar este número e, principalmente, ter kappa bem acima de 0.
    /// </summary>
    public static double BaselineAccuracy(ClassificationReport report) =>
        report.Epochs == 0 ? 0 : (double)report.Stages.Max(s => s.Support) / report.Epochs;

    // ------------------------------------------------------------------
    // Texto para o console
    // ------------------------------------------------------------------

    public static string ToText(string title, IReadOnlyList<RecordingResult> perRecording, ClassificationReport pooled)
    {
        var text = new StringBuilder();
        text.AppendLine(title);
        text.AppendLine(new string('=', title.Length));

        text.AppendLine($"{"Gravação",-10} {"Épocas",7} {"Acurácia",9} {"Kappa",7} {"F1 macro",9}");
        foreach (RecordingResult item in perRecording)
        {
            text.AppendLine($"{item.Id,-10} {item.Report.Epochs,7} {Pct(item.Report.Accuracy),9} {Num(item.Report.Kappa),7} {Num(item.Report.MacroF1),9}");
        }
        text.AppendLine($"{"TOTAL",-10} {pooled.Epochs,7} {Pct(pooled.Accuracy),9} {Num(pooled.Kappa),7} {Num(pooled.MacroF1),9}");
        text.AppendLine($"Referência (sempre o estágio mais comum): acurácia {Pct(BaselineAccuracy(pooled))}, kappa 0.000");
        text.AppendLine();

        text.AppendLine($"{"Estágio",-8} {"Épocas",7} {"Precisão",9} {"Revocação",10} {"F1",7}");
        foreach (StageMetrics stage in pooled.Stages)
        {
            text.AppendLine($"{stage.Stage,-8} {stage.Support,7} {Pct(stage.Precision),9} {Pct(stage.Recall),10} {Num(stage.F1),7}");
        }
        text.AppendLine();

        text.AppendLine("Matriz de confusão (linhas = especialista, colunas = sistema)");
        text.AppendLine($"{"",-6}" + string.Concat(StageCodes.Select(code => $"{code,7}")));
        for (int i = 0; i < StageCodes.Length; i++)
        {
            text.AppendLine($"{StageCodes[i],-6}" + string.Concat(pooled.Matrix[i].Select(count => $"{count,7}")));
        }
        return text.ToString();
    }

    // ------------------------------------------------------------------
    // Markdown
    // ------------------------------------------------------------------

    /// <summary>Documento completo: título, notas e o corpo com as tabelas.</summary>
    public static string ToMarkdown(
        string title,
        IReadOnlyList<string> notes,
        IReadOnlyList<RecordingResult> perRecording,
        ClassificationReport pooled)
    {
        var text = new StringBuilder();
        text.AppendLine($"# {title}");
        text.AppendLine();
        foreach (string note in notes)
        {
            text.AppendLine($"- {note}");
        }
        text.AppendLine();
        text.Append(MarkdownBody(perRecording, pooled, headingLevel: 2));
        return text.ToString();
    }

    /// <summary>As tabelas do relatório (resultado geral, por gravação, por estágio, matriz de confusão).</summary>
    public static string MarkdownBody(
        IReadOnlyList<RecordingResult> perRecording,
        ClassificationReport pooled,
        int headingLevel)
    {
        string h = new('#', headingLevel);
        var text = new StringBuilder();

        text.AppendLine($"{h} Resultado geral");
        text.AppendLine();
        text.AppendLine("| Épocas | Acurácia | Kappa de Cohen | F1 macro | Referência: sempre o estágio mais comum |");
        text.AppendLine("|---:|---:|---:|---:|---:|");
        text.AppendLine($"| {pooled.Epochs} | {Pct(pooled.Accuracy)} | {Num(pooled.Kappa)} | {Num(pooled.MacroF1)} | {Pct(BaselineAccuracy(pooled))} (kappa 0) |");
        text.AppendLine();

        text.AppendLine($"{h} Por gravação");
        text.AppendLine();
        text.AppendLine("| Gravação | Épocas | Acurácia | Kappa | F1 macro |");
        text.AppendLine("|---|---:|---:|---:|---:|");
        foreach (RecordingResult item in perRecording)
        {
            text.AppendLine($"| {item.Id} | {item.Report.Epochs} | {Pct(item.Report.Accuracy)} | {Num(item.Report.Kappa)} | {Num(item.Report.MacroF1)} |");
        }
        text.AppendLine();

        text.AppendLine($"{h} Por estágio");
        text.AppendLine();
        text.AppendLine("| Estágio | Épocas reais | Precisão | Revocação | F1 |");
        text.AppendLine("|---|---:|---:|---:|---:|");
        foreach (StageMetrics stage in pooled.Stages)
        {
            text.AppendLine($"| {stage.Stage} | {stage.Support} | {Pct(stage.Precision)} | {Pct(stage.Recall)} | {Num(stage.F1)} |");
        }
        text.AppendLine();

        text.AppendLine($"{h} Matriz de confusão");
        text.AppendLine();
        text.AppendLine("Linhas: estágio segundo o especialista. Colunas: estágio previsto pelo sistema.");
        text.AppendLine();
        text.AppendLine("| | " + string.Join(" | ", StageCodes) + " |");
        text.AppendLine("|---|" + string.Concat(StageCodes.Select(_ => "---:|")));
        for (int i = 0; i < StageCodes.Length; i++)
        {
            text.AppendLine($"| **{StageCodes[i]}** | " + string.Join(" | ", pooled.Matrix[i]) + " |");
        }
        return text.ToString();
    }

    /// <summary>Grava o texto num arquivo, criando as pastas necessárias.</summary>
    public static void WriteFile(string path, string content)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(path))!);
        File.WriteAllText(path, content, new UTF8Encoding(encoderShouldEmitUTF8Identifier: false));
    }
}
