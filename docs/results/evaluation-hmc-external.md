# Avaliação — hmc-external

- Conjunto: hmc-external (3 gravações: SN001, SN002, SN003).
- Canal de EEG: EEG F4-M1.
- Modelo: LDA treinado em 'sleep-edf-dev' (4 gravações: SC4001, SC4011, SC4021, SC4031), probabilidades a priori uniformes. Treinado com 3921 épocas.
- Conjunto de teste: o modelo nunca viu estas gravações. Avaliação única, sem ajustes posteriores.
- Gerado em 2026-11-24 01:34 UTC.

## Resultado geral

| Épocas | Acurácia | Kappa de Cohen | F1 macro | Referência: sempre o estágio mais comum |
|---:|---:|---:|---:|---:|
| 2664 | 44.6% | 0.304 | 0.394 | 34.0% (kappa 0) |

## Por gravação

| Gravação | Épocas | Acurácia | Kappa | F1 macro |
|---|---:|---:|---:|---:|
| SN001 | 854 | 51.4% | 0.323 | 0.350 |
| SN002 | 856 | 40.5% | 0.240 | 0.365 |
| SN003 | 954 | 42.1% | 0.258 | 0.353 |

## Por estágio

| Estágio | Épocas reais | Precisão | Revocação | F1 |
|---|---:|---:|---:|---:|
| W | 636 | 63.5% | 48.9% | 0.552 |
| N1 | 257 | 19.9% | 81.3% | 0.320 |
| N2 | 907 | 68.2% | 59.0% | 0.632 |
| N3 | 397 | 86.1% | 17.1% | 0.286 |
| R | 467 | 24.8% | 13.9% | 0.178 |

## Matriz de confusão

Linhas: estágio segundo o especialista. Colunas: estágio previsto pelo sistema.

| | W | N1 | N2 | N3 | R |
|---|---:|---:|---:|---:|---:|
| **W** | 311 | 325 | 0 | 0 | 0 |
| **N1** | 25 | 209 | 15 | 0 | 8 |
| **N2** | 30 | 166 | 535 | 10 | 166 |
| **N3** | 81 | 4 | 221 | 68 | 23 |
| **R** | 43 | 344 | 14 | 1 | 65 |
