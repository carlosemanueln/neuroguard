using Microsoft.EntityFrameworkCore;
using NeuroGuard.Api.Data;
using NeuroGuard.Api.Services;
using NeuroGuard.Core.Classification;
using NeuroGuard.Core.Data;
using NeuroGuard.Core.Signal;

var builder = WebApplication.CreateBuilder(args);

// ---------------------------------------------------------------------------
// Serviços (injeção de dependência)
// ---------------------------------------------------------------------------

// As configurações são lidas "sob demanda", dentro das funções abaixo, e não aqui no início.
// Assim, os testes conseguem substituí-las (outra pasta de dados, outro banco).

// Caminhos relativos do appsettings.json são resolvidos a partir da pasta do projeto da API.
static string ResolvePath(IServiceProvider provider, string key)
{
    string value = provider.GetRequiredService<IConfiguration>()[key]
        ?? throw new InvalidOperationException($"Configuração ausente: '{key}' (veja appsettings.json).");
    return Path.GetFullPath(value, provider.GetRequiredService<IHostEnvironment>().ContentRootPath);
}

builder.Services.AddControllers();
builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen();

// Banco de dados PostgreSQL. A senha NÃO fica no repositório: ela é lida dos "user-secrets"
// (veja backend/README.md).
builder.Services.AddDbContext<NeuroGuardDbContext>((provider, options) =>
    options.UseNpgsql(provider.GetRequiredService<IConfiguration>().GetConnectionString("Default")
        ?? throw new InvalidOperationException("Configuração ausente: ConnectionStrings:Default.")));

// Componentes de processamento. São "singletons": uma única instância, reaproveitada por todos.
builder.Services.AddSingleton(provider => new ProcessedDataCatalog(ResolvePath(provider, "Data:ProcessedDirectory")));
builder.Services.AddSingleton<SpectralAnalyzer>();
builder.Services.AddSingleton(provider => LdaModel.Load(ResolvePath(provider, "Model:Path")));

// O simulador de fluxo é singleton e também participa do ciclo de vida da aplicação
// (para encerrar as sessões ao desligar). A ordem abaixo é a ordem de inicialização.
builder.Services.AddSingleton<SessionRunner>();
builder.Services.AddHostedService<StartupInitializer>();
builder.Services.AddHostedService(provider => provider.GetRequiredService<SessionRunner>());

// O painel Angular roda em outra porta, e o navegador só permite as chamadas se a API autorizar.
string[] allowedOrigins = builder.Configuration.GetSection("Cors:AllowedOrigins").Get<string[]>() ?? [];
builder.Services.AddCors(options => options.AddPolicy("Frontend", policy =>
    policy.WithOrigins(allowedOrigins).AllowAnyHeader().AllowAnyMethod()));

// ---------------------------------------------------------------------------
// Pipeline de requisições
// ---------------------------------------------------------------------------

var app = builder.Build();

if (app.Environment.IsDevelopment())
{
    app.UseSwagger();
    app.UseSwaggerUI();
}

app.UseCors("Frontend");
app.MapControllers();

app.Run();

// Torna a classe Program visível para os testes de integração.
public partial class Program;
