# backend/

API REST em **C# / .NET 8** (ASP.NET Core Web API).

Responsabilidades (a implementar):
- Leitura de arquivos CSV de EEG e simulação de fluxo contínuo.
- FFT via MathNet.Numerics e extração das bandas Theta (4–8 Hz) e Beta (12–30 Hz).
- Cálculo da razão θ/β e regra de diagnóstico de fadiga.
- Exposição dos resultados via endpoints REST.
