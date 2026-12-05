using Dapper;
using DotNet.Testcontainers.Builders;
using FluxoCaixa.Comum;
using Microsoft.Extensions.Configuration;
using Npgsql;
using RabbitMQ.Client;
using Testcontainers.PostgreSql;
using Testcontainers.RabbitMq;

namespace FluxoCaixa.Testes.Integracao;

/// <summary>
/// Diz se há Docker nesta máquina. Os testes de integração sobem contêineres; sem Docker (como no PC do autor),
/// eles aparecem como pulados, e os testes unitários continuam rodando normalmente.
/// No GitHub Actions e no Codespace há Docker, então eles sempre rodam.
/// </summary>
public static class Docker
{
    public static bool Disponivel { get; } =
        !string.IsNullOrWhiteSpace(Environment.GetEnvironmentVariable("DOCKER_HOST"))
        || File.Exists("/var/run/docker.sock")
        || (OperatingSystem.IsWindows() && Directory.GetFiles(@"\\.\pipe\").Any(nome => nome.EndsWith("docker_engine", StringComparison.OrdinalIgnoreCase)));
}

/// <summary>Um [Fact] que é pulado, com o motivo explicado, quando não há Docker.</summary>
public sealed class FatoComDockerAttribute : FactAttribute
{
    public FatoComDockerAttribute()
    {
        if (!Docker.Disponivel) Skip = "Sem Docker nesta máquina: teste de integração roda no GitHub Actions e no Codespace.";
    }
}

/// <summary>
/// PostgreSQL e RabbitMQ reais, criados uma vez para todos os testes de integração e descartados no fim.
/// O banco é criado com o mesmo infra/db/init.sql do ambiente real. Cada teste usa um comerciante próprio,
/// então os testes não interferem uns nos outros mesmo compartilhando o banco.
/// </summary>
public sealed class AmbienteIntegracao : IAsyncLifetime
{
    private PostgreSqlContainer? _postgres;
    private RabbitMqContainer? _rabbitMq;

    public NpgsqlDataSource BancoLancamentos { get; private set; } = null!;
    public NpgsqlDataSource BancoConsolidado { get; private set; } = null!;
    public string UriRabbitMq { get; private set; } = "";

    public async Task InitializeAsync()
    {
        if (!Docker.Disponivel) return;

        // As mesmas imagens do docker-compose.yml.
        _postgres = new PostgreSqlBuilder("postgres:16-alpine")
            .WithUsername("fluxo")
            .WithPassword("fluxo")
            .WithResourceMapping(FilePath.Of(Path.Combine(AppContext.BaseDirectory, "init.sql")),
                FilePath.Of("/docker-entrypoint-initdb.d/init.sql"))
            .Build();
        _rabbitMq = new RabbitMqBuilder("rabbitmq:3.13-management-alpine").Build();
        await Task.WhenAll(_postgres.StartAsync(), _rabbitMq.StartAsync());

        BancoLancamentos = NpgsqlDataSource.Create(ConexaoDoBanco("lancamentos"));
        BancoConsolidado = NpgsqlDataSource.Create(ConexaoDoBanco("consolidado"));
        UriRabbitMq = _rabbitMq.GetConnectionString();
        await AguardarEsquemaAsync();
    }

    private string ConexaoDoBanco(string nome) =>
        new NpgsqlConnectionStringBuilder(_postgres!.GetConnectionString()) { Database = nome }.ConnectionString;

    /// <summary>
    /// O PostgreSQL roda o init.sql num servidor temporário e reinicia; espera o esquema estar acessível
    /// antes de liberar os testes.
    /// </summary>
    private async Task AguardarEsquemaAsync()
    {
        for (var tentativa = 1; ; tentativa++)
        {
            try
            {
                await using var conexao = await BancoConsolidado.OpenConnectionAsync();
                await conexao.ExecuteScalarAsync<int>("SELECT count(*) FROM evento_processado");
                return;
            }
            catch (NpgsqlException) when (tentativa < 30)
            {
                await Task.Delay(TimeSpan.FromSeconds(1));
            }
        }
    }

    /// <summary>Configuração mínima que os serviços reais (publicador e consumidor) leem.</summary>
    public IConfiguration Configuracao() => new ConfigurationBuilder()
        .AddInMemoryCollection(new Dictionary<string, string?> { ["RabbitMq:Uri"] = UriRabbitMq })
        .Build();

    /// <summary>Canal próprio do teste, com a topologia declarada (para publicar direto e contar mensagens).</summary>
    public CanalDeTeste AbrirCanal() => new(Topologia.Conectar(UriRabbitMq, "testes-integracao"));

    public async Task DisposeAsync()
    {
        if (_postgres is null || _rabbitMq is null) return;
        await BancoLancamentos.DisposeAsync();
        await BancoConsolidado.DisposeAsync();
        await Task.WhenAll(_postgres.DisposeAsync().AsTask(), _rabbitMq.DisposeAsync().AsTask());
    }
}

/// <summary>Conexão e canal do RabbitMQ usados diretamente por um teste; fecha os dois ao final.</summary>
public sealed class CanalDeTeste : IDisposable
{
    private readonly IConnection _conexao;

    public CanalDeTeste(IConnection conexao)
    {
        _conexao = conexao;
        Canal = conexao.CreateModel();
        Topologia.Declarar(Canal);
    }

    public IModel Canal { get; }

    public void Dispose()
    {
        Canal.Dispose();
        _conexao.Dispose();
    }
}

/// <summary>Todos os testes de integração usam o mesmo ambiente e rodam em sequência (uma fila só, sem disputa).</summary>
[CollectionDefinition(Nome)]
public sealed class ColecaoIntegracao : ICollectionFixture<AmbienteIntegracao>
{
    public const string Nome = "Integração";
}

/// <summary>Espera assíncrona com prazo: a consolidação é eventual, então os testes esperam o estado esperado chegar.</summary>
public static class Esperar
{
    public static async Task<T> AteQueAsync<T>(Func<Task<T>> obter, Func<T, bool> condicao, string descricao, int segundos = 30)
    {
        var prazo = DateTime.UtcNow.AddSeconds(segundos);
        while (true)
        {
            var valor = await obter();
            if (condicao(valor)) return valor;
            if (DateTime.UtcNow > prazo) throw new TimeoutException($"Não aconteceu em {segundos}s: {descricao}. Último valor: {valor}");
            await Task.Delay(TimeSpan.FromMilliseconds(250));
        }
    }
}
