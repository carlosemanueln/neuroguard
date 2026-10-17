# 🧠 NeuroGuard

> Dashboard de segurança para a **Indústria 4.0** — monitoramento do estado cognitivo de operadores de maquinário pesado, com alerta de fadiga mental e microssono **antes** que acidentes aconteçam.

![status](https://img.shields.io/badge/status-em%20desenvolvimento-yellow)
![backend](https://img.shields.io/badge/backend-C%23%20%2F%20.NET%208-512BD4)
![frontend](https://img.shields.io/badge/frontend-Angular-DD0031)
![licença](https://img.shields.io/badge/licença-MIT-green)

---

## 📌 Visão Geral

O **NeuroGuard** é uma plataforma web que lê sinais de **Eletroencefalograma (EEG)** de operadores de maquinário pesado, processa esses sinais em tempo real e alerta supervisores quando detecta sinais de **exaustão mental** ou **microssono** — reduzindo o risco de acidentes industriais.

Nesta primeira fase acadêmica, os sensores físicos (SBC/ESP32) são **simulados** a partir de bases de dados reais e validadas de EEG (ex.: [PhysioNet — Sleep-EDF](https://physionet.org/content/sleep-edfx/) e datasets do Kaggle). O back-end em C# itera as leituras de tensão elétrica reproduzindo um fluxo contínuo de um equipamento real.

## 🏗️ Arquitetura

```
┌─────────────────┐      HTTP/REST      ┌──────────────────────────┐
│                 │  ◄───────────────►  │                          │
│  Angular (SPA)  │                     │   API REST — C# / .NET 8 │
│  Dashboard +    │                     │                          │
│  gráficos em    │                     │  • Leitura de CSV (EEG)  │
│  tempo real     │                     │  • FFT (MathNet.Numerics)│
│                 │                     │  • Bandas Theta / Beta   │
└─────────────────┘                     │  • Diagnóstico de fadiga │
                                         └──────────────────────────┘
                                                     ▲
                                                     │ lê
                                         ┌──────────────────────────┐
                                         │  Dados EEG (.csv)        │
                                         │  PhysioNet / Kaggle      │
                                         └──────────────────────────┘
```

- **Back-end:** API REST em **C# (.NET 8)**.
- **Front-end:** **Single Page Application em Angular**, consumindo a API via HTTP.
- **Execução:** 100% local nesta fase (sem Docker, sem hardware físico).

## 🔬 Processamento de Sinais

1. O back-end lê blocos de dados EEG no **domínio do tempo**.
2. Aplica a **Transformada Rápida de Fourier (FFT)** via biblioteca [`MathNet.Numerics`](https://numerics.mathdotnet.com/), convertendo para o **domínio da frequência**.
3. Extrai a magnitude de duas bandas cerebrais:
   | Banda | Faixa | Significado |
   |-------|-------|-------------|
   | **Theta (θ)** | 4 – 8 Hz | sonolência, perda de foco |
   | **Beta (β)**  | 12 – 30 Hz | estado de alerta, concentração |
4. Calcula a **razão θ/β**. Se ultrapassar um *threshold* pré-definido → status muda para **"Fadiga Detectada"**, e o Angular reflete visualmente em tempo real.

## 🧰 Stack Tecnológica

| Camada | Tecnologia |
|--------|------------|
| Back-end | C# · .NET 8 · ASP.NET Core Web API |
| Processamento | MathNet.Numerics (FFT) |
| Front-end | Angular · TypeScript |
| Dados | CSV de EEG (PhysioNet / Kaggle) |
| Controle de versão | Git / GitHub |

## 📂 Estrutura do Repositório

```
neuroguard/
├── backend/        # API REST em C# / .NET 8 (a ser implementada)
├── frontend/       # SPA em Angular (a ser implementada)
├── docs/           # Documentação técnica e acadêmica
│   └── ARQUITETURA.md
├── .gitignore
└── README.md
```

## 🚦 Status do Projeto

- [x] Definição de escopo e arquitetura
- [x] Repositório base e documentação inicial
- [ ] Back-end: leitura de CSV e simulação de fluxo EEG
- [ ] Back-end: FFT e extração das bandas Theta/Beta
- [ ] Back-end: regra de diagnóstico (razão θ/β)
- [ ] Front-end: dashboard Angular com gráficos em tempo real
- [ ] Integração front-end ↔ back-end

## 🎓 Contexto Acadêmico

Projeto desenvolvido para a disciplina de **Projeto em Engenharia da Computação**, com foco em **segurança para a Indústria 4.0**.

## 📄 Licença

Distribuído sob a licença MIT. Veja [`LICENSE`](LICENSE) para mais detalhes.
