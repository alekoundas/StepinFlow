using Core.Catalogs;
using Core.Enums;
using Core.Helpers;
using Core.Models.Business;
using Core.Models.Dtos;
using Core.Ports;
using System.Diagnostics;
using System.Globalization;
using System.Net.NetworkInformation;

namespace Business.Shell
{
    /// <summary>
    /// Custom is executed in the system's shell. Every other mode is done here, through the port
    /// that does it on each system, and exits 0 when it did what it says and 1 when not.
    /// </summary>
    internal sealed class ShellCommandExecutor : IShellCommandExecutor
    {
        // Ping's own, for a step that waits for ever.
        private const int PING_TIMEOUT_MILLISECONDS = 5000;

        private readonly IShellService _shellService;
        private readonly IProcessService _processService;

        public ShellCommandExecutor(IShellService shellService, IProcessService processService)
        {
            _shellService = shellService;
            _processService = processService;
        }

        public async Task<ShellCommandResultDto> ExecuteAsync(ShellCommandRequest request, CancellationToken ct = default)
        {
            // A command is waited for until its program closes, which an application never does on its own.
            if (request.Mode == ShellCommandModeEnum.LAUNCH_APP)
                return new ShellCommandResultDto { ErrorMessage = "A launch is started by its step, not executed as a command." };

            ShellCommandModeDto mode = ShellCommandModeCatalog.Get(request.Mode);
            ShellCommandResultDto result = new ShellCommandResultDto { ResolvedCommand = ShellCommandModeCatalog.Describe(request.Mode, request.Value) };

            // The validator's words for the same mistake, for a step tested from its form.
            if (string.IsNullOrWhiteSpace(request.Value) && request.Mode == ShellCommandModeEnum.CUSTOM)
                result.ErrorMessage = "There is no command to execute.";
            else if (string.IsNullOrWhiteSpace(request.Value) && mode.HasParameter)
                result.ErrorMessage = $"\"{mode.Label}\" needs a {mode.ParameterLabel.ToLowerInvariant()}.";

            if (result.ErrorMessage != null)
                return result;

            // Start timeout timer.
            using CancellationTokenSource timeoutSource = CancellationTokenSource.CreateLinkedTokenSource(ct);
            if (request.TimeoutMilliseconds > 0)
                timeoutSource.CancelAfter(request.TimeoutMilliseconds);

            Stopwatch stopwatch = Stopwatch.StartNew();

            try
            {
                ShellOutput output = await ExecuteModeAsync(request, timeoutSource.Token);

                result.ExitCode = output.ExitCode;
                result.StandardOutput = output.StandardOutput;
                result.StandardError = output.StandardError;
            }
            catch (OperationCanceledException) when (!ct.IsCancellationRequested)
            {
                result.ErrorMessage = $"The command did not finish within {request.TimeoutMilliseconds} ms.";
            }
            catch (Exception ex)
            {
                result.ErrorMessage = ex.Message;
            }

            stopwatch.Stop();
            result.DurationMilliseconds = stopwatch.ElapsedMilliseconds;

            if (result.ErrorMessage == null)
            {
                result.IsSuccess = IsSuccessExitCode(request.SuccessExitCodes, result.ExitCode);
                result.ResultValue = Extract(request, result);
            }

            return result;
        }


        // ================================================================
        // Private methods
        // ================================================================

        private async Task<ShellOutput> ExecuteModeAsync(ShellCommandRequest request, CancellationToken ct)
        {
            switch (request.Mode)
            {
                case ShellCommandModeEnum.KILL_PROCESS:
                    return KillProcess(request.Value.Trim());

                case ShellCommandModeEnum.IS_PROCESS_RUNNING:
                    return IsProcessRunning(request.Value.Trim());

                case ShellCommandModeEnum.CHECK_INTERNET:
                    return await CheckInternetAsync(request.Value.Trim(), request.TimeoutMilliseconds, ct);

                case ShellCommandModeEnum.CUSTOM:
                    return await _shellService.ExecuteAsync(request.Value, request.WorkingDirectory, ct);

                default:
                    throw new NotSupportedException($"{request.Mode} is not executed as a command.");
            }
        }

        // Fails when there is nothing of the name to end, as taskkill did.
        private ShellOutput KillProcess(string name)
        {
            if (!_processService.IsRunning(name))
                return new ShellOutput(1, string.Empty, $"No process named {name} is running.");

            string? notEnded = _processService.KillAll(name);
            if (notEnded != null)
                return new ShellOutput(1, string.Empty, notEnded);

            return new ShellOutput(0, string.Empty, string.Empty);
        }

        private ShellOutput IsProcessRunning(string name)
        {
            if (_processService.IsRunning(name))
                return new ShellOutput(0, string.Empty, string.Empty);

            return new ShellOutput(1, string.Empty, $"No process named {name} is running.");
        }

        // Only the host's own answer counts. ping.exe passes on a router saying the host is unreachable.
        private static async Task<ShellOutput> CheckInternetAsync(string host, int timeoutMilliseconds, CancellationToken ct)
        {
            int timeout = PING_TIMEOUT_MILLISECONDS;
            if (timeoutMilliseconds > 0)
                timeout = timeoutMilliseconds;

            try
            {
                using Ping ping = new Ping();
                PingReply reply = await ping.SendPingAsync(host, TimeSpan.FromMilliseconds(timeout), cancellationToken: ct);

                if (reply.Status == IPStatus.Success)
                    return new ShellOutput(0, string.Empty, string.Empty);

                return new ShellOutput(1, string.Empty, $"{host} did not answer: {reply.Status}.");
            }
            catch (PingException ex)
            {
                // A name that does not resolve, mostly.
                return new ShellOutput(1, string.Empty, $"{host} could not be reached: {ex.InnerException?.Message ?? ex.Message}");
            }
        }

        private static bool IsSuccessExitCode(string successExitCodes, int exitCode)
        {
            return successExitCodes
                .Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
                .Any(x => int.TryParse(x, out int code) && code == exitCode);
        }

        private static string Extract(ShellCommandRequest request, ShellCommandResultDto result)
        {
            string source = request.ResultSource switch
            {
                ShellResultSourceEnum.STDERR => result.StandardError,
                ShellResultSourceEnum.COMBINED => string.Join(Environment.NewLine, new[] { result.StandardOutput, result.StandardError }.Where(x => x.Length > 0)),
                ShellResultSourceEnum.EXIT_CODE => result.ExitCode.ToString(CultureInfo.InvariantCulture),
                _ => result.StandardOutput,
            };

            return RegexHelper.Extract(source, request.ResultExtractPattern);
        }
    }
}
