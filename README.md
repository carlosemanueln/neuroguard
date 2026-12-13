# 🧠 NeuroGuard

> Sistema de **análise espectral de EEG** para **classificação de estágios do sono em tempo real**: lê um sinal de eletroencefalograma, aplica a FFT, mede a energia em cada banda de frequência e identifica o estágio do sono (vigília, N1, N2, N3 ou REM).

---

## 📌 Visão Geral

Hoje, os estágios do sono são marcados à mão por especialistas, em blocos de 30 segundos, o que é lento. Cada estágio tem uma "assinatura" de frequências no EEG: o sono profundo é dominado por ondas lentas (Delta), e a vigília por ondas mais rápidas (Alfa e Beta).

O **NeuroGuard** processa o sinal em blocos de 30 segundos, calcula a energia em cada banda com a **Transformada Rápida de Fourier (FFT)**, classifica o estágio, guarda os resultados em um banco relacional e os mostra em um painel web. Cada previsão é comparada com o estágio marcado pelo especialista, então o sistema mede os próprios acertos.

Nesta etapa não há sensor físico: o sinal vem de **gravações reais** de bases abertas do [PhysioNet](https://physionet.org/), reproduzidas como se chegassem ao vivo (*replay* com velocidade ajustável).

## 🏗️ Arquitetura

```
 Gravações de EEG (CSV)        API REST — C# / .NET 8                       Painel — Angular
 ┌──────────────────┐         ┌─────────────────────────────────┐         ┌────────────────────┐
 │ sinal a 100 Hz   │ ──────► │ Simulador do fluxo (30 s/época) │         │ estágio atual      │
 │ + estágios       │         │ FFT (MathNet.Numerics)          │  JSON   │ bandas de frequência│
 │ do especialista  │         │ Bandas Delta…Beta               │ ◄────── │ sinal de EEG       │
 └──────────────────┘         │ Classificador LDA               │  HTTP   │ hipnograma         │
                              └───────────────┬─────────────────┘         │ desempenho (kappa, │
                                              │ grava                     │ matriz de confusão)│
                                              ▼                           └────────────────────┘
                                       ┌──────────────┐
                                       │ PostgreSQL   │
                                       └──────────────┘
```

Detalhes técnicos, decisões de projeto e limitações em [`docs/ARQUITETURA.md`](docs/ARQUITETURA.md).

## 🔬 Processamento de Sinais

Para cada época de 30 s (3000 amostras a 100 Hz):

1. Remove-se a média do sinal e aplica-se a **janela de Hann**.
2. Calcula-se a **FFT** (biblioteca [`MathNet.Numerics`](https://numerics.mathdotnet.com/)).
3. Soma-se a energia em cada banda e divide-se pela energia total:

   | Banda | Faixa | Associada a |
   |-------|-------|-------------|
   | **Delta** | 0,5 – 4 Hz | sono profundo (N3) |
   | **Theta** | 4 – 8 Hz | sonolência, sono leve, REM |
   | **Alfa** | 8 – 12 Hz | vigília relaxada |
   | **Sigma** | 12 – 15 Hz | fusos do sono (N2) |
   | **Beta** | 15 – 30 Hz | vigília alerta |

4. O logaritmo das cinco energias relativas alimenta um classificador **LDA** (Análise Discriminante Linear), que devolve o estágio previsto e a probabilidade de cada estágio.

## 📊 Resultados

O modelo foi treinado com 4 pessoas do Sleep-EDF e avaliado em pessoas que **nunca viu**. Cada conjunto de teste foi avaliado **uma única vez**, com o modelo já definitivo.

| Avaliação | Pessoas | Acurácia | Kappa de Cohen | Referência (sempre o estágio mais comum) |
|---|---:|---:|---:|---:|
| Validação cruzada (desenvolvimento) | 4 | 64,9% | 0,533 | 47,0% |
| **Teste**: mesma fonte, outras pessoas | 4 | **67,4%** | **0,565** | 44,2% |
| **Teste externo**: outro hospital e equipamento | 3 | **44,6%** | **0,304** | 34,0% |

- Com pessoas novas da mesma fonte, a concordância com o especialista é **moderada** (kappa 0,565). N2 e N3 são os estágios mais bem identificados.
- **N1 é o mais difícil**: vigília, N2 e REM são frequentemente previstos como N1. Isso é esperado, pois o N1 é a transição entre vigília e sono e é difícil até para especialistas.
- Em **outro hospital**, o desempenho cai bastante (N3 e REM sofrem mais). O canal de EEG e o equipamento são diferentes dos do treino, e essa é uma limitação real do modelo. Os números não foram ajustados depois de vistos.

Relatórios completos, com matrizes de confusão, em [`docs/results/`](docs/results/).

## 🧰 Stack Tecnológica

| Camada | Tecnologia |
|--------|------------|
| Back-end | C# · .NET 8 · ASP.NET Core Web API |
| Processamento de sinais | MathNet.Numerics 5.0.0 (FFT e álgebra linear) |
| Banco de dados | PostgreSQL 17 · Entity Framework Core (Npgsql) |
| Front-end | Angular 22 · TypeScript · RxJS · Chart.js |
| Testes | xUnit (back-end) · Vitest (front-end) |
| Preparação dos dados | Python · MNE · NumPy · SciPy |
| Dados | Sleep-EDF e Haaglanden Medisch Centrum (PhysioNet) |
| Controle de versão | Git / GitHub |

## 📂 Estrutura do Repositório

```
neuroguard/
├── backend/        # Solução .NET: Core (ciência), Tools (treino), Api (REST + banco), Tests
├── frontend/       # Painel em Angular
├── data/           # Preparação dos dados de EEG (script em Python)
├── docs/           # Arquitetura, resultados das avaliações e material acadêmico
├── .gitignore
└── README.md
```

## 🚀 Como Executar

Pré-requisitos: **.NET 8 SDK**, **PostgreSQL 17**, **Node.js** LTS e **Python 3** (só para preparar os dados).

1. **Dados:** baixe e prepare as gravações, seguindo [`data/README.md`](data/README.md).
2. **Banco e API:** configure a senha do banco e inicie a API, seguindo [`backend/README.md`](backend/README.md). Ela fica em `http://localhost:5077`.
3. **Painel:** inicie o Angular, seguindo [`frontend/README.md`](frontend/README.md). Ele fica em `http://localhost:4200`.
4. No painel, escolha uma gravação e clique em **Iniciar monitoramento**.

## 🚦 Status do Projeto

- [x] Dados: 11 gravações baixadas, verificadas e preparadas
- [x] FFT, bandas de frequência e classificador LDA
- [x] Avaliação com conjunto de desenvolvimento, conjunto de teste e conjunto externo
- [x] API REST, simulador de fluxo e banco relacional (PostgreSQL)
- [x] Painel Angular com atualização em tempo real
- [x] Testes automatizados (back-end e front-end)

## ⚠️ Limitações

- Um único canal de EEG, sem remoção de artefatos (piscadas, movimento muscular).
- Poucas pessoas: 4 para desenvolvimento, 4 para teste e 3 para o teste externo.
- O "tempo real" é uma **reprodução** de gravações existentes, não uma captura ao vivo.
- Os rótulos do Sleep-EDF seguem o manual antigo (Rechtschaffen & Kales) e foram convertidos para os nomes AASM. A conversão renomeia os estágios, mas não reavalia a marcação.

## 🎓 Contexto Acadêmico

Projeto desenvolvido para a disciplina de **Projeto em Engenharia da Computação** (Universidade do Vale do Paraíba, UNIVAP).

- **Autor:** Carlos Emanuel do Nascimento Barreto
- **Artigo:** [`docs/artigo/`](docs/artigo/)

## 🔗 Repositório

https://github.com/carlosemanueln/neuroguard

```
git clone https://github.com/carlosemanueln/neuroguard.git
```

## 📄 Licença

Distribuído sob a licença MIT. Veja [`LICENSE`](LICENSE) para mais detalhes.
