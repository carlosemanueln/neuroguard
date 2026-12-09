# Avaliação — sleep-edf-dev

- Conjunto: sleep-edf-dev (4 gravações: SC4001, SC4011, SC4021, SC4031).
- Canal de EEG: EEG Fpz-Cz.
- Modelo: LDA treinado em 'sleep-edf-dev' (4 gravações: SC4001, SC4011, SC4021, SC4031), probabilidades a priori uniformes. Treinado com 3921 épocas.
- Conjunto de desenvolvimento: os resultados são otimistas, pois o modelo foi treinado nestas mesmas gravações.
- Gerado em 2026-11-24 01:34 UTC.

## Resultado geral

| Épocas | Acurácia | Kappa de Cohen | F1 macro | Referência: sempre o estágio mais comum |
|---:|---:|---:|---:|---:|
| 3921 | 68.2% | 0.576 | 0.634 | 47.0% (kappa 0) |

## Por gravação

| Gravação | Épocas | Acurácia | Kappa | F1 macro |
|---|---:|---:|---:|---:|
| SC4001 | 841 | 75.9% | 0.689 | 0.667 |
| SC4011 | 1103 | 66.1% | 0.547 | 0.627 |
| SC4021 | 1025 | 66.2% | 0.554 | 0.645 |
| SC4031 | 952 | 65.9% | 0.520 | 0.565 |

## Por estágio

| Estágio | Épocas reais | Precisão | Revocação | F1 |
|---|---:|---:|---:|---:|
| W | 613 | 62.4% | 53.7% | 0.577 |
| N1 | 322 | 33.0% | 60.6% | 0.427 |
| N2 | 1842 | 95.3% | 68.7% | 0.799 |
| N3 | 477 | 65.1% | 87.8% | 0.748 |
| R | 667 | 55.8% | 69.6% | 0.619 |

## Matriz de confusão

Linhas: estágio segundo o especialista. Colunas: estágio previsto pelo sistema.

| | W | N1 | N2 | N3 | R |
|---|---:|---:|---:|---:|---:|
| **W** | 329 | 166 | 1 | 48 | 69 |
| **N1** | 32 | 195 | 12 | 1 | 82 |
| **N2** | 115 | 73 | 1266 | 175 | 213 |
| **N3** | 12 | 0 | 43 | 419 | 3 |
| **R** | 39 | 157 | 6 | 1 | 464 |
