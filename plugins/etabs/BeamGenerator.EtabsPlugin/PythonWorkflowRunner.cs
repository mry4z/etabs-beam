using System.Diagnostics;

namespace BeamGenerator.EtabsPlugin;

internal sealed record WorkflowRunResult(int ExitCode, bool Cancelled);

internal sealed class PythonWorkflowRunner : IDisposable
{
    private readonly object _sync = new();
    private Process? _process;

    public bool IsRunning
    {
        get
        {
            lock (_sync)
            {
                return _process is { HasExited: false };
            }
        }
    }

    public async Task<WorkflowRunResult> RunAsync(
        WorkflowRunRequest request,
        Action<string> output,
        CancellationToken cancellationToken
    )
    {
        var startInfo = BuildStartInfo(request);
        var process = new Process { StartInfo = startInfo, EnableRaisingEvents = true };
        process.OutputDataReceived += (_, eventArgs) =>
        {
            if (eventArgs.Data is not null)
            {
                output(eventArgs.Data);
            }
        };
        process.ErrorDataReceived += (_, eventArgs) =>
        {
            if (eventArgs.Data is not null)
            {
                output($"[stderr] {eventArgs.Data}");
            }
        };

        lock (_sync)
        {
            if (_process is not null)
            {
                throw new InvalidOperationException("已有 Python 工作流正在运行。");
            }

            _process = process;
        }

        var cancelled = false;
        try
        {
            output($"启动：{FormatCommand(startInfo)}");
            if (!process.Start())
            {
                throw new InvalidOperationException("Python 进程未能启动。");
            }

            process.BeginOutputReadLine();
            process.BeginErrorReadLine();
            using var registration = cancellationToken.Register(() =>
            {
                cancelled = true;
                TryKill(process);
            });
            await process.WaitForExitAsync(CancellationToken.None);
            return new WorkflowRunResult(cancelled ? 130 : process.ExitCode, cancelled);
        }
        finally
        {
            lock (_sync)
            {
                _process = null;
            }

            process.Dispose();
        }
    }

    public void Cancel()
    {
        Process? process;
        lock (_sync)
        {
            process = _process;
        }

        if (process is not null)
        {
            TryKill(process);
        }
    }

    public void Dispose()
    {
        Cancel();
    }

    internal static ProcessStartInfo BuildStartInfo(WorkflowRunRequest request)
    {
        var startInfo = new ProcessStartInfo
        {
            FileName = request.RunnerExecutable,
            WorkingDirectory = request.WorkingDirectory,
            UseShellExecute = false,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            CreateNoWindow = true,
        };
        startInfo.ArgumentList.Add("--pid");
        startInfo.ArgumentList.Add(request.EtabsProcessId.ToString());
        startInfo.ArgumentList.Add("--expected-model");
        startInfo.ArgumentList.Add(request.ExpectedModelPath);
        startInfo.ArgumentList.Add("--etabs-api");
        startInfo.ArgumentList.Add(request.EtabsApiPath);
        startInfo.ArgumentList.Add("--config");
        startInfo.ArgumentList.Add(request.ConfigPath);
        startInfo.ArgumentList.Add(request.TowerCreateGroups ? "--tower-create-groups" : "--read-only");
        if (request.TowerCheck) startInfo.ArgumentList.Add("--tower-check");
        if (request.TowerPreflightOnly) startInfo.ArgumentList.Add("--tower-preflight-only");
        if (request.TowerContinueOnReview) startInfo.ArgumentList.Add("--tower-continue-on-review");
        if (request.TowerCreateGroups)
        {
            startInfo.ArgumentList.Add("--allow-tower-group-mutation");
        }
        if (!string.IsNullOrWhiteSpace(request.TowerPlanPath))
        {
            startInfo.ArgumentList.Add("--tower-plan");
            startInfo.ArgumentList.Add(request.TowerPlanPath);
        }
        startInfo.ArgumentList.Add("--selection");
        startInfo.ArgumentList.Add(request.SelectionMode);
        if (!request.TowerCheck)
        {
            startInfo.ArgumentList.Add("--detailing-policy");
            startInfo.ArgumentList.Add(request.DetailingPolicy);
        }
        startInfo.ArgumentList.Add("--output-dir");
        startInfo.ArgumentList.Add(request.OutputDirectory);
        if (request.ExportExcel)
        {
            startInfo.ArgumentList.Add("--export-excel");
        }

        if (request.ExportRebarWorkbook)
        {
            ValidateRebarFactor(request.TopRebarFactor, "上部纵筋（顶筋）");
            ValidateRebarFactor(request.BottomRebarFactor, "底筋");
            ValidateRebarFactor(request.StirrupFactor, "箍筋");
            startInfo.ArgumentList.Add("--export-rebar-workbook");
            AddFactorArgument(startInfo, "--top-rebar-factor", request.TopRebarFactor);
            AddFactorArgument(startInfo, "--bottom-rebar-factor", request.BottomRebarFactor);
            AddFactorArgument(startInfo, "--stirrup-factor", request.StirrupFactor);
        }

        if (request.ExportBeamResultDxf)
        {
            startInfo.ArgumentList.Add("--export-beam-result-dxf");
            startInfo.ArgumentList.Add("--dxf-text-height");
            startInfo.ArgumentList.Add(request.DxfTextHeight.ToString());
        }

        return startInfo;
    }

    private static void AddFactorArgument(ProcessStartInfo startInfo, string flag, decimal value)
    {
        startInfo.ArgumentList.Add(flag);
        startInfo.ArgumentList.Add(RebarDemandFactors.ToInvariantString(value));
    }

    private static void ValidateRebarFactor(decimal value, string label)
    {
        if (value < 1m)
        {
            throw new InvalidOperationException(
                $"{label}放大系数无效。请输入大于或等于 1 的有限数字。");
        }
    }

    private static string FormatCommand(ProcessStartInfo startInfo)
    {
        static string Quote(string value)
        {
            return value.Any(char.IsWhiteSpace) ? $"\"{value.Replace("\"", "\\\"")}\"" : value;
        }

        return string.Join(" ", new[] { Quote(startInfo.FileName) }.Concat(startInfo.ArgumentList.Select(Quote)));
    }

    private static void TryKill(Process process)
    {
        try
        {
            if (!process.HasExited)
            {
                process.Kill(entireProcessTree: true);
            }
        }
        catch (InvalidOperationException)
        {
            // The process exited between the state check and Kill.
        }
    }
}
