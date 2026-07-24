using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using Nocturne.Core.Contracts.Audit;
using Nocturne.Core.Contracts.Multitenancy;
using Nocturne.Core.Contracts.V4.Repositories.Inventory;
using Nocturne.Infrastructure.Data.Entities;
using Nocturne.Infrastructure.Data.Extensions;
using Nocturne.Infrastructure.Data.Interceptors;
using Nocturne.Infrastructure.Data.Repositories.V4.Inventory;
using Testcontainers.PostgreSql;
using Xunit;

namespace Nocturne.Infrastructure.Data.Tests.Inventory;

/// <summary>
/// Postgres-backed fixture for the inventory repository. Spins up a real PostgreSQL container (same
/// role bootstrap + migrations + RLS reconcile as the other data-layer integration fixtures) and
/// stands up the production data-layer DI so the repository runs against real Postgres — the only
/// place the atomic <c>ExecuteUpdateAsync</c> quantity guard, the non-negative CHECK constraint, and
/// RLS tenant isolation actually behave as in production.
/// </summary>
public class InventoryIntegrationFixture : IAsyncLifetime
{
    private const string DbName = "nocturne_inventory_it";
    private const string BootstrapUser = "postgres";
    private const string BootstrapPassword = "bootstrap-test-password";
    private const string MigratorPassword = "inventory-it-migrator-password";
    private const string AppPassword = "inventory-it-app-password";
    private const string WebPassword = "inventory-it-web-password";

    private PostgreSqlContainer? _container;
    private ServiceProvider? _provider;
    private readonly SettableTenantAccessor _accessor = new();

    public string MigratorConnectionString { get; private set; } = string.Empty;

    public async Task InitializeAsync()
    {
        var initScriptPath = ResolveInitScriptPath();

        _container = new PostgreSqlBuilder()
            .WithImage("postgres:17.6")
            .WithDatabase(DbName)
            .WithUsername(BootstrapUser)
            .WithPassword(BootstrapPassword)
            .WithEnvironment("NOCTURNE_MIGRATOR_PASSWORD", MigratorPassword)
            .WithEnvironment("NOCTURNE_APP_PASSWORD", AppPassword)
            .WithEnvironment("NOCTURNE_WEB_PASSWORD", WebPassword)
            .WithBindMount(initScriptPath, "/docker-entrypoint-initdb.d/00-init.sh")
            .Build();

        await _container.StartAsync();

        var host = _container.Hostname;
        var port = _container.GetMappedPublicPort(5432);

        MigratorConnectionString =
            $"Host={host};Port={port};Database={DbName};Username=nocturne_migrator;Password={MigratorPassword}";
        var appConnectionString =
            $"Host={host};Port={port};Database={DbName};Username=nocturne_app;Password={AppPassword}";

        await DatabaseInitializationExtensions.RunMigrationsAsync(
            MigratorConnectionString,
            NullLogger.Instance,
            new TenantConnectionInterceptor());

        await DatabaseInitializationExtensions.ReconcileShareRlsPoliciesAsync(
            MigratorConnectionString,
            NullLogger.Instance);

        var config = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["PostgreSql:ConnectionString"] = appConnectionString,
            })
            .Build();

        var services = new ServiceCollection();
        services.AddLogging();
        services.AddHttpContextAccessor();
        services.AddSingleton<ITenantAccessor>(_accessor);
        services.AddSingleton<IAuditContext, InventorySystemAuditContext>();
        services.AddPostgreSqlInfrastructure(config);
        services.AddScoped<IInventoryRepository, InventoryRepository>();
        _provider = services.BuildServiceProvider();
    }

    public async Task DisposeAsync()
    {
        if (_provider is not null)
            await _provider.DisposeAsync();
        if (_container is not null)
        {
            await _container.StopAsync();
            await _container.DisposeAsync();
        }
    }

    /// <summary>Seeds a fresh tenant, pins it as current, and returns a DI scope resolving repositories under it.</summary>
    public async Task<IServiceScope> BeginTenantScopeAsync(Guid tenantId)
    {
        await SeedTenantAsync(tenantId);
        PinTenant(tenantId);
        return _provider!.CreateScope();
    }

    /// <summary>Pin the current tenant (so a later scope's repository targets it) without seeding.</summary>
    public void PinTenant(Guid tenantId) =>
        _accessor.SetTenant(new TenantContext(tenantId, $"t-{tenantId:N}", "Inventory IT", IsActive: true));

    /// <summary>Create a fresh scope under the currently-pinned tenant.</summary>
    public IServiceScope CreateScope() => _provider!.CreateScope();

    public static IInventoryRepository RepoFrom(IServiceScope scope) =>
        scope.ServiceProvider.GetRequiredService<IInventoryRepository>();

    private async Task SeedTenantAsync(Guid tenantId)
    {
        var options = new Microsoft.EntityFrameworkCore.DbContextOptionsBuilder<NocturneDbContext>()
            .UseNpgsql(MigratorConnectionString)
            .Options;
        await using var ctx = new NocturneDbContext(options);
        ctx.Tenants.Add(new TenantEntity { Id = tenantId, Slug = $"t-{tenantId:N}", DisplayName = "Inventory IT" });
        await ctx.SaveChangesAsync();
    }

    private static string ResolveInitScriptPath()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null && !File.Exists(Path.Join(dir.FullName, "docs/postgres/container-init/00-init.sh")))
            dir = dir.Parent;

        if (dir is null)
            throw new InvalidOperationException(
                "Could not locate docs/postgres/container-init/00-init.sh by walking up from " + AppContext.BaseDirectory);

        return Path.Join(dir.FullName, "docs/postgres/container-init/00-init.sh");
    }
}

/// <summary>Settable tenant accessor for the inventory integration tests.</summary>
internal sealed class SettableTenantAccessor : ITenantAccessor
{
    public Guid TenantId => Context?.TenantId ?? Guid.Empty;
    public bool IsResolved => Context is not null;
    public TenantContext? Context { get; private set; }
    public void SetTenant(TenantContext context) => Context = context;
}

/// <summary>System-attributed audit context (no human actor) for the inventory integration tests.</summary>
internal sealed class InventorySystemAuditContext : IAuditContext
{
    public Guid? SubjectId => null;
    public string? SubjectName => null;
    public string? AuthType => null;
    public string? IpAddress => null;
    public Guid? TokenId => null;
    public string? CorrelationId => null;
    public string? Endpoint => null;
    public bool IsSystem => true;
}

[CollectionDefinition("Inventory integration")]
public class InventoryIntegrationCollection : ICollectionFixture<InventoryIntegrationFixture>
{
}
