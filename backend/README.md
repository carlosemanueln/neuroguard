# backend/

Back-end do NeuroGuard, em **C# / .NET 8**. Ele lê gravações de EEG, aplica a **FFT**, mede a energia em cada
banda de frequência, **classifica o estágio do sono** (W, N1, N2, N3, R) e guarda os resultados no **PostgreSQL**.
Uma API REST entrega tudo ao painel Angular (veja [`../frontend/`](../frontend/README.md)).

## Os quatro projetos

```
backend/
├── NeuroGuard.sln          Solução: reúne os quatro projetos
├── global.json             Pede o SDK do .NET 8 (aceita versões mais novas)
├── Directory.Build.props   Regras de compilação comuns (qualquer aviso quebra o build)
│
├── NeuroGuard.Core/        Biblioteca com a ciência e as regras (sem web, sem banco)
│   ├── Domain/               Estágios do sono (AASM) e o formato das gravações
│   ├── Signal/               Bandas de frequência e a análise espectral (FFT, MathNet.Numerics)
│   ├── Classification/       Características, classificador LDA, treino e modelo em JSON
│   ├── Evaluation/           Matriz de confusão, acurácia, kappa de Cohen, F1
│   └── Data/                 Leitura das gravações preparadas (data/processed)
│
├── NeuroGuard.Tools/       Programa de linha de comando: treinar e avaliar o modelo
├── NeuroGuard.Api/         API REST + banco de dados + simulador do fluxo de EEG
│   ├── Controllers/          Endpoints (gravações e sessões)
│   ├── Contracts/            Formato dos JSON enviados e recebidos
│   ├── Data/                 Tabelas (Entity Framework) e migrações do PostgreSQL
│   ├── Services/             SessionRunner (replay do sinal) e StartupInitializer (partida)
│   └── Models/               lda-model.json: o modelo treinado
└── NeuroGuard.Tests/       Testes automatizados (xUnit)
```

`Core` não conhece a API nem o banco. É por isso que `Tools` e `Api` reaproveitam exatamente o mesmo código de análise.

## Como o sistema funciona

```
data/processed (CSV)  ──►  SessionRunner  ──►  SpectralAnalyzer  ──►  LdaClassifier  ──►  PostgreSQL
 sinal de EEG, 100 Hz       uma época de          FFT + potência         estágio previsto     tabelas
 + estágios corretos        30 s por vez          em cada banda          + probabilidades     EpochResults
                                                                                                │
                              Painel Angular  ◄──────────  API REST (JSON)  ◄───────────────────┘
                              (consulta a cada 1 s)
```

1. Uma **sessão** reproduz uma gravação como se o sinal chegasse ao vivo de um sensor. A velocidade é ajustável: `1` = tempo real (uma época a cada 30 s); `30` = uma época por segundo.
2. Para cada **época** (30 s = 3000 amostras a 100 Hz): remove-se a média, aplica-se a janela de Hann, calcula-se a FFT e soma-se a energia em cada banda: Delta (0,5–4 Hz), Theta (4–8), Alfa (8–12), Sigma (12–15) e Beta (15–30).
3. O logaritmo das energias relativas alimenta o classificador **LDA**, que devolve o estágio e a probabilidade de cada um.
4. O resultado vai para o banco, junto com o estágio que o especialista marcou, o que permite medir os acertos.

### Banco de dados (PostgreSQL)

Três tabelas relacionadas. As tabelas são criadas pelas **migrações** do Entity Framework, quando a API inicia.

```
Recordings (Code)  1 ──── N  Sessions (Id)  1 ──── N  EpochResults (Id)
 gravações disponíveis        uma execução do          uma época de 30 s: bandas, estágio
 (cópia do manifest.csv)      replay de uma gravação   previsto, estágio verdadeiro, probabilidades
```

Apagar uma sessão apaga os seus resultados (cascata). Uma gravação que já tem sessões não pode ser apagada.

## Como executar

### Pré-requisitos

- **.NET 8 SDK**. Ele inclui o runtime do ASP.NET Core 8, de que a API precisa para rodar. Com só o .NET 10 instalado, o projeto compila, mas a API não inicia.
- **PostgreSQL 17**, em execução na porta 5432.
- **Dados preparados** em `data/processed`. Veja [`../data/README.md`](../data/README.md): `pip install -r data/requirements.txt` e depois `python data/prepare_dataset.py`.

### 1. Configurar a senha do banco (uma vez)

A senha **não fica no repositório**. Ela é guardada nos *user secrets* do .NET, em uma pasta do seu usuário do Windows.
Troque `SUA_SENHA` pela senha do seu PostgreSQL:

