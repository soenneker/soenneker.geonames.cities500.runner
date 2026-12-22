using System;
using System.Diagnostics;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Soenneker.Managers.Runners.Abstract;
using Soenneker.Utils.File.Download.Abstract;
using Soenneker.GeoNames.Cities500.Runner.Utils.Abstract;

namespace Soenneker.GeoNames.Cities500.Runner;

/// <summary>
/// Represents the console hosted service.
/// </summary>
public sealed class ConsoleHostedService : IHostedService
{
    private readonly ILogger<ConsoleHostedService> _logger;
    private readonly IHostApplicationLifetime _appLifetime;
    private readonly IRunnersManager _runnersManager;
    private readonly IFileDownloadUtil _fileDownloadUtil;
    private readonly IFileOperationsUtil _fileOperationsUtil;
    private int? _exitCode;

    public ConsoleHostedService(ILogger<ConsoleHostedService> logger, IHostApplicationLifetime appLifetime, IRunnersManager runnersManager,
        IFileDownloadUtil fileDownloadUtil, IFileOperationsUtil fileOperationsUtil)
    {
        _logger = logger;
        _appLifetime = appLifetime;
        _runnersManager = runnersManager;
        _fileDownloadUtil = fileDownloadUtil;
        _fileOperationsUtil = fileOperationsUtil;
    }

    /// <summary>
    /// Starts the console hosted service and begins its background work.
    /// </summary>
    /// <param name="cancellationToken">Token used to cancel the operation.</param>
    /// <returns>A task that completes after the console hosted service has started.</returns>
    public Task StartAsync(CancellationToken cancellationToken = default)
    {
        _appLifetime.ApplicationStarted.Register(static state =>
        {
            var (service, token) = ((ConsoleHostedService, CancellationToken))state!;
            _ = service.RunAsync(token);
        }, (this, cancellationToken));

        return Task.CompletedTask;
    }

    private async Task RunAsync(CancellationToken cancellationToken)
    {
        // Yield off the host's startup callback without wrapping the asynchronous work in Task.Run.
        await Task.CompletedTask.ConfigureAwait(ConfigureAwaitOptions.ForceYielding);
        if (cancellationToken.IsCancellationRequested)
            return;

        _logger.LogInformation("Running console hosted service ...");

        try
        {
            string zipFilePath = (await _fileDownloadUtil.Download(Constants.DownloadUri, fileExtension: ".zip", cancellationToken: cancellationToken))!;
            string filePath = await _fileOperationsUtil.ExtractDataFile(zipFilePath, cancellationToken);

            await _runnersManager.PushIfChangesNeeded(filePath, Constants.FileName, Constants.Library,
                $"https://github.com/soenneker/{Constants.Library}", false, cancellationToken);

            _logger.LogInformation("Complete!");
            _exitCode = 0;
        }
        catch (Exception e)
        {
            if (Debugger.IsAttached)
                Debugger.Break();

            _logger.LogError(e, "Unhandled exception");

            await Task.Delay(2000, cancellationToken);
            _exitCode = 1;
        }
        finally
        {
            _appLifetime.StopApplication();
        }
    }

    /// <summary>
    /// Stops the console hosted service and waits for its background work to finish.
    /// </summary>
    /// <param name="cancellationToken">Token used to cancel the operation.</param>
    /// <returns>A task that completes after the console hosted service has stopped.</returns>
    public Task StopAsync(CancellationToken cancellationToken)
    {
        if (_logger.IsEnabled(LogLevel.Debug))
            _logger.LogDebug("Exiting with return code: {exitCode}", _exitCode);
        Environment.ExitCode = _exitCode.GetValueOrDefault(-1);
        return Task.CompletedTask;
    }
}
