using System;
using System.Threading;
using System.Threading.Tasks;
using brokerage.resilientengine.Engine;
using brokerage.resilientengine.Models;
using Microsoft.Extensions.Hosting;
using MongoDB.Driver;

namespace brokerage.resilientengine.BackgroundServices;

public class WorkflowRecoveryService : IHostedService
{
    private readonly IMongoCollection<TransactionContext> _stateCollection;
    private readonly ResilientDelegateEngine _engine;

    public WorkflowRecoveryService(IMongoDatabase database, ResilientDelegateEngine engine)
    {
        _stateCollection = database.GetCollection<TransactionContext>("sys_delegate_states");
        _engine = engine;
    }

    public async Task StartAsync(CancellationToken cancellationToken)
    {
        // Find any transaction contexts left hanging in a Running or Compensating state on boot
        var strandedWorkflows = await _stateCollection
            .Find(w => w.State == DelegateState.Running || w.State == DelegateState.Compensating)
            .ToListAsync(cancellationToken);

        foreach (var workflow in strandedWorkflows)
        {
            // 🚀 Fire-and-forget recovery loop pass on a clean thread pool background frame
            _ = Task.Run(async () => 
            {
                try
                {
                    // Aligned directly to match your fixed engine method signature:
                    // public async Task<bool> RunAsync(string workflowKey, TransactionContext ctx)
                    await _engine.RunAsync(workflow.WorkflowKey, workflow);
                }
                catch (Exception ex)
                {
                    // Catch-all safety boundary so background faults can be audited without killing the app host process
                    Console.WriteLine($"[CRITICAL] Background recovery failed for Workflow {workflow.Id}: {ex.Message}");
                }
            }, cancellationToken);
        }
    }

    public Task StopAsync(CancellationToken cancellationToken) => Task.CompletedTask;
}