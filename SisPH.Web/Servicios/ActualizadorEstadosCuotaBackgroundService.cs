using SisPH.Negocio.Interfaces;

namespace SisPH.Web.Servicios;

/// <summary>
/// Ejecuta periódicamente dbo.sp_ActualizarEstadosCuota al iniciar la aplicación y cada 24 horas.
/// </summary>
public sealed class ActualizadorEstadosCuotaBackgroundService : BackgroundService
{
    private static readonly TimeSpan Intervalo = TimeSpan.FromHours(24);

    private readonly IServiceScopeFactory _scopeFactory;
    private readonly ILogger<ActualizadorEstadosCuotaBackgroundService> _logger;

    public ActualizadorEstadosCuotaBackgroundService(
        IServiceScopeFactory scopeFactory,
        ILogger<ActualizadorEstadosCuotaBackgroundService> logger)
    {
        _scopeFactory = scopeFactory;
        _logger = logger;
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        await EjecutarActualizacionSeguraAsync(stoppingToken);

        using var timer = new PeriodicTimer(Intervalo);
        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                if (!await timer.WaitForNextTickAsync(stoppingToken))
                    break;

                await EjecutarActualizacionSeguraAsync(stoppingToken);
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
            {
                break;
            }
        }
    }

    private async Task EjecutarActualizacionSeguraAsync(CancellationToken stoppingToken)
    {
        try
        {
            using var scope = _scopeFactory.CreateScope();
            var servicioCuotas = scope.ServiceProvider.GetRequiredService<IServicioCuotas>();
            await servicioCuotas.ActualizarEstadosAsync(stoppingToken);
            _logger.LogInformation("Actualización automática de estados de cuotas ejecutada correctamente.");
        }
        catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
        {
            // Cancelación ordenada durante el apagado del servidor
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error al ejecutar la actualización automática de estados de cuotas.");
        }
    }
}
