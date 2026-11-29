using System.Diagnostics;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Vehicles.Core.Storage;

namespace Vehicles.Storage.Ef;

public static class EfStorageRegistration
{
    // Runtime factory: the long-lived window gets a new configured WorldContext per operation.
    // In a Debug run the SQL that EF executes is written to the Visual Studio Output window.
    public static IServiceCollection AddEfWorldStorage(this IServiceCollection services, string connectionString)
    {
        services.AddDbContextFactory<WorldContext>(options => options
            .UseSqlServer(connectionString)
            .LogTo(message => Debug.WriteLine(message), LogLevel.Information));
        services.AddSingleton<IWorldStorage, EfWorldStorage>();
        return services;
    }
}
