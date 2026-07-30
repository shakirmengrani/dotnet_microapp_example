using System;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using brokerage.resilientengine.Engine;
using brokerage.resilientengine.Models;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;

namespace brokerage.resilientengine.BackgroundServices;

public class WorkflowRecoveryService : IHostedService
{
    private readonly IServiceScopeFactory _scopeFactory;

    public WorkflowRecoveryService(IServiceScopeFactory scopeFactory)
    {
        _scopeFactory = scopeFactory;
    }

    public async Task StartAsync(CancellationToken cancellationToken)
    {
        // 1. Create a scoped container to query EF Core safely on host boot
        using (var scope = _scopeFactory.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<DbContext>();

            // 🌟 FIX 1: Query stranded 'Executing' workflows (unfinished active tasks)
            var strandedWorkflows = await db.Set<TransactionContext>()
                .Where(w => w.State == DelegateState.Executing)
                .ToListAsync(cancellationToken);

            foreach (var workflow in strandedWorkflows)
            {
                var workflowCopy = workflow;

                // 🌟 FIX 2: Spin off task without passing raw cancellation token to Task.Run overload
                _ = Task.Run(async () =>
                {
                    try
                    {
                        using var innerScope = _scopeFactory.CreateScope();
                        var engine = innerScope.ServiceProvider.GetRequiredService<ResilientDelegateEngine>();

                        // Resume stranded workflow execution
                        await engine.RunAsync(workflowCopy.WorkflowKey, workflowCopy);
                    }
                    catch (Exception ex)
                    {
                        Console.WriteLine($"[CRITICAL] Background recovery failed for Workflow {workflowCopy.Id}: {ex.Message}");
                    }
                });
            }
        }
    }

    public Task StopAsync(CancellationToken cancellationToken) => Task.CompletedTask;
}