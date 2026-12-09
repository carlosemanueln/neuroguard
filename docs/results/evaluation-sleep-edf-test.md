# Avaliação — sleep-edf-test

- Conjunto: sleep-edf-test (4 gravações: SC4041, SC4051, SC4061, SC4071).
- Canal de EEG: EEG Fpz-Cz.
- Modelo: LDA treinado em 'sleep-edf-dev' (4 gravações: SC4001, SC4011, SC4021, SC4031), probabilidades a priori uniformes. Treinado com 3921 épocas.
- Conjunto de teste: o modelo nunca viu estas gravações. Avaliação única, sem ajustes posteriores.
- Gerado em 2026-11-24 01:34 UTC.

## Resultado geral

| Épocas | Acurácia | Kappa de Cohen | F1 macro | Referência: sempre o estágio mais comum |
|---:|---:|---:|---:|---:|
| 3726 | 67.4% | 0.565 | 0.637 | 44.2% (kappa 0) |

## Por gravação

| Gravação | Épocas | Acurácia | Kappa | F1 macro |
|---|---:|---:|---:|---:|
| SC4041 | 1235 | 59.9% | 0.445 | 0.514 |
| SC4051 | 672 | 66.8% | 0.570 | 0.583 |
| SC4061 | 843 | 67.6% | 0.566 | 0.635 |
| SC4071 | 976 | 76.9% | 0.691 | 0.714 |

## Por estágio

| Estágio | Épocas reais | Precisão | Revocação | F1 |
|---|---:|---:|---:|---:|
| W | 674 | 84.6% | 47.3% | 0.607 |
| N1 | 355 | 26.8% | 69.9% | 0.387 |
| N2 | 1647 | 88.1% | 76.5% | 0.819 |
| N3 | 486 | 92.0% | 68.9% | 0.788 |
| R | 564 | 55.5% | 61.7% | 0.584 |

## Matriz de confusão

Linhas: estágio segundo o especialista. Colunas: estágio previsto pelo sistema.

| | W | N1 | N2 | N3 | R |
|---|---:|---:|---:|---:|---:|
| **W** | 319 | 287 | 3 | 6 | 59 |
| **N1** | 25 | 248 | 20 | 0 | 62 |
| **N2** | 10 | 199 | 1260 | 23 | 155 |
| **N3** | 10 | 1 | 137 | 335 | 3 |
| **R** | 13 | 192 | 11 | 0 | 348 |
