# Arquitetura Técnica — NeuroGuard

Este documento descreve como o NeuroGuard é construído, por que cada decisão foi tomada e quais são as limitações conhecidas.
Para executar o sistema, veja os READMEs de [`backend/`](../backend/README.md), [`frontend/`](../frontend/README.md) e [`data/`](../data/README.md).

## 1. Objetivo

Classificar automaticamente o **estágio do sono** a partir de um sinal de EEG, em blocos de 30 segundos, mostrar o resultado em tempo real e **medir os próprios acertos** comparando-os com a marcação de especialistas.

Os estágios seguem o padrão AASM: **W** (vigília), **N1** (sono muito leve), **N2** (sono leve), **N3** (sono profundo) e **R** (REM).

## 2. Visão geral

```
data/prepare_dataset.py      backend                                                    frontend
┌────────────────────────┐   ┌──────────────────────────────────────────────────────┐   ┌──────────────────┐
│ EDF (PhysioNet)        │   │ NeuroGuard.Api                                       │   │ Painel Angular   │
│   ↓ Python (MNE)       │   │  SessionRunner ─► SpectralAnalyzer ─► LdaClassifier  │   │                  │
│ CSV: sinal + estágios  │──►│       │        (NeuroGuard.Core)                     │   │ consulta a cada  │
│ (100 Hz, AASM)         │   │       ▼                                              │   │ 1 s              │
└────────────────────────┘   │  PostgreSQL ◄── Entity Framework                     │   │                  │
                             │       ▲                                              │   │                  │
                             │  Controllers REST ───────── JSON ────────────────────│──►│                  │
                             └──────────────────────────────────────────────────────┘   └──────────────────┘
```

## 3. Componentes

### 3.1 Preparação dos dados (`data/prepare_dataset.py`)
Roda uma vez, antes do sistema. Converte as gravações EDF do PhysioNet em CSVs simples:
- escolhe um canal de EEG (`Fpz-Cz` no Sleep-EDF, `F4-M1` no Haaglanden);
- converte os rótulos para AASM (no Sleep-EDF, os estágios 3 e 4 viram N3);
- descarta blocos sem rótulo válido e recorta a gravação: o período de sono mais 30 minutos de vigília antes e depois;
- reamostra para 100 Hz (o Haaglanden vem a 256 Hz).

### 3.2 `NeuroGuard.Core` — a ciência
Biblioteca sem dependência de web ou banco, reaproveitada pela API, pelas ferramentas e pelos testes.

| Pasta | Conteúdo |
|---|---|
| `Domain` | Estágios do sono e o formato das gravações (100 Hz, época de 30 s, 3000 amostras) |
| `Signal` | As cinco bandas e o `SpectralAnalyzer` (média, janela de Hann, FFT, energia por banda) |
| `Classification` | Características, classificador LDA, treino e modelo serializável em JSON |
| `Evaluation` | Matriz de confusão, acurácia, kappa de Cohen, precisão, revocação e F1 |
| `Data` | Leitura das gravações preparadas |

### 3.3 `NeuroGuard.Tools` — treino e avaliação
Programa de linha de comando com três comandos: `crossval` (validação cruzada no conjunto de desenvolvimento), `train` (treina e salva o modelo) e `evaluate` (avalia em um conjunto). Os conjuntos de teste exigem `--final`: só podem ser avaliados com o modelo definitivo.

### 3.4 `NeuroGuard.Api` — REST, simulador e banco
- **`SessionRunner`**: roda em segundo plano e reproduz uma gravação como se fosse ao vivo. A cada época, analisa o sinal, classifica, grava o resultado e espera até a próxima chegar. A espera é de `30 s ÷ velocidade`, então a velocidade 1 é tempo real e a 30 dá uma época por segundo.
- **`StartupInitializer`**: ao iniciar, aplica as migrações, copia o catálogo de gravações para o banco e marca como "Interrompida" qualquer sessão que ficou "Em andamento" porque a aplicação foi fechada.
- **Controllers**: gravações e sessões (iniciar, parar, apagar, listar, épocas, sinal ao vivo, resumo).

### 3.5 Banco de dados (PostgreSQL)

```
Recordings            Sessions                         EpochResults
──────────            ────────                         ────────────
Code (PK)  1 ──── N   Id (PK)                 1 ──── N Id (PK)
Dataset               RecordingCode (FK)               SessionId (FK)
Channel               SpeedFactor, Status              EpochIndex  (único por sessão)
SourceSamplingRateHz  TotalEpochs, ProcessedEpochs     TrueStage, PredictedStage, Confidence
EpochCount            StartedAtUtc, FinishedAtUtc      Delta, Theta, Alpha, Sigma, Beta, TotalPower
                      ModelDescription, Error          ProbabilityWake … ProbabilityRem
```

- Apagar uma sessão apaga seus resultados (cascata). Uma gravação que já tem sessões não pode ser apagada.
- Os estágios ficam gravados como texto legível ("W", "N1"…) e o status como texto ("Running"…).
- Há um índice único em (`SessionId`, `EpochIndex`) e outro em `StartedAtUtc`, que servem às consultas do painel.
- O sinal bruto **não** vai para o banco: é grande e ninguém o consulta. O banco guarda o que é calculado e consultado.
- A senha do banco fica nos *user secrets* do .NET, fora do repositório.

### 3.6 `frontend` — painel Angular
Mostra a sessão selecionada: estágio atual, energia das bandas, sinal de EEG, hipnograma (especialista × sistema) e o desempenho (acurácia, kappa, matriz de confusão). A cada **1 segundo**, o `MonitoringStore` consulta a API e pede só as épocas novas.

## 4. Processamento de sinais

Para cada época de 30 s:

