# Arquitetura Técnica — NeuroGuard

Este documento detalha a arquitetura e o fluxo de dados do NeuroGuard. É um documento vivo e será expandido conforme o projeto evolui.

## 1. Objetivo

Detectar sinais de fadiga mental e microssono em operadores de maquinário pesado a partir de sinais de EEG, alertando supervisores em tempo real para prevenir acidentes.

## 2. Componentes

### 2.1 Fonte de Dados (simulação de hardware)
Nesta fase não há sensores físicos. O back-end lê arquivos `.csv` contendo leituras reais de EEG, provenientes de bases validadas:

- **PhysioNet — Sleep-EDF Database** (convertido de `.edf` para `.csv`)
- **Mental State EEG Dataset** (Kaggle)

O back-end itera as linhas de tensão elétrica, reproduzindo um **fluxo contínuo** como o de um equipamento médico real.

### 2.2 Back-end (C# / .NET 8 — API REST)
Responsável por:

1. **Ingestão:** ler blocos de amostras EEG no domínio do tempo.
2. **Transformada:** aplicar a **FFT** (Fast Fourier Transform) via `MathNet.Numerics`, convertendo o sinal para o domínio da frequência.
3. **Extração de bandas:**
   - **Theta (θ):** 4–8 Hz — associada a sonolência e perda de foco.
   - **Beta (β):** 12–30 Hz — associada a alerta e concentração.
4. **Diagnóstico:** calcular a razão `θ/β`. Se ultrapassar o *threshold* configurado, define o status do operador como **"Fadiga Detectada"**.
5. **Exposição:** disponibilizar os resultados via endpoints REST para o front-end.

### 2.3 Front-end (Angular — SPA)
- Consome a API via HTTP.
- Exibe gráficos em tempo real do sinal e das bandas.
- Destaca visualmente a mudança de status (ex.: alerta vermelho em "Fadiga Detectada").

## 3. Fluxo de Dados (end-to-end)

```
CSV (EEG)  ──►  Back-end lê bloco no domínio do tempo
                      │
                      ▼
             FFT (MathNet.Numerics) ──► domínio da frequência
                      │
                      ▼
          Magnitude das bandas Theta (4–8 Hz) e Beta (12–30 Hz)
                      │
                      ▼
                razão θ/β  >  threshold ?
               ┌──────────────┴──────────────┐
             não                            sim
          "Normal"                   "Fadiga Detectada"
               │                              │
               └──────────────┬───────────────┘
                              ▼
                 API REST expõe status + dados
                              │
                              ▼
            Angular atualiza gráficos em tempo real
```

## 4. Fundamentação da Regra θ/β

A razão **Theta/Beta** é um indicador reconhecido na literatura de neurofisiologia para estados de atenção e sonolência: o aumento da potência de Theta em relação a Beta correlaciona-se com queda de alerta. Essa razão é a base da regra de diagnóstico do NeuroGuard. O valor exato do *threshold* será calibrado empiricamente durante os testes com os datasets.

## 5. Decisões de Projeto (fase atual)

| Decisão | Justificativa |
|---------|---------------|
| Sem Docker | Simplicidade na fase inicial; execução local. |
| Sem hardware físico | Uso de datasets validados reduz custo e risco; foco no software e no algoritmo. |
| .NET 8 (LTS) | Suporte de longo prazo e maturidade do ecossistema para a entrega acadêmica. |
| MathNet.Numerics | Biblioteca consolidada para FFT e álgebra numérica em .NET. |

## 6. Próximos Passos

1. Estruturar a solução do back-end (ASP.NET Core Web API).
2. Implementar o leitor de CSV e o simulador de fluxo contínuo.
3. Implementar o módulo de FFT e extração de bandas.
4. Implementar a regra de diagnóstico θ/β.
5. Criar o projeto Angular e os componentes de visualização.
6. Integrar front-end e back-end.
