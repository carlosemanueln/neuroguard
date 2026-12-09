# frontend/

Painel web do NeuroGuard, uma *Single Page Application* em **Angular 22** (TypeScript). Ele mostra, quase em tempo real, o que o back-end está calculando: o estágio do sono previsto, as bandas de frequência, o sinal de EEG, o hipnograma e o desempenho do sistema em comparação com o especialista.

O projeto Angular fica em [`neuroguard-dashboard/`](neuroguard-dashboard/).

## O que o painel mostra

| Parte | Conteúdo |
|---|---|
| **Nova sessão** | Escolher uma gravação e a velocidade do replay e iniciar o monitoramento |
| **Sessões** | Lista com o progresso de cada sessão; permite selecionar, parar e apagar |
| **Estágio atual** | Estágio previsto para a época mais recente, a confiança e se coincide com o especialista |
| **Bandas de frequência** | Energia relativa de Delta, Theta, Alfa, Sigma e Beta na época mais recente |
| **Sinal de EEG** | Os 30 segundos da época mais recente |
| **Hipnograma** | Estágio ao longo do tempo: especialista (linha preta) × sistema (vermelha tracejada) |
| **Desempenho** | Acurácia, kappa de Cohen, métricas por estágio e matriz de confusão |

## Como executar

### Pré-requisitos

- **Node.js** LTS (testado com a versão 24).
- **A API do back-end em execução** em `http://localhost:5077` (veja [`../backend/README.md`](../backend/README.md)).
  Sem ela, o painel mostra um aviso de que não consegue falar com a API.

### Iniciar o painel

```powershell
cd frontend/neuroguard-dashboard
npm install        # só na primeira vez
npm start
```

Quando aparecer `Local: http://localhost:4200/`, abra esse endereço no navegador. Para parar, `Ctrl+C`.

> No PowerShell do Windows, se aparecer o erro "running scripts is disabled", use `npm.cmd` no lugar de `npm`.

### Rodar os testes

```powershell
cd frontend/neuroguard-dashboard
npm test -- --watch=false
```

Os testes (Vitest) cobrem a lógica do painel: formatação, as configurações dos gráficos, a tela de desempenho (incluindo a matriz de confusão) e o estado do painel (carregamento, erro quando a API não responde, troca de sessão).

### Gerar a versão de produção

```powershell
npm run build
```

Os arquivos saem em `dist/` (que não vai para o Git).

## Como o código está organizado

```
neuroguard-dashboard/src/app/
├── core/                       Dados e lógica, sem desenho de tela
│   ├── models.ts                 Tipos que descrevem os JSON da API
│   ├── neuroguard-api.ts         Cliente HTTP: um método para cada endpoint
│   ├── monitoring-store.ts       Estado do painel e a consulta periódica à API
│   └── stages.ts                 Nomes, cores e formatação dos estágios do sono
├── ui/                         Componentes de tela
│   ├── panel.ts                  Cartão com título, usado por todas as partes
│   ├── session-panel.ts          Formulário de nova sessão e lista de sessões
│   ├── stage-card.ts             Estágio atual
│   ├── summary-panel.ts          Desempenho e matriz de confusão
│   ├── chart-view.ts             Envolve o Chart.js dentro de um componente Angular
│   └── chart-configs.ts          Funções que montam os gráficos (sinal, bandas, hipnograma)
└── app.ts / app.html / app.css Tela principal que reúne tudo
```

### Como a atualização "ao vivo" funciona

O painel usa *polling*: a cada **1 segundo** o `MonitoringStore` pergunta à API as sessões e, se há uma sessão
selecionada, só as épocas **novas** (`/epochs?after=N`), o sinal mais recente e o resumo de acertos. O estado fica em *signals* do Angular, então só o que mudou é redesenhado. Se uma consulta ainda não terminou quando chega o próximo segundo, ela não é repetida (`exhaustMap`).

O endereço da API está em `core/neuroguard-api.ts` (`API_BASE_URL`).

## Tecnologias

Angular 22 · TypeScript · RxJS · Chart.js 4.6.2 · Vitest