```powershell
cd backend
dotnet user-secrets set "ConnectionStrings:Default" "Host=localhost;Port=5432;Database=neuroguard;Username=postgres;Password=SUA_SENHA" --project NeuroGuard.Api
```

### 2. Iniciar a API

```powershell
cd backend
dotnet run --project NeuroGuard.Api
```

Na primeira vez, a API cria o banco `neuroguard`, cria as tabelas e copia o catálogo de gravações.
Quando aparecer `Now listening on: http://localhost:5077`, ela está pronta. Deixe o terminal aberto.

- Documentação interativa dos endpoints: <http://localhost:5077/swagger>
- Para parar: `Ctrl+C`.

### 3. Rodar os testes

```powershell
cd backend
dotnet test NeuroGuard.Tests
```

Os testes não precisam do PostgreSQL nem dos dados reais. Os testes da API usam um banco em memória e gravações de mentira.
Eles verificam a FFT com senoides de resposta conhecida (uma onda de 6 Hz tem de cair na banda Theta), as métricas com contas
feitas à mão e a API de ponta a ponta.

## Endpoints

| Método | Rota | O que faz |
|---|---|---|
| GET | `/api/recordings` | Lista as gravações disponíveis |
| GET | `/api/sessions` | Lista as sessões, da mais recente para a mais antiga |
| POST | `/api/sessions` | Inicia uma sessão: `{ "recordingCode": "SC4041", "speedFactor": 30 }` (velocidade de 1 a 1000) |
| GET | `/api/sessions/{id}` | Dados de uma sessão |
| POST | `/api/sessions/{id}/stop` | Encerra uma sessão em andamento |
| DELETE | `/api/sessions/{id}` | Apaga uma sessão terminada e seus resultados |
| GET | `/api/sessions/{id}/epochs?after=N` | Resultados das épocas depois da época N (o painel pede só as novidades) |
| GET | `/api/sessions/{id}/live` | Sinal da época mais recente (204 se ainda não há nenhuma) |
| GET | `/api/sessions/{id}/summary` | Acurácia, kappa, métricas por estágio e matriz de confusão |

Situações de uma sessão: `Running` (em andamento), `Completed` (concluída), `Stopped` (encerrada pelo usuário),
`Interrupted` (a API foi fechada no meio) e `Failed` (erro).

## Configuração (`NeuroGuard.Api/appsettings.json`)

| Chave | Significado |
|---|---|
| `ConnectionStrings:Default` | Conexão com o PostgreSQL. No arquivo ela vem **sem senha**; a completa vem dos *user secrets* |
| `Data:ProcessedDirectory` | Pasta dos dados preparados (relativa ao projeto da API) |
| `Model:Path` | Arquivo do modelo treinado |
| `Cors:AllowedOrigins` | Endereços do painel autorizados a chamar a API (`http://localhost:4200`) |

## Treinar e avaliar o modelo (`NeuroGuard.Tools`)

O modelo já treinado está em `NeuroGuard.Api/Models/lda-model.json`. Só é preciso usar estes comandos para refazê-lo.

```powershell
cd backend
dotnet run --project NeuroGuard.Tools -- crossval                                  # validação cruzada no conjunto de desenvolvimento
dotnet run --project NeuroGuard.Tools -- train                                     # treina e salva o modelo
dotnet run --project NeuroGuard.Tools -- evaluate --dataset sleep-edf-test --final # avalia num conjunto de teste
```

Os dados se dividem em três conjuntos, e a separação é o que dá credibilidade aos números:

| Conjunto | Pessoas | Para quê |
|---|---|---|
| `sleep-edf-dev` | 4 | Desenvolvimento: escolher e treinar. É o **único** que o treino pode usar |
| `sleep-edf-test` | 4, outras | Teste: mesma fonte, pessoas nunca vistas |
| `hmc-external` | 3 | Teste externo: outro hospital e outro equipamento |

Por isso o comando `evaluate` recusa conjuntos de teste sem a opção `--final`: o teste deve ser feito **uma única vez**,
com o modelo já definitivo. Os relatórios gerados ficam em [`../docs/results/`](../docs/results/).

## Problemas comuns

- **"You must install or update .NET to run this application"** (pedindo `Microsoft.AspNetCore.App` 8.0): falta o runtime do ASP.NET Core 8. Instale o .NET 8 SDK e abra um terminal novo.
- **Erro de conexão ao iniciar a API**: confira se o serviço do PostgreSQL está em execução e se a senha dos *user secrets* está certa.
- **"Manifesto não encontrado"**: os dados ainda não foram preparados. Rode `python data/prepare_dataset.py`.
- **Porta 5077 em uso**: já existe uma API rodando. Feche o outro terminal.