1. **Remoção da média.** O nível contínuo do eletrodo não é atividade cerebral.
2. **Janela de Hann.** Suaviza as bordas da época e reduz o vazamento espectral: a energia de uma frequência não se espalha para as vizinhas.
3. **FFT** (MathNet.Numerics). A resolução é de 1/30 Hz.
4. **Potência por banda**: soma de |X|² nos pontos de cada banda, normalizada para µV². As bandas são contíguas de 0,5 a 30 Hz, então as cinco potências relativas somam 1.
5. **Características**: log10 de cada potência relativa. O logaritmo aproxima a distribuição de uma curva normal, que é o que o LDA supõe.

A potência **relativa** torna a análise independente da amplitude do sinal, o que ajuda a comparar pessoas e equipamentos.

## 5. Classificação

O classificador é um **LDA** (Análise Discriminante Linear): supõe que as características de cada estágio formam uma nuvem em torno de um centro, com a mesma forma para todos os estágios. O treino estima o centro de cada estágio e a forma comum (covariância agrupada, com uma pequena regularização).
Para classificar, calcula-se uma pontuação linear por estágio e converte-se em probabilidades (softmax). O modelo cabe em um JSON legível
(`backend/NeuroGuard.Api/Models/lda-model.json`). As probabilidades a priori são uniformes (veja a seção 7).

## 6. Validação

Três conjuntos, de pessoas diferentes:

| Conjunto | Pessoas | Uso |
|---|---|---|
| `sleep-edf-dev` | 4 | Treino e escolha de configurações (validação cruzada "deixe uma gravação de fora") |
| `sleep-edf-test` | 4, outras | Teste com pessoas novas da mesma fonte |
| `hmc-external` | 3 | Teste externo: outro hospital, equipamento e canal |

Os conjuntos de teste foram avaliados **uma única vez**, depois do modelo fixado. Se o resultado fosse visto e o modelo ajustado para melhorá-lo, o teste deixaria de medir o desempenho com dados novos.

**Métricas:**
- **Acurácia**, sempre comparada com a de um "sistema" que responde o estágio mais comum. Como a vigília e o N2 dominam, a acurácia sozinha engana.
- **Kappa de Cohen**: a concordância com o especialista descontando a que ocorreria por acaso. É a medida padrão na literatura de classificação do sono.
- **Precisão, revocação e F1 por estágio**, e a **matriz de confusão**, que mostra quais estágios são confundidos.

Os resultados estão em [`results/`](results/), e o resumo, no [`README.md`](../README.md) da raiz.

## 7. Decisões de projeto

| Decisão | Justificativa |
|---------|---------------|
| Estudo de caso de **estágios do sono** | Os dados são reais, abertos e rotulados por especialistas, então o sistema pode ser medido contra uma referência |
| EEG real em **replay**, sem sensor | Mantém o foco no software e no algoritmo. A reprodução com velocidade ajustável é honesta sobre o que é |
| **LDA** em vez de regras fixas | É treinável, mensurável, explicável (pesos e vieses em um JSON) e fácil de trocar (`IStageClassifier`) |
| Cinco bandas, potência relativa em log | Estágios diferentes se distinguem por mais de duas bandas; o log aproxima a normalidade |
| Padrão **AASM** | É o manual atual. O Sleep-EDF usa o antigo, e a conversão (3+4 → N3) é uma renomeação, documentada |
| **PostgreSQL** relacional | Os dados têm relações claras (gravação → sessão → época), e as consultas do painel (histórico, matriz de confusão) são consultas SQL |
| **Consulta periódica** (1 s) em vez de SignalR | É mais simples, e para um painel que atualiza a cada segundo o efeito para o usuário é o mesmo |
| Probabilidades a priori **uniformes** | Na validação cruzada (só no conjunto de desenvolvimento), as probabilidades empíricas deram acurácia (67,2% contra 64,9%) e kappa (0,544 contra 0,533) um pouco maiores, mas pioraram bastante o N1 (revocação de 56% para 23%) e o F1 médio (0,575 contra 0,596). Escolheu-se tratar os estágios por igual |
| Conjuntos de teste avaliados **uma vez** | Evita ajustar o modelo ao exame (veja a seção 6) |
| Senha nos *user secrets* | Credenciais não podem ir para um repositório público |
| .NET 8 (LTS) | Suporte de longo prazo |
| MathNet.Numerics | Biblioteca consolidada de FFT e álgebra linear para .NET |

## 8. Limitações

- **Um único canal** de EEG e **sem remoção de artefatos** (piscadas, movimento muscular).
- **Poucas pessoas** (4 + 4 + 3). Os intervalos de incerteza seriam largos, e o N3 varia muito entre pessoas (de 23 a 224 épocas nas gravações do Haaglanden).
- **Generalização limitada.** Em outro hospital (canal `F4-M1` em vez de `Fpz-Cz`, 256 Hz reamostrado para 100 Hz), o kappa cai de 0,565 para 0,304. N3 e REM são os mais afetados.
- **N1 é o estágio mais difícil**, até para especialistas, e aqui tem baixa precisão (26,8% no teste).
- O Sleep-EDF vem de voluntários saudáveis; o Haaglanden, de pacientes de uma clínica do sono.
- O "tempo real" é uma reprodução de gravações. Não há aquisição ao vivo.
- A conversão dos rótulos de Rechtschaffen & Kales para AASM renomeia os estágios, mas não reavalia a marcação.

## 9. Trabalhos futuros

- Testar com mais pessoas e com outras pessoas do Haaglanden, que serviriam como novo conjunto de teste.
- Remover artefatos e usar mais de um canal.
- Experimentar modelos mais ricos sobre as mesmas características.
- Aquisição com um sensor real no lugar do replay.
