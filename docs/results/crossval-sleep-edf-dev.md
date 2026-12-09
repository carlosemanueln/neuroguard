# Validação cruzada — sleep-edf-dev

Cada gravação é testada com um modelo treinado nas demais (deixe uma de fora).
Usada apenas para escolher configurações; os conjuntos de teste não participam.

## Probabilidades a priori uniformes

### Resultado geral

| Épocas | Acurácia | Kappa de Cohen | F1 macro | Referência: sempre o estágio mais comum |
|---:|---:|---:|---:|---:|
| 3921 | 64.9% | 0.533 | 0.596 | 47.0% (kappa 0) |

### Por gravação

| Gravação | Épocas | Acurácia | Kappa | F1 macro |
|---|---:|---:|---:|---:|
| SC4001 | 841 | 73.7% | 0.661 | 0.631 |
| SC4011 | 1103 | 61.1% | 0.486 | 0.573 |
| SC4021 | 1025 | 65.1% | 0.540 | 0.635 |
| SC4031 | 952 | 61.1% | 0.461 | 0.509 |

### Por estágio

| Estágio | Épocas reais | Precisão | Revocação | F1 |
|---|---:|---:|---:|---:|
| W | 613 | 57.7% | 46.8% | 0.517 |
| N1 | 322 | 29.6% | 56.2% | 0.388 |
| N2 | 1842 | 94.4% | 67.1% | 0.784 |
| N3 | 477 | 62.4% | 85.5% | 0.721 |
| R | 667 | 50.8% | 64.6% | 0.569 |

### Matriz de confusão

Linhas: estágio segundo o especialista. Colunas: estágio previsto pelo sistema.

| | W | N1 | N2 | N3 | R |
|---|---:|---:|---:|---:|---:|
| **W** | 287 | 166 | 1 | 67 | 92 |
| **N1** | 39 | 181 | 13 | 1 | 88 |
| **N2** | 122 | 76 | 1236 | 176 | 232 |
| **N3** | 12 | 1 | 51 | 408 | 5 |
| **R** | 37 | 188 | 9 | 2 | 431 |

## Probabilidades a priori empíricas (frequência dos estágios)

### Resultado geral

| Épocas | Acurácia | Kappa de Cohen | F1 macro | Referência: sempre o estágio mais comum |
|---:|---:|---:|---:|---:|
| 3921 | 67.2% | 0.544 | 0.575 | 47.0% (kappa 0) |

### Por gravação

| Gravação | Épocas | Acurácia | Kappa | F1 macro |
|---|---:|---:|---:|---:|
| SC4001 | 841 | 70.5% | 0.616 | 0.585 |
| SC4011 | 1103 | 62.9% | 0.481 | 0.482 |
| SC4021 | 1025 | 71.5% | 0.599 | 0.654 |
| SC4031 | 952 | 64.7% | 0.486 | 0.506 |

### Por estágio

| Estágio | Épocas reais | Precisão | Revocação | F1 |
|---|---:|---:|---:|---:|
| W | 613 | 60.2% | 52.0% | 0.558 |
| N1 | 322 | 22.9% | 22.7% | 0.228 |
| N2 | 1842 | 87.2% | 78.4% | 0.826 |
| N3 | 477 | 65.4% | 66.7% | 0.660 |
| R | 667 | 51.8% | 72.1% | 0.603 |

### Matriz de confusão

Linhas: estágio segundo o especialista. Colunas: estágio previsto pelo sistema.

| | W | N1 | N2 | N3 | R |
|---|---:|---:|---:|---:|---:|
| **W** | 319 | 97 | 12 | 65 | 120 |
| **N1** | 59 | 73 | 29 | 1 | 160 |
| **N2** | 103 | 29 | 1445 | 100 | 165 |
| **N3** | 12 | 0 | 144 | 318 | 3 |
| **R** | 37 | 120 | 27 | 2 | 481 |

